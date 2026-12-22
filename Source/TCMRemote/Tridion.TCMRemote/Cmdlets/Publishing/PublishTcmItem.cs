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
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Publishing
{
    /// <summary>
    /// <para type="synopsis">Publishes one or more Tridion Sites items to one or more targets.</para>
    /// <para type="description">Publish-TcmItem renders and deploys the items, and the items they need, to the selected targets.</para>
    /// <para type="description">Items received over the pipeline are collected and sent as one request, so the server creates the transactions in a single call. Returns the PublishTransactionsCreationResult from the server. Use -WhatIf to preview.</para>
    /// </summary>
    /// <example>
    /// <code>Publish-TcmItem -ItemId "tcm:1-2-64" -PublishTargetId "tcm:0-1-65537"</code>
    /// <para>Publishes a page to the specified target type.</para>
    /// </example>
    /// <example>
    /// <code>Publish-TcmItem -ItemId "tcm:1-2-64","tcm:1-3-64" -PublishTargetId "Live","Staging" -Priority High</code>
    /// <para>Publishes two pages to the Live and Staging purposes with high priority.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmItemsInContainer -ContainerId "tcm:1-5-4" | Where-Object { $_.Id -like "*-64" } | Publish-TcmItem -PublishTargetId "Staging"</code>
    /// <para>Publishes every page of a structure group in one request.</para>
    /// </example>
    [Cmdlet(VerbsData.Publish, "TcmItem", SupportsShouldProcess = true)]
    [OutputType(typeof(PublishTransactionsCreationResult))]
    public sealed class PublishTcmItem : TcmApiCmdlet
    {
        private readonly List<string> _itemIds = new List<string>();

        /// <summary>
        /// <para type="description">TCM URIs of the items, e.g. "tcm:1-2-64". Accepts pipeline input.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string[] ItemId { get; set; } = Array.Empty<string>();

        /// <summary>
        /// <para type="description">TCM URIs of target types (e.g. "tcm:0-1-65537") or target purposes (e.g. "Live", "Staging").</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 1)]
        [Alias("TargetId", "Target")]
        [ValidateNotNullOrEmpty]
        public string[] PublishTargetId { get; set; } = Array.Empty<string>();

        /// <summary>
        /// <para type="description">Priority of the publish transactions: Low, Normal or High.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public PublishPriority? Priority { get; set; }

        /// <summary>
        /// <para type="description">Obsolete, kept for compatibility: same as -Priority High.</para>
        /// </summary>
        [Parameter(Mandatory = false, DontShow = true)]
        public SwitchParameter Republish { get; set; }

        /// <summary>
        /// <para type="description">Schedule the publish transactions to be deployed at this date and time instead of immediately.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public DateTimeOffset? DeployAt { get; set; }

        protected override void ProcessRecord()
        {
            _itemIds.AddRange(ItemId.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()));
        }

        protected override void EndProcessing()
        {
            if (_itemIds.Count > 0)
            {
                var targets = string.Join(", ", PublishTargetId);
                if (ShouldProcess(string.Join(", ", _itemIds), $"Publish to [{targets}]"))
                {
                    var request = new PublishRequest
                    {
                        Ids = _itemIds.ToList(),
                        TargetIdsOrPurposes = PublishTargetId.ToList(),
                        Priority = Priority ?? (Republish.IsPresent ? PublishPriority.High : (PublishPriority?)null),
                        // PublishInstruction is required by the API; DeployAt is optional inside it
                        PublishInstruction = new PublishInstruction { DeployAt = DeployAt }
                    };
                    WriteVerbose($"Publishing [{_itemIds.Count}] item(s) to [{targets}]");
                    InvokeApi(api => api.PublishAsync(request), "PublishTcmItemFailed", _itemIds, enumerateCollection: false);
                }
            }
            base.EndProcessing();
        }
    }
}
