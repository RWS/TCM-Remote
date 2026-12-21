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
    /// <para type="synopsis">Promotes an item to a higher publication in the BluePrint.</para>
    /// <para type="description">Invoke-TcmPromote moves the owning publication of a local item up the BluePrint, to the publication given by -DestinationPublicationId.</para>
    /// </summary>
    /// <example>
    /// <code>Invoke-TcmPromote -ItemId "tcm:5-123" -DestinationPublicationId "tcm:0-2-1"</code>
    /// <para>Promotes an item to a higher publication in the BluePrint.</para>
    /// </example>
    [Cmdlet(VerbsLifecycle.Invoke, "TcmPromote", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(OperationResult))]
    public sealed class InvokeTcmPromote : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item, e.g. tcm:5-123.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URI of the publication to move the item to, e.g. tcm:0-2-1.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateNotNullOrEmpty]
        public string DestinationPublicationId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ItemId, "Invoke-TcmPromote")) return;
            InvokeApi(api => api.PromoteAsync(Escape(ItemId), new PromoteDemoteRequest { DestinationRepositoryId = DestinationPublicationId }), "InvokeTcmPromoteFailed", ItemId);
        }
    }
}
