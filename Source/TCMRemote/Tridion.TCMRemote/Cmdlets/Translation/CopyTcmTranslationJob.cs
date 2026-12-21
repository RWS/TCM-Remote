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
    /// <para type="synopsis">Copies a translation job.</para>
    /// <para type="description">Copy-TcmTranslationJob creates a new translation job with the same items and settings. Without -Save the copy is returned unsaved so you can adjust it.</para>
    /// </summary>
    /// <example>
    /// <code>Copy-TcmTranslationJob -JobId 42</code>
    /// <para>Copies a translation job. (job 42)</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmTranslationJob | Where-Object HasError | Copy-TcmTranslationJob</code>
    /// <para>Applies Copy-TcmTranslationJob to every translation job in error.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Copy, "TcmTranslationJob", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Low)]
    [OutputType(typeof(TranslationJob))]
    public sealed class CopyTcmTranslationJob : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Identifier of the translation job.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        public int JobId { get; set; }

        /// <summary>
        /// <para type="description">Save the copied job on the server; otherwise an unsaved copy is returned.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter Save { get; set; }
        protected override void ProcessRecord()
        {
            if (!ShouldProcess($"Translation job {JobId}", "Copy")) return;
            InvokeApi(api => api.CopyTranslationJobAsync(JobId, Save.IsPresent), "CopyTcmTranslationJobFailed", JobId);
        }
    }
}
