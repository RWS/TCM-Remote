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
    /// <para type="synopsis">Unlocalizes an item in the BluePrint.</para>
    /// <para type="description">Invoke-TcmUnlocalize discards the local copy so the item is shared again from its parent publication. Local changes are lost.</para>
    /// </summary>
    /// <example>
    /// <code>Invoke-TcmUnlocalize -ItemId "tcm:5-123"</code>
    /// <para>Unlocalizes an item in the BluePrint.</para>
    /// </example>
    [Cmdlet(VerbsLifecycle.Invoke, "TcmUnlocalize", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.High)]
    [OutputType(typeof(RepositoryLocalObject))]
    public sealed class InvokeTcmUnlocalize : TcmApiCmdlet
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
            if (!ShouldProcess(ItemId, "Invoke-TcmUnlocalize")) return;
            InvokeApi(api => api.UnlocalizeAsync(Escape(ItemId), null), "InvokeTcmUnlocalizeFailed", ItemId);
        }
    }
}
