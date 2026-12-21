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

using System.Linq;
using System.Management.Automation;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Translation
{
    /// <summary>
    /// <para type="synopsis">Creates a translation job for one or more items.</para>
    /// <para type="description">New-TcmTranslationJob creates a push job (send items from a source publication to its translation targets) or a pull job (fetch a translation of a source item into the current target publication).</para>
    /// <para type="description">For a single item without -Title or -AutoSend the dedicated pushTranslation/pullTranslation endpoints are used. Otherwise the server's default job data for the items is fetched, the title applied, and the job created.</para>
    /// </summary>
    /// <example>
    /// <code>New-TcmTranslationJob -ItemId "tcm:5-123" -JobType PushJob</code>
    /// <para>Creates a push translation job for component tcm:5-123.</para>
    /// </example>
    /// <example>
    /// <code>New-TcmTranslationJob -ItemId "tcm:5-123","tcm:5-124" -JobType PushJob -Title "Spring campaign" -AutoSend</code>
    /// <para>Creates a push job for two components with a title and sends it to the translation system immediately.</para>
    /// </example>
    /// <example>
    /// <code>Get-TcmItemsInContainer -ContainerId "tcm:5-10-2" | Where-Object { $_.GetType().Name -eq 'Component' } | ForEach-Object Id | New-TcmTranslationJob -JobType PushJob -Title "Folder translation"</code>
    /// <para>Creates one push job for all components in a folder.</para>
    /// </example>
    [Cmdlet(VerbsCommon.New, "TcmTranslationJob", SupportsShouldProcess = true)]
    [OutputType(typeof(TranslationJob))]
    public sealed class NewTcmTranslationJob : TcmApiCmdlet
    {
        private readonly System.Collections.Generic.List<string> _itemIds = new System.Collections.Generic.List<string>();

        /// <summary>
        /// <para type="description">TCM URIs of the items to translate. Accepts pipeline input; all piped items go into one job.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id")]
        [ValidateNotNullOrEmpty]
        public string[] ItemId { get; set; } = System.Array.Empty<string>();

        /// <summary>
        /// <para type="description">PushJob sends source items to translation, PullJob fetches a translation into the target publication.</para>
        /// </summary>
        [Parameter(Mandatory = true)]
        [ValidateSet("PushJob", "PullJob")]
        public string JobType { get; set; } = "PushJob";

        /// <summary>
        /// <para type="description">Title of the translation job.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public string? Title { get; set; }

        /// <summary>
        /// <para type="description">Send the job to the translation system right after creating it.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter AutoSend { get; set; }

        protected override void ProcessRecord()
        {
            _itemIds.AddRange(ItemId.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()));
        }

        protected override void EndProcessing()
        {
            if (_itemIds.Count == 0) { base.EndProcessing(); return; }
            var target = string.Join(", ", _itemIds);
            if (!ShouldProcess(target, $"Create {JobType} translation job"))
            {
                base.EndProcessing();
                return;
            }

            bool push = JobType == "PushJob";
            if (_itemIds.Count == 1 && string.IsNullOrEmpty(Title) && !AutoSend.IsPresent)
            {
                var id = Escape(_itemIds[0]);
                InvokeApi(api => push ? api.PushTranslationAsync(id) : api.PullTranslationAsync(id), "NewTcmTranslationJobFailed", target);
            }
            else
            {
                InvokeApi(async api =>
                {
                    var job = await api.FetchTranslationJobDefaultDataAsync(_itemIds, push ? TranslationJobType.PushJob : TranslationJobType.PullJob).ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(Title)) job.Title = Title;
                    return await api.CreateTranslationJobAsync(job, AutoSend.IsPresent).ConfigureAwait(false);
                }, "NewTcmTranslationJobFailed", target);
            }
            base.EndProcessing();
        }
    }
}
