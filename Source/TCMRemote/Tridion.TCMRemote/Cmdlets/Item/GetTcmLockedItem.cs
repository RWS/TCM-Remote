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
    /// <para type="synopsis">Returns locked items: checked out, permanently locked, new or in workflow.</para>
    /// <para type="description">Get-TcmLockedItem returns the items locked by you, by another user (-LockUserId) or by anyone (-ForAllUsers, requires administrator rights).</para>
    /// <para type="description">With -PageIndex the paged endpoint of Tridion Sites 10.1.4 and later is used; continue with the next -PageIndex while -Verbose reports that more results are available.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmLockedItem</code>
    /// <para>Returns the items you have locked.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmLockedItem -ForAllUsers -LockFilter CheckedOut | Undo-TcmCheckOut -WhatIf</code>
    /// <para>Shows which checked-out items of all users would be undone.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmLockedItem -ForAllUsers -PageIndex 0 -PageSize 100</code>
    /// <para>Returns the first 100 locked items (Tridion Sites 10.1.4+).</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmLockedItem", DefaultParameterSetName = "All")]
    [OutputType(typeof(RepositoryLocalObject))]
    public sealed class GetTcmLockedItem : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Return the locked items of all users. Requires administrator rights.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter ForAllUsers { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of the user whose locked items to return, e.g. tcm:0-11-65552.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? LockUserId { get; set; }

        /// <summary>
        /// <para type="description">Only return items with these lock types.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public LockType[]? LockFilter { get; set; }

        /// <summary>
        /// <para type="description">Maximum number of results.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public int? ResultLimit { get; set; }

        /// <summary>
        /// <para type="description">Zero-based page to return (Tridion Sites 10.1.4+).</para>
        /// </summary>
        [Parameter(Mandatory = true, ParameterSetName = "Paged")]
        [ValidateRange(0, int.MaxValue)]
        public int PageIndex { get; set; }

        /// <summary>
        /// <para type="description">Number of items per page (Tridion Sites 10.1.4+).</para>
        /// </summary>
        [Parameter(Mandatory = false, ParameterSetName = "Paged")]
        [ValidateRange(1, 10000)]
        public int? PageSize { get; set; }

        protected override void ProcessRecord()
        {
            var filter = NullIfEmpty(LockFilter);
            bool? forAll = ForAllUsers.IsPresent ? true : (bool?)null;
            if (ParameterSetName == "Paged")
                InvokeApi(api => api.GetLockedItemsPageAsync(PageIndex, PageSize, forAll, LockUserId!, filter!, null!, ResultLimit), "GetTcmLockedItemFailed", null);
            else
                InvokeApi(api => api.GetLockedItemsAsync(forAll, LockUserId!, filter!, null!, ResultLimit), "GetTcmLockedItemFailed", null);
        }
    }
}
