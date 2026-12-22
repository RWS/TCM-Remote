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
    /// <para type="synopsis">Returns the items resolved into a translation job.</para>
    /// <para type="description">Get-TcmTranslationJobItem returns the items a translation job contains after resolving, optionally including items that are not valid for translation and their target information.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmTranslationJobItem -JobId 42 -IncludeTargetInfo</code>
    /// <para>Returns the resolved items of translation job 42 with their target publications.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmTranslationJobItem")]
    [OutputType(typeof(TmResolvedItem))]
    public sealed class GetTcmTranslationJobItem : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Identifier of the translation job.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        public int JobId { get; set; }

        /// <summary>
        /// <para type="description">Also return items that cannot be translated, for example because they are not localizable.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter IncludeItemsInvalidForTranslation { get; set; }

        /// <summary>
        /// <para type="description">Include the translation target information of each item.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter IncludeTargetInfo { get; set; }

        /// <summary>
        /// <para type="description">Maximum number of items to return.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public int? ResultLimit { get; set; }

        protected override void ProcessRecord()
        {
            InvokeApi(api => api.ResolveItemsByJobIdAsync(JobId, IncludeItemsInvalidForTranslation.IsPresent, IncludeTargetInfo.IsPresent, null, ResultLimit),
                "GetTcmTranslationJobItemFailed", JobId);
        }
    }
}
