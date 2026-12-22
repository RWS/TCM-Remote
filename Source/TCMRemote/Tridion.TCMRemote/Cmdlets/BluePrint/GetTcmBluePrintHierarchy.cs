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

namespace Tridion.TCMRemote.Cmdlets.BluePrint
{
    /// <summary>
    /// <para type="synopsis">Returns the BluePrint hierarchy of an item.</para>
    /// <para type="description">Get-TcmBluePrintHierarchy shows, for every publication in the BluePrint, whether the item is shared, local or localized there.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmBluePrintHierarchy -ItemId "tcm:2-123"</code>
    /// <para>Returns the BluePrint hierarchy of component tcm:2-123.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmBluePrintHierarchy")]
    [OutputType(typeof(BlueprintHierarchyResponse))]
    public sealed class GetTcmBluePrintHierarchy : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item, e.g. tcm:5-123.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            InvokeApi(api => api.GetBluePrintHierarchyAsync(Escape(ItemId), null), "GetTcmBluePrintHierarchyFailed", ItemId);
        }
    }
}
