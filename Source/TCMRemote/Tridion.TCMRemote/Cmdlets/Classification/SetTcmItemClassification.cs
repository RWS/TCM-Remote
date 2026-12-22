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

namespace Tridion.TCMRemote.Cmdlets.Classification
{
    /// <summary>
    /// <para type="synopsis">Adds or removes keywords on an item.</para>
    /// <para type="description">Set-TcmItemClassification classifies, reclassifies or unclassifies an item with the given keywords.</para>
    /// </summary>
    /// <example>
    /// <code>Set-TcmItemClassification -ItemId "tcm:5-123" -AddKeywordId "tcm:5-77-1024" -RemoveKeywordId "tcm:5-78-1024"</code>
    /// <para>Replaces one keyword with another on component tcm:5-123.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Set, "TcmItemClassification", SupportsShouldProcess = true)]
    [OutputType(typeof(ClassificationInfo))]
    public sealed class SetTcmItemClassification : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item, e.g. tcm:5-123.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URIs of keywords to add.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string[]? AddKeywordId { get; set; }

        /// <summary>
        /// <para type="description">TCM URIs of keywords to remove.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string[]? RemoveKeywordId { get; set; }

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ItemId, "Change classification")) return;
            var request = new ClassificationRequest
            {
                KeywordIdsToAdd = AddKeywordId ?? System.Array.Empty<string>(),
                KeywordIdsToRemove = RemoveKeywordId ?? System.Array.Empty<string>()
            };
            InvokeApi(api => api.ClassifyAsync(Escape(ItemId), request), "SetTcmItemClassificationFailed", ItemId);
        }
    }
}
