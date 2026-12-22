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
    /// <para type="synopsis">Returns the workflow process definitions of a publication.</para>
    /// <para type="description">Get-TcmProcessDefinition lists the process definitions available in a publication, to be used with Start-TcmWorkflow.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmProcessDefinition -PublicationId "tcm:0-5-1"</code>
    /// <para>Lists the process definitions of publication tcm:0-5-1.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmProcessDefinition")]
    [OutputType(typeof(ProcessDefinition))]
    public sealed class GetTcmProcessDefinition : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the publication, e.g. tcm:0-5-1.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string PublicationId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            InvokeApi(api => api.GetProcessDefinitionsAsync(Escape(PublicationId)), "GetTcmProcessDefinitionFailed", PublicationId);
        }
    }
}
