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
    /// <para type="synopsis">Unpublishes one or more Tridion Sites items from one or more targets.</para>
    /// <para type="description">Unpublish-TcmItem removes the items from the selected targets.</para>
    /// <para type="description">Items received over the pipeline are collected and sent as one request, so the server creates the transactions in a single call. Returns the PublishTransactionsCreationResult from the server. Use -WhatIf to preview.</para>
    /// </summary>
    /// <example>
    /// <code>Unpublish-TcmItem -ItemId "tcm:1-2-64" -PublishTargetId "tcm:0-1-65537"</code>
    /// <para>Unpublishes a page from the specified target type.</para>
    /// </example>
    /// <example>
    /// <code>Unpublish-TcmItem -ItemId "tcm:1-2-64","tcm:1-3-64" -PublishTargetId "Live","Staging" -Priority High</code>
    /// <para>Unpublishes two pages from the Live and Staging purposes with high priority.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmItemsInContainer -ContainerId "tcm:1-5-4" | Where-Object { $_.Id -like "*-64" } | Unpublish-TcmItem -PublishTargetId "Staging"</code>
    /// <para>Unpublishes every page of a structure group in one request.</para>
    /// </example>
    [Cmdlet("Unpublish", "TcmItem", SupportsShouldProcess = true)]
    [OutputType(typeof(PublishTransactionsCreationResult))]
    public sealed class UnpublishTcmItem : TcmApiCmdlet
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

        protected override void ProcessRecord()
        {
            _itemIds.AddRange(ItemId.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()));
        }

        protected override void EndProcessing()
        {
            if (_itemIds.Count > 0)
            {
                var targets = string.Join(", ", PublishTargetId);
                if (ShouldProcess(string.Join(", ", _itemIds), $"Unpublish from [{targets}]"))
                {
                    var request = new UnPublishRequest
                    {
                        Ids = _itemIds.ToList(),
                        TargetIdsOrPurposes = PublishTargetId.ToList(),
                        Priority = Priority
                    };
                    WriteVerbose($"Unpublishing [{_itemIds.Count}] item(s) from [{targets}]");
                    InvokeApi(api => api.UnpublishAsync(request), "UnpublishTcmItemFailed", _itemIds, enumerateCollection: false);
                }
            }
            base.EndProcessing();
        }
    }
}
