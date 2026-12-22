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
    /// <para type="synopsis">Returns the translation status of an item.</para>
    /// <para type="description">Get-TcmTranslationInfo returns where an item was translated from and into which publications and languages it has been translated.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmTranslationInfo -ItemId "tcm:5-123"</code>
    /// <para>Returns the translation information of component tcm:5-123.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmTranslationInfo")]
    [OutputType(typeof(TranslationInfo))]
    public sealed class GetTcmTranslationInfo : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item, e.g. tcm:5-123.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            InvokeApi(api => api.FetchTranslationInfoAsync(Escape(ItemId)), "GetTcmTranslationInfoFailed", ItemId);
        }
    }
}
