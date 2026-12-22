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

namespace Tridion.TCMRemote.Cmdlets.Workflow
{
    /// <summary>
    /// <para type="synopsis">Starts a workflow activity.</para>
    /// <para type="description">Start-TcmActivity takes ownership of an assigned workflow activity instance and starts it.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmActivityInstance | Start-TcmActivity</code>
    /// <para>Starts a workflow activity.</para>
    /// </example>
    [Cmdlet(VerbsLifecycle.Start, "TcmActivity", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Low)]
    [OutputType(typeof(ActivityInstance))]
    public sealed class StartTcmActivity : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the activity instance, e.g. tcm:5-12-131104.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ActivityInstanceId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ActivityInstanceId, "Start-TcmActivity")) return;
            InvokeApi(api => api.StartActivityAsync(Escape(ActivityInstanceId)), "StartTcmActivityFailed", ActivityInstanceId);
        }
    }
}
