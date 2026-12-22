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
    /// <para type="synopsis">Finishes a workflow activity.</para>
    /// <para type="description">Complete-TcmActivity finishes a started activity instance, optionally with a message and the title, assignee and due date of the next activity. Returns the next activity instance when the process continues.</para>
    /// </summary>
    /// <example>
    /// <code>Complete-TcmActivity -ActivityInstanceId "tcm:5-12-131104" -Message "Reviewed, looks good"</code>
    /// <para>Finishes a workflow activity.</para>
    /// </example>
    [Cmdlet(VerbsLifecycle.Complete, "TcmActivity", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(FinishActivityResult))]
    public sealed class CompleteTcmActivity : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the activity instance, e.g. tcm:5-12-131104.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ActivityInstanceId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Message stored with the finished activity.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? Message { get; set; }

        /// <summary>
        /// <para type="description">Title of the next activity.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? NextActivityTitle { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of the user or group to assign the next activity to.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? NextAssigneeId { get; set; }

        /// <summary>
        /// <para type="description">Due date of the next activity.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public System.DateTimeOffset? NextActivityDueDate { get; set; }

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ActivityInstanceId, "Complete-TcmActivity")) return;
            var request = new ActivityFinishRequest { Message = Message, NextActivityTitle = NextActivityTitle, NextAssignee = ToLink(NextAssigneeId), NextActivityDueDate = NextActivityDueDate };
            InvokeApi(api => api.FinishActivityAsync(Escape(ActivityInstanceId), request), "CompleteTcmActivityFailed", ActivityInstanceId);
        }
    }
}
