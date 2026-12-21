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

using System;
using System.Management.Automation;
using Tridion.TCMRemote.Objects.Public;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Item
{
    /// <summary>
    /// <para type="synopsis">Creates a new item in the Tridion Sites Content Manager.</para>
    /// <para type="description">New-TcmItem creates a new repository item (Component, Folder, StructureGroup, Schema, etc.) by passing an IdentifiableObject to the REST API. Use Get-TcmItem to retrieve a default model first with Get-TcmDefaultModel, or construct the object manually.</para>
    /// </summary>
    /// <example>
    /// <code>$folder = [Tridion.TCMRemote.OpenApiTCM30.Folder]@{ Title = "NewFolder"; LocationInfo = @{ OrganizationalItem = @{ Id = "tcm:1-1-2"; Title = "Root Folder" } } }; New-TcmItem -Item $folder</code>
    /// <para>Creates a new folder under the root folder of publication 1.</para>
    /// </example>
    /// <example>
    /// <code>New-TcmItem -ItemType Folder -Title "Campaigns" -ContainerId "tcm:5-2-2"</code>
    /// <para>Creates a folder named Campaigns in folder tcm:5-2-2, starting from the server's default model.</para>
    /// </example>
    /// <example>
    /// <code>New-TcmItem -ItemType StructureGroup -Title "News" -ContainerId "tcm:5-1-4"</code>
    /// <para>Creates a structure group named News.</para>
    /// </example>
    [Cmdlet(VerbsCommon.New, "TcmItem", SupportsShouldProcess = true, DefaultParameterSetName = "ByObject")]
    [OutputType(typeof(IdentifiableObject))]
    public sealed class NewTcmItem : TridionCmdlet
    {
        /// <summary>
        /// <para type="description">Session to use. When omitted, the session stored by New-TcmSession is used.</para>
        /// </summary>
        [Parameter(Mandatory = false, ValueFromPipelineByPropertyName = true)]
        public TcmSession? TcmSession { get; set; }

        /// <summary>
        /// <para type="description">The item object to create. Must be a typed IdentifiableObject subclass (e.g. Folder, Component, Schema).</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ParameterSetName = "ByObject")]
        [ValidateNotNull]
        public IdentifiableObject Item { get; set; } = null!;

        /// <summary>
        /// <para type="description">Type of item to create from the server's default model, e.g. Folder, StructureGroup, Category, Keyword, Component or Page. Use Get-TcmDefaultModel for full control.</para>
        /// </summary>
        [Parameter(Mandatory = true, ParameterSetName = "ByType")]
        public ModelType ItemType { get; set; }

        /// <summary>
        /// <para type="description">Title of the new item.</para>
        /// </summary>
        [Parameter(Mandatory = true, ParameterSetName = "ByType")]
        [Alias("Name")]
        [ValidateNotNullOrEmpty]
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URI of the container to create the item in: folder, structure group, category or publication.</para>
        /// </summary>
        [Parameter(Mandatory = true, ParameterSetName = "ByType")]
        [Alias("Parent")]
        [ValidateNotNullOrEmpty]
        public string ContainerId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">When specified, the item is checked in automatically after creation.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter NoAutoCheckIn { get; set; }

        private TcmSession? _resolvedSession;

        protected override void BeginProcessing()
        {
            _resolvedSession = TcmSession
                ?? GetSessionVariable()?.Value as TcmSession;

            if (_resolvedSession == null)
                ThrowTerminatingError(new ErrorRecord(
                    new InvalidOperationException(TCMRemoteSessionStateTcmSessionException),
                    "NoTcmSession", ErrorCategory.InvalidOperation, null));

            base.BeginProcessing();
        }

        protected override void ProcessRecord()
        {
            if (ParameterSetName == "ByType")
            {
                if (!ShouldProcess($"{ItemType} [{Title}] in {ContainerId}", "Create Item"))
                    return;
                try
                {
                    var api = _resolvedSession!.Client.GetApiClientAsync().GetAwaiter().GetResult();
                    var model = api.GetDefaultModelAsync(ItemType, ContainerId).GetAwaiter().GetResult();
                    model.Title = Title;
                    WriteObject(_resolvedSession.Client.CreateItemAsync(model, autoCheckIn: !NoAutoCheckIn.IsPresent).GetAwaiter().GetResult());
                }
                catch (Exception ex)
                {
                    WriteError(new ErrorRecord(
                        new InvalidOperationException($"Failed to create {ItemType} [{Title}]: {ex.Message}", ex),
                        "NewTcmItemFailed", ErrorCategory.WriteError, Title));
                }
                return;
            }

            var label = Item.Title ?? Item.Id ?? "new item";
            if (!ShouldProcess(label, "Create Item"))
                return;

            try
            {
                WriteVerbose($"Creating item [{label}]");
                var result = _resolvedSession!.Client.CreateItemAsync(Item, autoCheckIn: !NoAutoCheckIn.IsPresent).GetAwaiter().GetResult();
                WriteObject(result);
            }
            catch (Exception ex)
            {
                WriteError(new ErrorRecord(
                    new InvalidOperationException($"Failed to create item: {ex.Message}", ex),
                    "NewTcmItemFailed",
                    ErrorCategory.WriteError,
                    label));
            }
        }
    }
}
