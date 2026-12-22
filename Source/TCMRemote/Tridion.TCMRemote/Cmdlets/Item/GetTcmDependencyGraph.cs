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
    /// <para type="synopsis">Returns the dependency graph of an item.</para>
    /// <para type="description">Get-TcmDependencyGraph returns the tree of items the item uses (-Direction Uses) or is used by (-Direction UsedBy), recursively.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmDependencyGraph -ItemId "tcm:5-123" -Direction UsedBy</code>
    /// <para>Returns everything that depends on component tcm:5-123, useful before deleting it.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmDependencyGraph")]
    [OutputType(typeof(DependencyGraphNode))]
    public sealed class GetTcmDependencyGraph : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item, e.g. tcm:5-123.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Uses (outgoing) or UsedBy (incoming) dependencies. Defaults to Uses.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public DependencyDirection Direction { get; set; } = DependencyDirection.Uses;

        /// <summary>
        /// <para type="description">Only include these item types.</para>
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
            InvokeApi(api => api.GetDependencyGraphAsync(Escape(ItemId), Direction, null!, NullIfEmpty(ItemType)!, null, ResultLimit, null), "GetTcmDependencyGraphFailed", ItemId, enumerateCollection: false);
        }
    }
}
