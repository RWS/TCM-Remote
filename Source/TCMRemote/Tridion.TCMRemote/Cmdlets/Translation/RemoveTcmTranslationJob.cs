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
    /// <para type="synopsis">Deletes a translation job.</para>
    /// <para type="description">Remove-TcmTranslationJob deletes the translation job. Translated content that was already retrieved stays in the target publications.</para>
    /// </summary>
    /// <example>
    /// <code>Remove-TcmTranslationJob -JobId 42</code>
    /// <para>Deletes a translation job. (job 42)</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmTranslationJob | Where-Object HasError | Remove-TcmTranslationJob</code>
    /// <para>Applies Remove-TcmTranslationJob to every translation job in error.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Remove, "TcmTranslationJob", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.High)]
    
    public sealed class RemoveTcmTranslationJob : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Identifier of the translation job.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        public int JobId { get; set; }
        protected override void ProcessRecord()
        {
            if (!ShouldProcess($"Translation job {JobId}", "Remove")) return;
            InvokeApi(api => api.DeleteTranslationJobAsync(JobId), "RemoveTcmTranslationJobFailed", JobId);
        }
    }
}
