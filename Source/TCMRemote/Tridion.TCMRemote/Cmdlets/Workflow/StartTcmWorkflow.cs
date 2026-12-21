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
using System.Linq;
using System.Management.Automation;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Workflow
{
    /// <summary>
    /// <para type="synopsis">Starts a workflow process for one or more items.</para>
    /// <para type="description">Start-TcmWorkflow starts a new process instance of -ProcessDefinitionId in a publication, with the given items as subjects.</para>
    /// </summary>
    /// <example>
    /// <code>Start-TcmWorkflow -PublicationId "tcm:0-5-1" -ProcessDefinitionId "tcm:5-3-131074" -SubjectId "tcm:5-123","tcm:5-124" -ProcessInstanceTitle "Review spring campaign"</code>
    /// <para>Starts a review workflow on two components.</para>
    /// </example>
    [Cmdlet(VerbsLifecycle.Start, "TcmWorkflow", SupportsShouldProcess = true)]
    [OutputType(typeof(ProcessInstance))]
    public sealed class StartTcmWorkflow : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the publication in which the process starts, e.g. tcm:0-5-1.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateNotNullOrEmpty]
        public string PublicationId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URI of the process definition, see Get-TcmProcessDefinition.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateNotNullOrEmpty]
        public string ProcessDefinitionId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URIs of the items that are the subjects of the workflow.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateNotNullOrEmpty]
        public string[] SubjectId { get; set; } = System.Array.Empty<string>();

        /// <summary>
        /// <para type="description">Title of the process instance.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? ProcessInstanceTitle { get; set; }

        /// <summary>
        /// <para type="description">Title of the first activity.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? ActivityTitle { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of the user or group to assign the first activity to.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? AssigneeId { get; set; }

        /// <summary>
        /// <para type="description">Due date of the first activity.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public System.DateTimeOffset? DueDate { get; set; }

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(string.Join(", ", SubjectId), $"Start workflow {ProcessDefinitionId}")) return;
            var instruction = new StartWorkflowInstruction
            {
                ProcessDefinition = ToLink(ProcessDefinitionId),
                Subjects = SubjectId.Select(id => ToLink(id)!).ToList(),
                ProcessInstanceTitle = ProcessInstanceTitle,
                ActivityTitle = ActivityTitle,
                Assignee = ToLink(AssigneeId),
                DueDate = DueDate
            };
            InvokeApi(api => api.StartWorkflowAsync(Escape(PublicationId), instruction), "StartTcmWorkflowFailed", PublicationId);
        }
    }
}
