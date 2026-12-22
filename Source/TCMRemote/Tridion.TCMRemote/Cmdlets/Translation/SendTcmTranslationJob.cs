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

namespace Tridion.TCMRemote.Cmdlets.Translation
{
    /// <summary>
    /// <para type="synopsis">Sends a translation job to the translation system.</para>
    /// <para type="description">Send-TcmTranslationJob hands a prepared translation job over to the translation management system (for example RWS Language Cloud or Trados Enterprise).</para>
    /// </summary>
    /// <example>
    /// <code>Send-TcmTranslationJob -JobId 42</code>
    /// <para>Sends a translation job to the translation system. (job 42)</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmTranslationJob | Where-Object HasError | Send-TcmTranslationJob</code>
    /// <para>Applies Send-TcmTranslationJob to every translation job in error.</para>
    /// </example>
    [Cmdlet(VerbsCommunications.Send, "TcmTranslationJob", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(TranslationJob))]
    public sealed class SendTcmTranslationJob : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Identifier of the translation job.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        public int JobId { get; set; }
        protected override void ProcessRecord()
        {
            if (!ShouldProcess($"Translation job {JobId}", "Send")) return;
            InvokeApi(api => api.SendTranslationJobAsync(JobId), "SendTcmTranslationJobFailed", JobId);
        }
    }
}
