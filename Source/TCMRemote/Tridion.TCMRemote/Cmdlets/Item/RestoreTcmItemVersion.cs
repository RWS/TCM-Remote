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

namespace Tridion.TCMRemote.Cmdlets.Item
{
    /// <summary>
    /// <para type="synopsis">Rolls an item back to an earlier version.</para>
    /// <para type="description">Restore-TcmItemVersion makes the given version the current version of a versioned item. Pass the version in the TCM URI, e.g. tcm:5-123-v3. With -DeleteNewerVersions the versions after it are removed, otherwise a new version is created.</para>
    /// </summary>
    /// <example>
    /// <code>Restore-TcmItemVersion -ItemId "tcm:5-123-v3"</code>
    /// <para>Creates a new version of tcm:5-123 with the content of version 3.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmItemHistory -ItemId "tcm:5-123" | Select-Object -Skip 1 -First 1 | Restore-TcmItemVersion</code>
    /// <para>Rolls back to the previous version.</para>
    /// </example>
    [Cmdlet(VerbsData.Restore, "TcmItemVersion", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.High)]
    [OutputType(typeof(VersionedItem))]
    public sealed class RestoreTcmItemVersion : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI including the version to restore, e.g. tcm:5-123-v3.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Delete the versions newer than the restored version instead of creating a new version.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter DeleteNewerVersions { get; set; }

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ItemId, DeleteNewerVersions.IsPresent ? "Roll back and delete newer versions" : "Roll back")) return;
            InvokeApi(api => api.RollbackAsync(Escape(ItemId), new RollBackRequest { DeleteNewerVersions = DeleteNewerVersions.IsPresent }), "RestoreTcmItemVersionFailed", ItemId);
        }
    }
}
