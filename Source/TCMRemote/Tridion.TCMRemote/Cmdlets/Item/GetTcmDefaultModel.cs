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
    /// <para type="synopsis">Returns a new, unsaved item of a given type with server defaults filled in.</para>
    /// <para type="description">Get-TcmDefaultModel is the starting point to create items: set the properties you need on the returned object and pass it to New-TcmItem.</para>
    /// </summary>
    /// <example>
    /// <code>$folder = Get-TcmDefaultModel -ModelType Folder -ContainerId "tcm:5-2-2"; $folder.Title = "Campaigns"; New-TcmItem -Item $folder</code>
    /// <para>Creates a folder named Campaigns in folder tcm:5-2-2.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmDefaultModel")]
    [OutputType(typeof(IdentifiableObject))]
    public sealed class GetTcmDefaultModel : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Type of item to create, e.g. Component, Folder, Page, StructureGroup, Keyword.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0)]
        public ModelType ModelType { get; set; }

        /// <summary>
        /// <para type="description">TCM URI of the container (folder, structure group, category or publication) the new item will be created in.</para>
        /// </summary>
        [Parameter(Mandatory = false, Position = 1)]
        public string? ContainerId { get; set; }

        protected override void ProcessRecord()
        {
            InvokeApi(api => api.GetDefaultModelAsync(ModelType, ContainerId!), "GetTcmDefaultModelFailed", ModelType);
        }
    }
}
