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
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true)]
        [ValidateNotNullOrEmpty]
        public string Query { get; set; } = string.Empty;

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
            WriteVerbose($"Searching for [{Query}] in [{ContainerId ?? "repository"}]");
            var itemTypes = NullIfEmpty(ItemType);
            bool paged = ParameterSetName == "Paged";
            if (string.IsNullOrWhiteSpace(ContainerId))
            {
                if (itemTypes != null)
                    WriteWarning("-ItemType is only applied together with -ContainerId.");
                if (paged)
                    InvokeApi(api => api.SystemSearchPageAsync(Query, PageIndex, PageSize, ResultLimit, null!), "FindTcmItemFailed", Query);
                else
                    InvokeApi(api => api.SystemSearchAsync(Query, ResultLimit, null!), "FindTcmItemFailed", Query);
            }
            else
            {
                var container = Escape(ContainerId!);
                if (paged)
                    InvokeApi(api => api.SearchInContainerPageAsync(container, Query, PageIndex, PageSize, itemTypes!, ResultLimit), "FindTcmItemFailed", Query);
                else
                    InvokeApi(api => api.SearchInContainerAsync(container, Query, itemTypes!, ResultLimit), "FindTcmItemFailed", Query);
            }
        }
    }
}
