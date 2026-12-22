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

namespace Tridion.TCMRemote.Cmdlets.Binary
{
    /// <summary>
    /// <para type="synopsis">Downloads the binary of a multimedia component to a file.</para>
    /// <para type="description">Get-TcmItemBinary saves the binary content of a multimedia component to -OutFile and returns the file.</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmItemBinary -ItemId "tcm:5-321" -OutFile "C:\temp\logo.png"</code>
    /// <para>Saves the image of multimedia component tcm:5-321.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmItemBinary", SupportsShouldProcess = true)]
    [OutputType(typeof(FileInfo))]
    public sealed class GetTcmItemBinary : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the multimedia component, e.g. tcm:5-321.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Path of the file to write. Existing files are overwritten.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 1)]
        [ValidateNotNullOrEmpty]
        public string OutFile { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            var path = GetUnresolvedProviderPathFromPSPath(OutFile);
            if (!ShouldProcess(path, $"Download binary of {ItemId}")) return;
            try
            {
                using var response = Api().DownloadItemBinaryAsync(Escape(ItemId)).GetAwaiter().GetResult();
                using (var file = File.Create(path))
                {
                    response.Stream.CopyTo(file);
                }
                WriteObject(new FileInfo(path));
            }
            catch (System.Exception ex)
            {
                WriteApiError(ex, "GetTcmItemBinaryFailed", ItemId);
            }
        }
    }
}
