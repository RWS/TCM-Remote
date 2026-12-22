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

namespace Tridion.TCMRemote.Cmdlets.Classification
{
    /// <summary>
    /// <para type="synopsis">Returns the items classified with a keyword.</para>
    /// <para type="description">Get-TcmClassifiedItem lists the items tagged with a keyword, optionally including items tagged with its descendant keywords.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmClassifiedItem -KeywordId "tcm:5-77-1024" -IncludeDescendantKeywords -ItemType Component</code>
    /// <para>Returns all components classified with the keyword or one of its children.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmClassifiedItem")]
    [OutputType(typeof(RepositoryLocalObject))]
    public sealed class GetTcmClassifiedItem : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the keyword, e.g. tcm:5-77-1024.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string KeywordId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Also return items classified with descendant keywords.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter IncludeDescendantKeywords { get; set; }

        /// <summary>
        /// <para type="description">Only return these item types.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public RLOItemType[]? ItemType { get; set; }

        /// <summary>
        /// <para type="description">Maximum number of results.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public int? ResultLimit { get; set; }

        protected override void ProcessRecord()
        {
            InvokeApi(api => api.GetClassifiedItemsAsync(Escape(KeywordId), null, NullIfEmpty(ItemType)!, IncludeDescendantKeywords.IsPresent, ResultLimit), "GetTcmClassifiedItemFailed", KeywordId);
        }
    }
}
