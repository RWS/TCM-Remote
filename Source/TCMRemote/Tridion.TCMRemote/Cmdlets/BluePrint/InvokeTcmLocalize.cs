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
    /// <para type="synopsis">Localizes a shared item in the BluePrint.</para>
    /// <para type="description">Invoke-TcmLocalize creates a local copy of a shared item in the publication of the given TCM URI, so it can be changed independently of its parent.</para>
    /// </summary>
    /// <example>
    /// <code>Invoke-TcmLocalize -ItemId "tcm:5-123"</code>
    /// <para>Localizes a shared item in the BluePrint.</para>
    /// </example>
    [Cmdlet(VerbsLifecycle.Invoke, "TcmLocalize", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Low)]
    [OutputType(typeof(RepositoryLocalObject))]
    public sealed class InvokeTcmLocalize : TcmApiCmdlet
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
            if (!ShouldProcess(ItemId, "Invoke-TcmLocalize")) return;
            InvokeApi(api => api.LocalizeAsync(Escape(ItemId)), "InvokeTcmLocalizeFailed", ItemId);
        }
    }
}
