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

namespace Tridion.TCMRemote.Cmdlets.Workflow
{
    /// <summary>
    /// <para type="synopsis">Returns the approval statuses.</para>
    /// <para type="description">Get-TcmApprovalStatus lists the approval statuses defined in the Content Manager, used by workflow and by Stop-TcmProcess.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmApprovalStatus</code>
    /// <para>Lists all approval statuses.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmApprovalStatus")]
    [OutputType(typeof(ApprovalStatus))]
    public sealed class GetTcmApprovalStatus : TcmApiCmdlet
    {
        protected override void ProcessRecord()
        {
            InvokeApi(api => api.GetApprovalStatusesAsync(null), "GetTcmApprovalStatusFailed", null);
        }
    }
}
