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
    /// <para type="synopsis">Reassigns a workflow activity to another user or group.</para>
    /// <para type="description">Set-TcmActivityAssignee assigns the activity instance to the user or group given by -AssigneeId.</para>
    /// </summary>
    /// <example>
    /// <code>Set-TcmActivityAssignee -ActivityInstanceId "tcm:5-12-131104" -AssigneeId "tcm:0-11-65552"</code>
    /// <para>Reassigns a workflow activity to another user or group.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Set, "TcmActivityAssignee", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(ActivityInstance))]
    public sealed class SetTcmActivityAssignee : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the activity instance, e.g. tcm:5-12-131104.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ActivityInstanceId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URI of the user or group to assign the activity to, e.g. tcm:0-11-65552.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateNotNullOrEmpty]
        public string AssigneeId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ActivityInstanceId, "Set-TcmActivityAssignee")) return;
            InvokeApi(api => api.ReAssignActivityAsync(Escape(ActivityInstanceId), AssigneeId), "SetTcmActivityAssigneeFailed", ActivityInstanceId);
        }
    }
}
