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

namespace Tridion.TCMRemote.Cmdlets.SystemInfo
{
    /// <summary>
    /// <para type="synopsis">Returns the health status or the installed capabilities of the Content Manager.</para>
    /// <para type="description">Get-TcmSystemInfo -Health calls the REST health check. Get-TcmSystemInfo -Capabilities returns the installed add-ons and their URLs, such as Access Management and Translation Manager.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmSystemInfo -Health</code>
    /// <para>Returns the health status of the REST API.</para>
    /// </example>
    /// <example>
    /// <code>(Get-TcmSystemInfo -Capabilities).Links</code>
    /// <para>Returns the URLs of the installed capabilities.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmSystemInfo", DefaultParameterSetName = "Health")]
    [OutputType(typeof(ApiStatus), typeof(Capabilities))]
    public sealed class GetTcmSystemInfo : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">Return the REST API health status (default).</para>
        /// </summary>
        [Parameter(Mandatory = false, ParameterSetName = "Health")]
        public SwitchParameter Health { get; set; }

        /// <summary>
        /// <para type="description">Return the installed capabilities.</para>
        /// </summary>
        [Parameter(Mandatory = true, ParameterSetName = "Capabilities")]
        public SwitchParameter Capabilities { get; set; }

        protected override void ProcessRecord()
        {
            if (ParameterSetName == "Capabilities")
                InvokeApi(api => api.CapabilitiesAsync(), "GetTcmSystemInfoFailed", null);
            else
                InvokeApi(api => api.HealthCheckAsync(), "GetTcmSystemInfoFailed", null);
        }
    }
}
