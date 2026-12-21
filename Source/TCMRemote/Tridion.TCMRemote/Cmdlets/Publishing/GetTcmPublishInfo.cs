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

namespace Tridion.TCMRemote.Cmdlets.Publishing
{
    /// <summary>
    /// <para type="synopsis">Returns where an item is published.</para>
    /// <para type="description">Get-TcmPublishInfo lists the targets, publications and publish dates the item is currently published to.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmPublishInfo -ItemId "tcm:5-456-64"</code>
    /// <para>Shows where page tcm:5-456-64 is published.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmPublishInfo")]
    [OutputType(typeof(PublishInfo))]
    public sealed class GetTcmPublishInfo : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item, e.g. tcm:5-456-64.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            InvokeApi(api => api.GetPublishedToAsync(Escape(ItemId)), "GetTcmPublishInfoFailed", ItemId);
        }
    }
}
