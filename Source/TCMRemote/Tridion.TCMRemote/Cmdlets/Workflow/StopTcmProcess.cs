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
    /// <para type="synopsis">Force-finishes a workflow process.</para>
    /// <para type="description">Stop-TcmProcess force-finishes the workflow process of the given activity or process instance and sets the approval status of its subjects to -ApprovalStatusId.</para>
    /// </summary>
    /// <example>
    /// <code>Stop-TcmProcess -ActivityInstanceId "tcm:5-12-131104" -ApprovalStatusId "tcm:0-1-131073"</code>
    /// <para>Force-finishes a workflow process.</para>
    /// </example>
    [Cmdlet(VerbsLifecycle.Stop, "TcmProcess", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.High)]
    [OutputType(typeof(ProcessHistory))]
    public sealed class StopTcmProcess : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the activity instance, e.g. tcm:5-12-131104.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ActivityInstanceId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URI of the approval status to apply to the workflow subjects, see Get-TcmApprovalStatus.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateNotNullOrEmpty]
        public string ApprovalStatusId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ActivityInstanceId, "Stop-TcmProcess")) return;
            InvokeApi(api => api.ForceFinishProcessAsync(Escape(ActivityInstanceId), ApprovalStatusId, false), "StopTcmProcessFailed", ActivityInstanceId);
        }
    }
}
