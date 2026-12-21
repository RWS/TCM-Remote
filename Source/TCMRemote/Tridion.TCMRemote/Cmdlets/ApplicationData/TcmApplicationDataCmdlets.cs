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
using System.Text;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.ApplicationData
{
    /// <summary>
    /// <para type="synopsis">Gets Application Data attached to an item, or lists the registered application ids.</para>
    /// <para type="description">Get-TcmApplicationData returns the Application Data stored on an item (subject). Use -AsString to decode the binary Data as UTF-8 text. Use -ListApplicationIds to list all application ids known to the system.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmApplicationData -ItemId "tcm:5-123" -ApplicationId "my:app" -AsString</code>
    /// <para>Returns the Application Data of my:app on component tcm:5-123, with Data decoded as text.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmApplicationData -ListApplicationIds</code>
    /// <para>Lists all application ids in use.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmApplicationData", DefaultParameterSetName = "BySubject")]
    [OutputType(typeof(OpenApiTCM30.ApplicationData), typeof(PSObject), typeof(string))]
    public sealed class GetTcmApplicationData : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item (subject) the Application Data is attached to. Use tcm:0-0-0 for global Application Data.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true, ParameterSetName = "BySubject")]
        [Alias("Id", "SubjectId")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Application id to return. When omitted, all Application Data on the item is returned.</para>
        /// </summary>
        [Parameter(Mandatory = false, Position = 1, ParameterSetName = "BySubject")]
        public string? ApplicationId { get; set; }

        /// <summary>
        /// <para type="description">Decodes Data as UTF-8 text and returns objects with ApplicationId, TypeId, Data (string), IsInherited and OwningRepositoryId.</para>
        /// </summary>
        [Parameter(Mandatory = false, ParameterSetName = "BySubject")]
        public SwitchParameter AsString { get; set; }

        /// <summary>
        /// <para type="description">Lists all application ids known to the system instead of reading Application Data.</para>
        /// </summary>
        [Parameter(Mandatory = true, ParameterSetName = "ListApplicationIds")]
        public SwitchParameter ListApplicationIds { get; set; }

        protected override void ProcessRecord()
        {
            if (ListApplicationIds.IsPresent)
            {
                InvokeApi(api => api.GetApplicationIdsAsync(), "GetTcmApplicationIdsFailed", null);
                return;
            }

            if (!AsString.IsPresent)
            {
                InvokeApi(api => api.GetAppDataForSubjectAsync(Escape(ItemId), ApplicationId!), "GetTcmApplicationDataFailed", ItemId);
                return;
            }

            try
            {
                var items = Api().GetAppDataForSubjectAsync(Escape(ItemId), ApplicationId!).GetAwaiter().GetResult();
                foreach (var appData in items ?? Enumerable.Empty<OpenApiTCM30.ApplicationData>())
                {
                    var result = new PSObject();
                    result.Properties.Add(new PSNoteProperty("ItemId", ItemId));
                    result.Properties.Add(new PSNoteProperty("ApplicationId", appData.ApplicationId));
                    result.Properties.Add(new PSNoteProperty("TypeId", appData.TypeId));
                    result.Properties.Add(new PSNoteProperty("Data", appData.Data == null ? null : Encoding.UTF8.GetString(appData.Data)));
                    result.Properties.Add(new PSNoteProperty("IsInherited", appData.IsInherited));
                    result.Properties.Add(new PSNoteProperty("OwningRepositoryId", appData.OwningRepositoryId));
                    WriteObject(result);
                }
            }
            catch (Exception ex)
            {
                WriteApiError(ex, "GetTcmApplicationDataFailed", ItemId);
            }
        }
    }

    /// <summary>
    /// <para type="synopsis">Creates or replaces Application Data on an item.</para>
    /// <para type="description">Set-TcmApplicationData stores data for an application id on an item (subject). Pass text with -Data (stored as UTF-8) or raw bytes with -Bytes. Existing data for the same application id is overwritten.</para>
    /// </summary>
    /// <example>
    /// <code>Set-TcmApplicationData -ItemId "tcm:5-123" -ApplicationId "my:app" -Data '{"reviewed":true}' -TypeId "application/json"</code>
    /// <para>Stores a JSON document as Application Data of my:app on tcm:5-123.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Set, "TcmApplicationData", SupportsShouldProcess = true, DefaultParameterSetName = "Text")]
    public sealed class SetTcmApplicationData : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item (subject). Use tcm:0-0-0 for global Application Data.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id", "SubjectId")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Application id the data belongs to. Use a unique value such as a URI or GUID.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 1)]
        [ValidateNotNullOrEmpty]
        public string ApplicationId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Text to store, encoded as UTF-8.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 2, ParameterSetName = "Text")]
        [AllowEmptyString]
        public string Data { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Raw bytes to store.</para>
        /// </summary>
        [Parameter(Mandatory = true, ParameterSetName = "Bytes")]
        public byte[] Bytes { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// <para type="description">Optional free-form type identifier for the data, e.g. a MIME type.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? TypeId { get; set; }

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ItemId, $"Set Application Data [{ApplicationId}]"))
                return;

            var appData = new OpenApiTCM30.ApplicationData
            {
                ApplicationId = ApplicationId,
                Data = ParameterSetName == "Bytes" ? Bytes : Encoding.UTF8.GetBytes(Data),
                TypeId = TypeId
            };
            InvokeApi(api => api.SaveAppDataForSubjectAsync(Escape(ItemId), new List<OpenApiTCM30.ApplicationData> { appData }),
                "SetTcmApplicationDataFailed", ItemId);
        }
    }

    /// <summary>
    /// <para type="synopsis">Removes Application Data from an item.</para>
    /// <para type="description">Remove-TcmApplicationData deletes the Application Data of one application id from an item (subject).</para>
    /// </summary>
    /// <example>
    /// <code>Remove-TcmApplicationData -ItemId "tcm:5-123" -ApplicationId "my:app"</code>
    /// <para>Deletes the Application Data of my:app from tcm:5-123.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Remove, "TcmApplicationData", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    public sealed class RemoveTcmApplicationData : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the item (subject). Use tcm:0-0-0 for global Application Data.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id", "SubjectId")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Application id whose data is removed.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 1, ValueFromPipelineByPropertyName = true)]
        [ValidateNotNullOrEmpty]
        public string ApplicationId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            if (!ShouldProcess(ItemId, $"Remove Application Data [{ApplicationId}]"))
                return;
            InvokeApi(api => api.DeleteAppDataForSubjectAsync(Escape(ItemId), ApplicationId), "RemoveTcmApplicationDataFailed", ItemId);
        }
    }
}
