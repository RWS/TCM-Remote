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
using System.Management.Automation;
using Newtonsoft.Json.Linq;
using Tridion.TCMRemote.HelperClasses;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Content
{
    /// <summary>
    /// <para type="synopsis">Creates a Component with content and metadata field values.</para>
    /// <para type="description">New-TcmComponent creates a Component in a folder, based on a Schema, and fills its fields from a JSON object, hashtable or PSCustomObject. Run Get-TcmSchemaField first to see the field names, types and a fill-in template. Values are converted per field type: rich text (Xhtml) accepts plain text (paragraphs on blank lines) or HTML markup; keyword fields accept the keyword title or TCM URI; component links accept a TCM URI; multimedia links accept a TCM URI, or an http(s) URL or local file path which is uploaded as a new multimedia component in the same folder; embedded fields take a nested object, or an array of objects when multi-valued. Unknown field names are reported as warnings.</para>
    /// </summary>
    /// <example>
    /// <code>New-TcmComponent -FolderId "tcm:4-56-2" -SchemaId "tcm:4-109-8" -Title "Launch news" -Content @{ headline = "We launched"; articleBody = @(@{ subheading = "Intro"; content = "First paragraph.`n`nSecond paragraph." }) }</code>
    /// <para>Creates a News Article component with a headline and one article body section.</para>
    /// </example>
    /// <example>
    /// <code>New-TcmComponent -FolderId "tcm:4-56-2" -SchemaId "tcm:4-109-8" -Title "Launch news" -Content '{"headline":"We launched","articleBody":[{"content":"&lt;p&gt;Hello &lt;b&gt;world&lt;/b&gt;&lt;/p&gt;"}]}' -Metadata '{"standardMeta":{"description":"Launch announcement"}}'</code>
    /// <para>Creates a component from JSON content with HTML rich text, and sets metadata.</para>
    /// </example>
    [Cmdlet(VerbsCommon.New, "TcmComponent", SupportsShouldProcess = true)]
    [OutputType(typeof(Component))]
    public sealed class NewTcmComponent : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of the folder to create the component in, e.g. tcm:4-56-2.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0)]
        [Alias("ContainerId", "Folder")]
        [ValidateNotNullOrEmpty]
        public string FolderId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">TCM URI of the Schema (purpose Component); it is resolved in the folder's publication.</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 1)]
        [Alias("Schema")]
        [ValidateNotNullOrEmpty]
        public string SchemaId { get; set; } = string.Empty;

        /// <summary>
        /// <para type="description">Title of the component; it must be unique in the folder. When omitted, the value of a "tcm:Title" property in -Content is used.</para>
        /// </summary>
        [Parameter(Mandatory = false, Position = 2)]
        [Alias("Name")]
        public string? Title { get; set; }

        /// <summary>
        /// <para type="description">Content field values, as JSON object, hashtable or PSCustomObject keyed by field name (see Get-TcmSchemaField).</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public object? Content { get; set; }

        /// <summary>
        /// <para type="description">Metadata field values, as JSON object, hashtable or PSCustomObject keyed by metadata field name.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public object? Metadata { get; set; }

        /// <summary>
        /// <para type="description">Leaves the new component checked out.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public SwitchParameter NoCheckIn { get; set; }

        protected override void ProcessRecord()
        {
            JObject? content = null;
            try
            {
                content = Content == null ? new JObject() : TcmJson.ToJObject(Content, nameof(Content));
                var metadata = Metadata == null ? null : TcmJson.ToJObject(Metadata, nameof(Metadata));
                var title = Title;
                if (string.IsNullOrWhiteSpace(title))
                    title = content.Value<string>("tcm:Title");
                if (string.IsNullOrWhiteSpace(title))
                    throw new ArgumentException("Give -Title (or a \"tcm:Title\" property in -Content).");

                if (!ShouldProcess($"Component [{title}] in {FolderId}", "Create"))
                    return;

                var api = Api();
                var schemaId = TcmJson.InContextOf(SchemaId.Trim(), FolderId.Trim());
                var schema = api.GetItemAsync(Escape(schemaId), null).GetAwaiter().GetResult() as Schema
                             ?? throw new ArgumentException($"{schemaId} is not a Schema.");
                if (schema.Purpose != null && schema.Purpose != SchemaPurpose.Component)
                    WriteWarning($"Schema {schemaId} has purpose {schema.Purpose}; a Component schema is expected.");

                var mapper = new TcmFieldMapper(api, FolderId.Trim(), WriteWarning);
                var component = (Component)api.GetDefaultModelAsync(ModelType.Component, FolderId.Trim()).GetAwaiter().GetResult();
                component.Title = title;
                component.Schema = new Link { IdRef = schema.Id };
                component.Content = mapper.Map(content, schema.Fields);
                if (metadata != null)
                    component.Metadata = mapper.Map(metadata, schema.MetadataFields);

                WriteVerbose($"Creating component [{title}] in {FolderId} with schema {schema.Id}");
                var created = api.CreateAsync(component, !NoCheckIn.IsPresent).GetAwaiter().GetResult();
                foreach (var multimedia in mapper.CreatedMultimediaComponents)
                    WriteVerbose($"Uploaded multimedia component {multimedia.Id} [{multimedia.Title}]");
                WriteObject(created);
            }
            catch (Exception ex)
            {
                WriteApiError(ex, "NewTcmComponentFailed", Title ?? FolderId);
            }
        }
    }
}
