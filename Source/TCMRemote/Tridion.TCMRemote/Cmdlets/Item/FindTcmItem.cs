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
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Item
{
    /// <summary>
    /// <para type="synopsis">Searches for items in the Tridion Sites Content Manager using full-text search.</para>
    /// <para type="description">Find-TcmItem executes a full-text search across the repository, or within a publication, folder or structure group with -ContainerId. The search results are written to the pipeline.</para>
    /// <para type="description">With -PageIndex the paged search endpoints of Tridion Sites 10.1.4 and later are used; continue with the next -PageIndex while -Verbose reports that more results are available.</para>
    /// </summary>
    /// <example>
    /// <code>Find-TcmItem -Query "product launch"</code>
    /// <para>Returns all items matching the text "product launch".</para>
    /// </example>
    /// <example>
    /// <code>Find-TcmItem -Query "press release" -ResultLimit 20</code>
    /// <para>Returns up to 20 items matching "press release".</para>
    /// </example>
    /// <example>
    /// <code>Find-TcmItem -Query "logo" -ContainerId "tcm:0-5-1" -ItemType Component</code>
    /// <para>Searches components matching "logo" within publication tcm:0-5-1.</para>
    /// </example>
    /// <example>
    /// <code>Find-TcmItem -SchemaId "tcm:4-109-8" -FieldName headline -FieldValue "launch" -ContainerId "tcm:0-4-1"</code>
    /// <para>Returns News Article components whose headline contains launch, using the advanced search.</para>
    /// </example>
    /// <example>
    /// <code>Find-TcmItem -Query "campaign" -PageIndex 0 -PageSize 50</code>
    /// <para>Returns the first page of 50 results (Tridion Sites 10.1.4+).</para>
    /// </example>
    [Cmdlet(VerbsCommon.Find, "TcmItem", DefaultParameterSetName = "All")]
    [OutputType(typeof(IdentifiableObject))]
    public sealed class FindTcmItem : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Full-text search query string.</para>
        /// </summary>
        [Parameter(Mandatory = false, Position = 0, ValueFromPipeline = true)]
        public string? Query { get; set; }

        /// <summary>
        /// <para type="description">Only return components (or items with metadata) based on this Schema. Switches to the advanced search.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? SchemaId { get; set; }

        /// <summary>
        /// <para type="description">Name of a field of -SchemaId to match with -FieldValue, e.g. headline.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? FieldName { get; set; }

        /// <summary>
        /// <para type="description">Value the -FieldName field must contain.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? FieldValue { get; set; }

        /// <summary>
        /// <para type="description">Only return items modified in the last number of days. Switches to the advanced search.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        [ValidateRange(1, 36500)]
        public int? ModifiedInLastDays { get; set; }

        /// <summary>
        /// <para type="description">Only return items classified with these keywords. Switches to the advanced search.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string[]? UsedKeywordId { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of a publication, folder or structure group to search within.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? ContainerId { get; set; }

        /// <summary>
        /// <para type="description">Only return these item types; applies together with -ContainerId.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public RLOItemType[]? ItemType { get; set; }

        /// <summary>
        /// <para type="description">Maximum number of results to return. When omitted the server default applies.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public int? ResultLimit { get; set; }

        /// <summary>
        /// <para type="description">Zero-based page to return (Tridion Sites 10.1.4+).</para>
        /// </summary>
        [Parameter(Mandatory = true, ParameterSetName = "Paged")]
        [ValidateRange(0, int.MaxValue)]
        public int PageIndex { get; set; }

        /// <summary>
        /// <para type="description">Number of results per page (Tridion Sites 10.1.4+).</para>
        /// </summary>
        [Parameter(Mandatory = false, ParameterSetName = "Paged")]
        [ValidateRange(1, 10000)]
        public int? PageSize { get; set; }

        protected override void ProcessRecord()
        {
            bool advanced = !string.IsNullOrWhiteSpace(SchemaId) || ModifiedInLastDays.HasValue || (UsedKeywordId != null && UsedKeywordId.Length > 0);
            if (!string.IsNullOrWhiteSpace(FieldName) && string.IsNullOrWhiteSpace(SchemaId))
            {
                WriteError(new ErrorRecord(new ArgumentException("-FieldName needs -SchemaId."), "FindTcmItemFieldNeedsSchema", ErrorCategory.InvalidArgument, FieldName));
                return;
            }
            if (advanced)
            {
                AdvancedSearch();
                return;
            }
            if (string.IsNullOrWhiteSpace(Query))
            {
                WriteError(new ErrorRecord(new ArgumentException("Give -Query, or -SchemaId, -ModifiedInLastDays or -UsedKeywordId."), "FindTcmItemNoCriteria", ErrorCategory.InvalidArgument, null));
                return;
            }
            var query = Query!;
            WriteVerbose($"Searching for [{Query}] in [{ContainerId ?? "repository"}]");
            var itemTypes = NullIfEmpty(ItemType);
            bool paged = ParameterSetName == "Paged";
            if (string.IsNullOrWhiteSpace(ContainerId))
            {
                if (itemTypes != null)
                    WriteWarning("-ItemType is only applied together with -ContainerId.");
                if (paged)
                    InvokeApi(api => api.SystemSearchPageAsync(query, PageIndex, PageSize, ResultLimit, null!), "FindTcmItemFailed", Query);
                else
                    InvokeApi(api => api.SystemSearchAsync(query, ResultLimit, null!), "FindTcmItemFailed", Query);
            }
            else
            {
                var container = Escape(ContainerId!);
                if (paged)
                    InvokeApi(api => api.SearchInContainerPageAsync(container, query, PageIndex, PageSize, itemTypes!, ResultLimit), "FindTcmItemFailed", Query);
                else
                    InvokeApi(api => api.SearchInContainerAsync(container, query, itemTypes!, ResultLimit), "FindTcmItemFailed", Query);
            }
        }
        private void AdvancedSearch()
        {
            var search = new SearchQuery
            {
                FullTextQuery = string.IsNullOrWhiteSpace(Query) ? null : Query,
                SearchIn = ToLink(ContainerId),
                SearchInSubtree = string.IsNullOrWhiteSpace(ContainerId) ? null : true,
                ItemTypes = NullIfEmpty(ItemType)?.ToList(),
                ModifiedInLastDays = ModifiedInLastDays,
                ResultLimit = ResultLimit,
                UsedKeywords = UsedKeywordId == null || UsedKeywordId.Length == 0 ? null : UsedKeywordId.Select(id => new Link { IdRef = id.Trim() }).ToList()
            };
            if (!string.IsNullOrWhiteSpace(SchemaId))
            {
                search.BasedOnSchemas = new List<BasedOnSchema>
                {
                    new BasedOnSchema
                    {
                        Schema = new Link { IdRef = SchemaId!.Trim() },
                        Field = string.IsNullOrWhiteSpace(FieldName) ? null : FieldName,
                        FieldValue = string.IsNullOrWhiteSpace(FieldName) ? null : FieldValue
                    }
                };
            }
            WriteVerbose($"Advanced search: {Newtonsoft.Json.JsonConvert.SerializeObject(search, Newtonsoft.Json.Formatting.None, new Newtonsoft.Json.JsonSerializerSettings { NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore })}");
            if (ParameterSetName == "Paged")
                InvokeApi(api => api.AdvancedSearchPageAsync(search, PageIndex, PageSize, ResultLimit, null), "FindTcmItemFailed", SchemaId ?? Query);
            else
                InvokeApi(api => api.AdvancedSearchAsync(new[] { search }, ResultLimit, null), "FindTcmItemFailed", SchemaId ?? Query);
        }
    }
}
