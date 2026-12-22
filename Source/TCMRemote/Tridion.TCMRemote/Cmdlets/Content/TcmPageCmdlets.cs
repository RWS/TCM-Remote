// Copyright (c) 2024-2026 RWS Holdings plc and its subsidiaries.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;
using Tridion.TCMRemote.HelperClasses;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Content
{
    /// <summary>
    /// <para type="synopsis">Creates a Page in a Structure Group and places components on it.</para>
    /// <para type="description">New-TcmPage creates a page, either as a copy of a prototype page (recommended: it brings the page template, region schema, metadata and fixed components such as headers) or from the Structure Group's default model with an optional page template. Components given with -ComponentId are placed on the page: in -RegionName when given; otherwise in the region where the prototype holds a component of the same schema, else a region constrained to that schema, else the top level or the first region whose constraints allow it; the Component Template comes from the region constraints unless -ComponentTemplateId is given. Use -ReplaceExisting to replace placeholder components of the same schema that the prototype carries. Components and templates are resolved in the page's publication. When placing components fails, the new page is deleted again.</para>
    /// </summary>
    /// <example>
    /// <code>New-TcmPage -StructureGroupId "tcm:5-70-4" -Title "Launch news" -PrototypePageId "tcm:5-242-64" -ComponentId "tcm:4-1234" -ReplaceExisting</code>
    /// <para>Copies the News Article prototype page into the News structure group, and puts component 1234 (created in publication 4) in place of the prototype's sample article.</para>
    /// </example>
    /// <example>
    /// <code>New-TcmPage -StructureGroupId "tcm:5-70-4" -Title "Launch news" -PageTemplateId "tcm:5-223-128" -ComponentId "tcm:4-1234" -RegionName "Article"</code>
    /// <para>Creates a page with the News Page template and places the component in the Article region.</para>
    /// </example>
    [Cmdlet(VerbsCommon.New, "TcmPage", SupportsShouldProcess = true)]
    [OutputType(typeof(Page))]
    public sealed class NewTcmPage : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the Structure Group to create the page in, e.g. tcm:5-70-4.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0)]
        [Alias("ContainerId", "StructureGroup")]
        [ValidateNotNullOrEmpty]
        public string StructureGroupId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Title of the page.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 1)]
        [Alias("Name")]
        [ValidateNotNullOrEmpty]
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">File name of the page without extension; derived from the title when omitted (lower case, dashes).</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? FileName { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of an existing page to copy as starting point; any publication of the BluePrint is accepted.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        [Alias("Prototype")]
        public string? PrototypePageId { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of the Page Template, when not copying a prototype; the Structure Group's inherited template is used when omitted.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? PageTemplateId { get; set; }

        /// <summary>
        /// <para type="description">TCM URIs of components to place on the page, in order.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string[]? ComponentId { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of the Component Template for the placed components; by default it comes from the region constraints.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? ComponentTemplateId { get; set; }

        /// <summary>
        /// <para type="description">Name of the region to place the components in.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? RegionName { get; set; }

        /// <summary>
        /// <para type="description">Removes component presentations of the same schema from the target region before placing each component, such as placeholders copied from the prototype.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter ReplaceExisting { get; set; }

        protected override void ProcessRecord()
        {
            if (!ShouldProcess($"Page [{Title}] in {StructureGroupId}", "Create"))
                return;

            var api = Api();
            var sg = StructureGroupId.Trim();
            string? pageId = null;
            try
            {
                var fileName = string.IsNullOrWhiteSpace(FileName) ? TcmJson.ToFileName(Title) : FileName!.Trim();
                Page page;
                if (!string.IsNullOrWhiteSpace(PrototypePageId))
                {
                    var prototype = TcmJson.InContextOf(PrototypePageId!.Trim(), sg);
                    WriteVerbose($"Copying prototype page {prototype} to {sg}");
                    var copy = api.CopyAsync(Escape(prototype), Escape(sg), true).GetAwaiter().GetResult();
                    pageId = copy.Id;
                    page = (Page)api.GetItemAsync(Escape(pageId), null).GetAwaiter().GetResult();
                    page.Title = Title;
                    page.FileName = fileName;
                    if (!string.IsNullOrWhiteSpace(PageTemplateId))
                        SetPageTemplate(api, page, PageTemplateId!, sg);
                }
                else
                {
                    var model = (Page)api.GetDefaultModelAsync(ModelType.Page, sg).GetAwaiter().GetResult();
                    model.Title = Title;
                    model.FileName = fileName;
                    if (!string.IsNullOrWhiteSpace(PageTemplateId))
                        SetPageTemplate(api, model, PageTemplateId!, sg);
                    // the Content Manager requires every region of the region schema on save, empty ones included
                    var modelBuilder = new TcmPageBuilder(api, WriteWarning);
                    var modelSchema = modelBuilder.GetPageSchema(model);
                    if (modelSchema != null)
                        modelBuilder.EnsureRegions(model, modelSchema);
                    var created = (Page)api.CreateAsync(model, true).GetAwaiter().GetResult();
                    pageId = created.Id;
                    page = (Page)api.GetItemAsync(Escape(pageId), null).GetAwaiter().GetResult();
                }

                var builder = new TcmPageBuilder(api, WriteWarning);
                if (ComponentId != null && ComponentId.Length > 0)
                {
                    var components = ComponentId.Select(id => GetComponent(api, id, sg)).ToList();
                    foreach (var placement in builder.AddComponents(page, components, RegionName, ComponentTemplateId, ReplaceExisting.IsPresent))
                        WriteVerbose($"Placed {placement.ComponentId} with template {placement.ComponentTemplateId} in {placement.Region}");
                }

                var saved = (Page)api.UpdateAsync(Escape(pageId), page).GetAwaiter().GetResult();
                WriteObject(saved);
            }
            catch (Exception ex)
            {
                if (pageId != null)
                {
                    try
                    {
                        api.DeleteAsync(Escape(pageId)).GetAwaiter().GetResult();
                        WriteWarning($"Deleted the half-made page {pageId} again.");
                    }
                    catch (Exception deleteEx)
                    {
                        WriteWarning($"Could not delete the half-made page {pageId}: {deleteEx.Message}");
                    }
                }
                WriteApiError(ex, "NewTcmPageFailed", Title);
            }
        }

        private static void SetPageTemplate(OpenApiTCM30Client api, Page page, string pageTemplateId, string context)
        {
            var ptId = TcmJson.InContextOf(pageTemplateId.Trim(), context);
            var pt = api.GetItemAsync(Escape(ptId), null).GetAwaiter().GetResult() as PageTemplate
                     ?? throw new ArgumentException($"{ptId} is not a Page Template.");
            page.PageTemplate = new Link { IdRef = pt.Id, Title = pt.Title };
            page.IsPageTemplateInherited = false;
            // The region schema follows the page template. The default model's metadata schema mirrors the
            // Structure Group's region schema, which is invalid once the region schema changes, so reset both.
            var regionSchema = TcmPageBuilder.IsNull(pt.PageSchema)
                ? new Link { IdRef = TcmPageBuilder.NullUri }
                : new Link { IdRef = pt.PageSchema.IdRef, Title = pt.PageSchema.Title };
            if (!TcmPageBuilder.SameItem(page.RegionSchema?.IdRef, regionSchema.IdRef))
            {
                page.RegionSchema = regionSchema;
                page.Regions = new List<Region>();
                page.MetadataSchema = new Link { IdRef = TcmPageBuilder.NullUri };
                page.Metadata = null;
            }
        }

        internal static Component GetComponent(OpenApiTCM30Client api, string componentId, string context)
        {
            var id = TcmJson.InContextOf(componentId.Trim(), context);
            return api.GetItemAsync(Escape(id), null).GetAwaiter().GetResult() as Component
                   ?? throw new ArgumentException($"{id} is not a Component.");
        }
    }

    /// <summary>
    /// <para type="synopsis">Adds components to or removes components from a Page.</para>
    /// <para type="description">Set-TcmPageContent changes the component presentations of a page. -RemoveComponentId removes every presentation of those components (in -RegionName when given, else anywhere on the page). -AddComponentId places components like New-TcmPage does. A page shared from a parent publication is localized first.</para>
    /// </summary>
    /// <example>
    /// <code>Set-TcmPageContent -PageId "tcm:5-300-64" -AddComponentId "tcm:4-1240" -RegionName "Main"</code>
    /// <para>Adds component 1240 to the Main region of the page.</para>
    /// </example>
    /// <example>
    /// <code>Set-TcmPageContent -PageId "tcm:5-300-64" -RemoveComponentId "tcm:5-241" -AddComponentId "tcm:4-1234"</code>
    /// <para>Swaps a component on the page.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Set, "TcmPageContent", SupportsShouldProcess = true)]
    [OutputType(typeof(Page))]
    public sealed class SetTcmPageContent : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the page.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string PageId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URIs of components to place on the page.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string[]? AddComponentId { get; set; }

        /// <summary>
        /// <para type="description">TCM URIs of components whose presentations are removed (any publication of the BluePrint).</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string[]? RemoveComponentId { get; set; }

        /// <summary>
        /// <para type="description">Name of the region to add to or remove from.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? RegionName { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of the Component Template for added components; by default it comes from the region constraints.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? ComponentTemplateId { get; set; }

        /// <summary>
        /// <para type="description">Removes component presentations of the same schema from the target region before placing each added component.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter ReplaceExisting { get; set; }

        protected override void ProcessRecord()
        {
            if ((AddComponentId == null || AddComponentId.Length == 0) && (RemoveComponentId == null || RemoveComponentId.Length == 0))
            {
                WriteError(new ErrorRecord(new ArgumentException("Give -AddComponentId and/or -RemoveComponentId."), "SetTcmPageContentNothingToDo", ErrorCategory.InvalidArgument, PageId));
                return;
            }
            if (!ShouldProcess(PageId, "Change component presentations"))
                return;

            try
            {
                var api = Api();
                var page = api.GetItemAsync(Escape(PageId), null).GetAwaiter().GetResult() as Page
                           ?? throw new ArgumentException($"{PageId} is not a Page.");
                var builder = new TcmPageBuilder(api, WriteWarning);

                if (RemoveComponentId != null && RemoveComponentId.Length > 0)
                {
                    var removed = builder.RemoveComponents(page, RemoveComponentId, RegionName);
                    if (removed == 0) WriteWarning("None of the components to remove are on the page.");
                    else WriteVerbose($"Removed {removed} component presentation(s)");
                }
                if (AddComponentId != null && AddComponentId.Length > 0)
                {
                    var components = AddComponentId.Select(id => NewTcmPage.GetComponent(api, id, page.Id)).ToList();
                    foreach (var placement in builder.AddComponents(page, components, RegionName, ComponentTemplateId, ReplaceExisting.IsPresent))
                        WriteVerbose($"Placed {placement.ComponentId} with template {placement.ComponentTemplateId} in {placement.Region}");
                }

                if (page.BluePrintInfo?.IsShared == true)
                {
                    WriteWarning($"{page.Id} is shared from {page.BluePrintInfo.OwningRepository?.Title ?? "a parent publication"}; localizing it in this publication.");
                    api.LocalizeAsync(Escape(page.Id)).GetAwaiter().GetResult();
                }
                WriteObject(api.UpdateAsync(Escape(page.Id), page).GetAwaiter().GetResult());
            }
            catch (Exception ex)
            {
                WriteApiError(ex, "SetTcmPageContentFailed", PageId);
            }
        }
    }

    /// <summary>
    /// <para type="synopsis">Returns the component presentations and regions of a Page.</para>
    /// <para type="description">Get-TcmPageContent returns one object with the page template, region schema, the top-level component presentations and every region (nested regions included) with its component presentations: component and component template IDs and titles.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmPageContent -PageId "tcm:5-242-64"</code>
    /// <para>Shows which components are on the page, per region.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmPageContent")]
    [OutputType(typeof(PSObject))]
    public sealed class GetTcmPageContent : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the page.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string PageId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            try
            {
                var page = Api().GetItemAsync(Escape(PageId), null).GetAwaiter().GetResult() as Page
                           ?? throw new ArgumentException($"{PageId} is not a Page.");
                WriteObject(TcmPageBuilder.Describe(page));
            }
            catch (Exception ex)
            {
                WriteApiError(ex, "GetTcmPageContentFailed", PageId);
            }
        }
    }
}
