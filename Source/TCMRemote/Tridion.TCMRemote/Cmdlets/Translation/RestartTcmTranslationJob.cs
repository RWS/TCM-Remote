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
    /// <para type="synopsis">Retries sending or retrieving a failed translation job.</para>
    /// <para type="description">Restart-TcmTranslationJob retries the step of a translation job that failed: sending it to, or retrieving it from, the translation system.</para>
    /// </summary>
    /// <example>
    /// <code>Restart-TcmTranslationJob -JobId 42</code>
    /// <para>Retries sending or retrieving a failed translation job. (job 42)</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmTranslationJob | Where-Object HasError | Restart-TcmTranslationJob</code>
    /// <para>Applies Restart-TcmTranslationJob to every translation job in error.</para>
    /// </example>
    [Cmdlet(VerbsLifecycle.Restart, "TcmTranslationJob", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(TranslationJob))]
    public sealed class RestartTcmTranslationJob : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Identifier of the translation job.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        public int JobId { get; set; }
        protected override void ProcessRecord()
        {
            if (!ShouldProcess($"Translation job {JobId}", "Restart")) return;
            InvokeApi(api => api.RetryTranslationJobAsync(JobId), "RestartTcmTranslationJobFailed", JobId);
        }
    }
}
