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
using System.IO;
using System.Management.Automation;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Binary
{
    /// <summary>
    /// <para type="synopsis">Uploads a file as a new multimedia component.</para>
    /// <para type="description">New-TcmMultimediaComponent uploads a local file and creates a multimedia component in a folder, based on a multimedia schema.</para>
    /// </summary>
    /// <example>
    /// <code>New-TcmMultimediaComponent -FolderId "tcm:5-10-2" -Path "C:\images\logo.png" -SchemaId "tcm:5-8-8"</code>
    /// <para>Creates a multimedia component named logo.png.</para>
    /// </example>
    /// <example>
    /// <code>Get-ChildItem C:\images\*.jpg | New-TcmMultimediaComponent -FolderId "tcm:5-10-2" -SchemaId "tcm:5-8-8"</code>
    /// <para>Uploads every jpg in a directory.</para>
    /// </example>
    [Cmdlet(VerbsCommon.New, "TcmMultimediaComponent", SupportsShouldProcess = true)]
    [OutputType(typeof(Component))]
    public sealed class NewTcmMultimediaComponent : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the folder to create the component in, e.g. tcm:5-10-2.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateNotNullOrEmpty]
        public string FolderId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Path of the file to upload.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("FullName")]
        [ValidateNotNullOrEmpty]
        public string Path { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URI of the multimedia schema, e.g. tcm:5-8-8.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateNotNullOrEmpty]
        public string SchemaId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Title of the component; defaults to the file name.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? Title { get; set; }

        protected override void ProcessRecord()
        {
            var filePath = GetUnresolvedProviderPathFromPSPath(Path);
            var title = string.IsNullOrEmpty(Title) ? System.IO.Path.GetFileName(filePath) : Title!;
            if (!ShouldProcess(filePath, $"Upload as multimedia component [{title}] into {FolderId}")) return;
            try
            {
                using var stream = File.OpenRead(filePath);
                var component = Api().UploadMultimediaComponentAsync(new FileParameter(stream, System.IO.Path.GetFileName(filePath)), Escape(FolderId), title, SchemaId).GetAwaiter().GetResult();
                WriteObject(component);
            }
            catch (System.Exception ex)
            {
                WriteApiError(ex, "NewTcmMultimediaComponentFailed", filePath);
            }
        }
    }
}
