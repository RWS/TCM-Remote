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
    /// <para type="synopsis">Returns translation jobs.</para>
    /// <para type="description">Without -JobId, Get-TcmTranslationJob lists an overview of all translation jobs visible to you. With -JobId it returns the full translation job including its items, languages and errors.</para>
    /// <para type="description">Requires Translation Manager to be installed on the Tridion Sites Content Manager.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmTranslationJob</code>
    /// <para>Lists all translation jobs.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmTranslationJob -JobId 42</code>
    /// <para>Returns translation job 42 with all details.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmTranslationJob | Where-Object HasError | Get-TcmTranslationJob</code>
    /// <para>Returns the full details of every translation job in error.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmTranslationJob")]
    [OutputType(typeof(TranslationJobOverview), typeof(TranslationJob))]
    public sealed class GetTcmTranslationJob : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Identifier of the translation job. When omitted, an overview of all jobs is returned.</para>
        /// </summary>
        [Parameter(Mandatory = false, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        public int? JobId { get; set; }

        protected override void ProcessRecord()
        {
            if (JobId.HasValue)
                InvokeApi(api => api.FetchTranslationJobAsync(JobId.Value), "GetTcmTranslationJobFailed", JobId);
            else
                InvokeApi(api => api.ListTranslationJobsAsync(), "GetTcmTranslationJobFailed", null);
        }
    }
}
