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

namespace Tridion.TCMRemote.Cmdlets.Publishing
{
    /// <summary>
    /// <para type="synopsis">Tests whether an item is published to a target.</para>
    /// <para type="description">Test-TcmItemPublished returns $true when the item is published to the given target type or purpose (for example Live or Staging).</para>
    /// </summary>
    /// <example>
    /// <code>Test-TcmItemPublished -ItemId "tcm:5-456-64" -TargetIdOrPurpose "Live"</code>
    /// <para>Returns $true when the page is published to Live.</para>
    /// </example>
    [Cmdlet(VerbsDiagnostic.Test, "TcmItemPublished")]
    [OutputType(typeof(bool))]
    public sealed class TestTcmItemPublished : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item, e.g. tcm:5-456-64.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URI of the target type, or a purpose such as Live or Staging.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 1)]
        [ValidateNotNullOrEmpty]
        public string TargetIdOrPurpose { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Check the publish state in the context publication of the item only, instead of any publication.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter InContext { get; set; }

        protected override void ProcessRecord()
        {
            InvokeApi(api => api.IsPublishedAsync(Escape(ItemId), InContext.IsPresent, TargetIdOrPurpose), "TestTcmItemPublishedFailed", ItemId);
        }
    }
}
