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
using Newtonsoft.Json.Linq;
using Tridion.TCMRemote.HelperClasses;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Content
{
    /// <summary>
    /// <para type="synopsis">Returns the content and metadata field values of an item as plain objects.</para>
    /// <para type="description">Get-TcmItemField returns one object with Id, Title, Schema, FileName (pages) and the Content and Metadata field values, in the same JSON shape that Set-TcmItemField and New-TcmComponent accept. Links are returned as objects with IdRef and Title. Use -FieldName to return only some fields.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmItemField -ItemId "tcm:4-276"</code>
    /// <para>Returns the content and metadata of component tcm:4-276.</para>
    /// </example>
    /// <example>
    /// <code>(Get-TcmItemField -ItemId "tcm:4-276").Content.headline</code>
    /// <para>Returns the headline field.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmItemField")]
    [OutputType(typeof(PSObject))]
    public sealed class GetTcmItemField : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Names of the top-level fields to return. When omitted, all fields are returned.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string[]? FieldName { get; set; }

        protected override void ProcessRecord()
        {
            try
            {
                var item = Api().GetItemAsync(Escape(ItemId), null).GetAwaiter().GetResult();
                var result = new PSObject();
                result.Properties.Add(new PSNoteProperty("Id", item.Id));
                result.Properties.Add(new PSNoteProperty("Title", item.Title));
                if (item is Component component)
                {
                    result.Properties.Add(new PSNoteProperty("Schema", TcmJson.ToPowerShell(TcmJson.FromApiObject(component.Schema))));
                    result.Properties.Add(new PSNoteProperty("Content", Filter(component.Content)));
                }
                if (item is Page page)
                    result.Properties.Add(new PSNoteProperty("FileName", page.FileName));
                var metadataSchema = GetTcmSchemaField.GetMetadataSchemaLink(item);
                if (metadataSchema != null && item is not Component)
                    result.Properties.Add(new PSNoteProperty("MetadataSchema", TcmJson.ToPowerShell(TcmJson.FromApiObject(metadataSchema))));
                if (item.GetType().GetProperty("Metadata")?.GetValue(item) is FieldsValueDictionary metadata)
                    result.Properties.Add(new PSNoteProperty("Metadata", Filter(metadata)));
                WriteObject(result);
            }
            catch (Exception ex)
            {
                WriteApiError(ex, "GetTcmItemFieldFailed", ItemId);
            }
        }

        private object? Filter(FieldsValueDictionary? fields)
        {
            if (fields == null) return null;
            var json = TcmJson.FromApiObject(fields) as JObject ?? new JObject();
            if (FieldName != null && FieldName.Length > 0)
            {
                var wanted = new HashSet<string>(FieldName, StringComparer.OrdinalIgnoreCase);
                foreach (var property in json.Properties().ToList())
                    if (!wanted.Contains(property.Name)) property.Remove();
            }
            return TcmJson.ToPowerShell(json);
        }
    }

    /// <summary>
    /// <para type="synopsis">Changes content and metadata field values, title or file name of an item.</para>
    /// <para type="description">Set-TcmItemField merges the given fields into the item and saves it: only the fields you pass change. -Content and -Metadata take a JSON object, hashtable or PSCustomObject in the shape returned by Get-TcmItemField (see Get-TcmSchemaField for field types). A field set to null is removed. Multi-value embedded fields merge by position. When the item is shared from a parent publication it is localized first (a local copy is made), unless -NoLocalize is given.</para>
    /// </summary>
    /// <example>
    /// <code>Set-TcmItemField -ItemId "tcm:4-276" -Content @{ headline = "New headline" }</code>
    /// <para>Changes the headline of component tcm:4-276.</para>
    /// </example>
    /// <example>
    /// <code>Set-TcmItemField -ItemId "tcm:5-276" -Content '{"headline":"Nouveau titre"}' -Title "Exemple 1"</code>
    /// <para>Localizes component 276 in publication 5 and changes its headline and title there.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Set, "TcmItemField", SupportsShouldProcess = true)]
    [OutputType(typeof(IdentifiableObject))]
    public sealed class SetTcmItemField : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item to change.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Content fields to change, as JSON object, hashtable or PSCustomObject (components only).</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public object? Content { get; set; }

        /// <summary>
        /// <para type="description">Metadata fields to change, as JSON object, hashtable or PSCustomObject.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public object? Metadata { get; set; }

        /// <summary>
        /// <para type="description">New title of the item.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? Title { get; set; }

        /// <summary>
        /// <para type="description">New file name (pages only).</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? FileName { get; set; }

        /// <summary>
        /// <para type="description">Fails instead of localizing an item that is shared from a parent publication.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter NoLocalize { get; set; }

        protected override void ProcessRecord()
        {
            if (Content == null && Metadata == null && Title == null && FileName == null)
            {
                WriteError(new ErrorRecord(new ArgumentException("Give at least one of -Content, -Metadata, -Title or -FileName."), "SetTcmItemFieldNothingToDo", ErrorCategory.InvalidArgument, ItemId));
                return;
            }
            if (!ShouldProcess(ItemId, "Change fields"))
                return;

            try
            {
                var api = Api();
                var item = api.GetItemAsync(Escape(ItemId), null).GetAwaiter().GetResult();
                var mapper = new TcmFieldMapper(api, GetContainerId(item) ?? item.Id, WriteWarning);
                int changed = 0;

                if (Title != null) { item.Title = Title; changed++; }
                if (FileName != null)
                {
                    if (item is not Page page) throw new ArgumentException("-FileName applies to pages only.");
                    page.FileName = FileName; changed++;
                }
                if (Content != null)
                {
                    if (item is not Component component) throw new ArgumentException("-Content applies to components only; use -Metadata for other items.");
                    var schema = GetSchema(api, component.Schema);
                    component.Content ??= new FieldsValueDictionary();
                    changed += mapper.Merge(component.Content, TcmJson.ToJObject(Content, nameof(Content)), schema.Fields);
                }
                if (Metadata != null)
                {
                    var schemaLink = item is Component c ? c.Schema : GetTcmSchemaField.GetMetadataSchemaLink(item);
                    var schema = GetSchema(api, schemaLink);
                    var metadataProperty = item.GetType().GetProperty("Metadata") ?? throw new ArgumentException($"{item.GetType().Name} items have no metadata.");
                    var metadata = metadataProperty.GetValue(item) as FieldsValueDictionary ?? new FieldsValueDictionary();
                    changed += mapper.Merge(metadata, TcmJson.ToJObject(Metadata, nameof(Metadata)), schema.MetadataFields);
                    metadataProperty.SetValue(item, metadata);
                }

                if (changed == 0)
                {
                    WriteWarning("No fields changed.");
                    return;
                }

                if (item is RepositoryLocalObject rlo && rlo.BluePrintInfo?.IsShared == true)
                {
                    if (NoLocalize.IsPresent)
                        throw new InvalidOperationException($"{item.Id} is shared from {rlo.BluePrintInfo.OwningRepository?.Title ?? "a parent publication"}; change it there, or omit -NoLocalize to localize it.");
                    WriteWarning($"{item.Id} is shared from {rlo.BluePrintInfo.OwningRepository?.Title ?? "a parent publication"}; localizing it in this publication.");
                    api.LocalizeAsync(Escape(item.Id)).GetAwaiter().GetResult();
                }

                var updated = api.UpdateAsync(Escape(item.Id), item).GetAwaiter().GetResult();
                WriteVerbose($"Changed {changed} field(s) of {updated.Id}");
                WriteObject(updated);
            }
            catch (Exception ex)
            {
                WriteApiError(ex, "SetTcmItemFieldFailed", ItemId);
            }
        }

        internal static string? GetContainerId(IdentifiableObject item) =>
            (item as RepositoryLocalObject)?.LocationInfo?.OrganizationalItem?.IdRef;

        internal static Schema GetSchema(OpenApiTCM30Client api, Link? schemaLink)
        {
            if (schemaLink == null || string.IsNullOrEmpty(schemaLink.IdRef) || schemaLink.IdRef == "tcm:0-0-0")
                throw new ArgumentException("The item has no Schema for these fields.");
            return (Schema)api.GetItemAsync(schemaLink.IdRef.Replace(":", "_"), null).GetAwaiter().GetResult();
        }
    }
}
