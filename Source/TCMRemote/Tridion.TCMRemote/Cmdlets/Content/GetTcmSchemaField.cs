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
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets.Content
{
    /// <summary>
    /// <para type="synopsis">Describes the fields of a Schema: names, types, required and multi-value, and a JSON template to fill.</para>
    /// <para type="description">Get-TcmSchemaField returns one object describing the content fields and metadata fields of a Schema. Pass the Schema itself or any item based on it, e.g. an existing component. Each field lists its Type, whether it is Required and MultiValue, the Category of keyword fields, the allowed Schemas of link fields, and nested Fields of embedded fields. ContentTemplate and MetadataTemplate show the JSON shape that New-TcmComponent -Content/-Metadata and Set-TcmItemField expect. Value formats: text as string, XHTML as HTML fragment or plain text, numbers as number, dates as ISO 8601, keywords as keyword title or TCM URI, component links as TCM URI, multimedia links as TCM URI or an http(s) URL or file path to upload, embedded fields as nested object (array when multi-value).</para>
    /// </summary>
    /// <example>
    /// <code>Get-TcmSchemaField -ItemId "tcm:4-109-8"</code>
    /// <para>Describes the fields of Schema tcm:4-109-8.</para>
    /// </example>
    /// <example>
    /// <code>(Get-TcmSchemaField -ItemId "tcm:4-276").ContentTemplate | ConvertTo-Json -Depth 10</code>
    /// <para>Shows the content JSON shape of the Schema used by component tcm:4-276.</para>
    /// </example>
    [Cmdlet(VerbsCommon.Get, "TcmSchemaField")]
    [OutputType(typeof(PSObject))]
    public sealed class GetTcmSchemaField : TcmApiCmdlet
    {
        /// <summary>
        /// <para type="description">TCM URI of a Schema, or of an item based on a Schema (component, or an item with a metadata schema).</para>
        /// </summary>
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("Id", "SchemaId")]
        [ValidateNotNullOrEmpty]
        public string ItemId { get; set; } = string.Empty;

        protected override void ProcessRecord()
        {
            try
            {
                var api = Api();
                var item = api.GetItemAsync(Escape(ItemId), null).GetAwaiter().GetResult();
                var schema = item as Schema;
                if (schema == null)
                {
                    var schemaLink = item is Component component ? component.Schema : GetMetadataSchemaLink(item);
                    if (schemaLink == null || string.IsNullOrEmpty(schemaLink.IdRef) || schemaLink.IdRef == "tcm:0-0-0")
                        throw new InvalidOperationException($"Item {ItemId} ({item.GetType().Name}) is not a Schema and is not based on one.");
                    schema = (Schema)api.GetItemAsync(Escape(schemaLink.IdRef), null).GetAwaiter().GetResult();
                }

                var result = new PSObject();
                result.Properties.Add(new PSNoteProperty("SchemaId", schema.Id));
                result.Properties.Add(new PSNoteProperty("Title", schema.Title));
                result.Properties.Add(new PSNoteProperty("Purpose", schema.Purpose?.ToString()));
                result.Properties.Add(new PSNoteProperty("RootElementName", schema.RootElementName));
                result.Properties.Add(new PSNoteProperty("ContentFields", Describe(schema.Fields)));
                result.Properties.Add(new PSNoteProperty("MetadataFields", Describe(schema.MetadataFields)));
                result.Properties.Add(new PSNoteProperty("ContentTemplate", Template(schema.Fields)));
                result.Properties.Add(new PSNoteProperty("MetadataTemplate", Template(schema.MetadataFields)));
                WriteObject(result);
            }
            catch (Exception ex)
            {
                WriteApiError(ex, "GetTcmSchemaFieldFailed", ItemId);
            }
        }

        internal static Link? GetMetadataSchemaLink(IdentifiableObject item) =>
            item.GetType().GetProperty("MetadataSchema")?.GetValue(item) as Link;

        internal static object[] Describe(FieldsDefinitionDictionary? fields)
        {
            if (fields == null) return Array.Empty<object>();
            return fields.Values.Select(DescribeField).Cast<object>().ToArray();
        }

        private static PSObject DescribeField(ItemFieldDefinition field)
        {
            var descriptor = new PSObject();
            descriptor.Properties.Add(new PSNoteProperty("Name", field.Name));
            descriptor.Properties.Add(new PSNoteProperty("Type", ShortType(field)));
            descriptor.Properties.Add(new PSNoteProperty("Required", field.MinOccurs > 0));
            descriptor.Properties.Add(new PSNoteProperty("MultiValue", field.MaxOccurs != 1));
            if (!string.IsNullOrEmpty(field.Description) && field.Description != field.Name)
                descriptor.Properties.Add(new PSNoteProperty("Description", field.Description));
            if (field.IsLocalizable == false)
                descriptor.Properties.Add(new PSNoteProperty("Localizable", false));
            descriptor.Properties.Add(new PSNoteProperty("ValueFormat", ValueFormat(field)));
            switch (field)
            {
                case KeywordFieldDefinition keyword:
                    descriptor.Properties.Add(new PSNoteProperty("Category", LinkInfo(keyword.Category)));
                    break;
                case MultimediaLinkFieldDefinition mm when mm.AllowedTargetSchemas?.Count > 0:
                    descriptor.Properties.Add(new PSNoteProperty("AllowedSchemas", mm.AllowedTargetSchemas.Select(LinkInfo).ToArray()));
                    break;
                case ComponentLinkFieldDefinition cl when cl.AllowedTargetSchemas?.Count > 0:
                    descriptor.Properties.Add(new PSNoteProperty("AllowedSchemas", cl.AllowedTargetSchemas.Select(LinkInfo).ToArray()));
                    break;
                case EmbeddedSchemaFieldDefinition embedded:
                    descriptor.Properties.Add(new PSNoteProperty("EmbeddedSchema", LinkInfo(embedded.EmbeddedSchema)));
                    descriptor.Properties.Add(new PSNoteProperty("Fields", Describe(embedded.EmbeddedFields)));
                    break;
            }
            return descriptor;
        }

        private static string ShortType(ItemFieldDefinition field) => field.GetType().Name.Replace("FieldDefinition", string.Empty);

        private static string ValueFormat(ItemFieldDefinition field) => field switch
        {
            EmbeddedSchemaFieldDefinition => "object with the embedded fields",
            KeywordFieldDefinition => "keyword title or TCM URI",
            MultimediaLinkFieldDefinition => "TCM URI of a multimedia component, or http(s) URL or file path to upload",
            ComponentLinkFieldDefinition => "TCM URI of a component",
            XhtmlFieldDefinition => "HTML fragment or plain text",
            NumberFieldDefinition => "number",
            DateFieldDefinition => "ISO 8601 date, e.g. 2026-12-22T09:00:00",
            _ => "text"
        };

        private static PSObject? LinkInfo(Link? link)
        {
            if (link == null) return null;
            var info = new PSObject();
            info.Properties.Add(new PSNoteProperty("Id", link.IdRef));
            info.Properties.Add(new PSNoteProperty("Title", link.Title));
            return info;
        }

        /// <summary>JSON-shaped example of the fields, with placeholder values, to fill in.</summary>
        internal static PSObject Template(FieldsDefinitionDictionary? fields)
        {
            var template = new PSObject();
            if (fields == null) return template;
            foreach (var field in fields.Values)
            {
                object? sample = field switch
                {
                    EmbeddedSchemaFieldDefinition embedded => Template(embedded.EmbeddedFields),
                    KeywordFieldDefinition keyword => $"<keyword title from {keyword.Category?.Title ?? "category"}>",
                    MultimediaLinkFieldDefinition => "<tcm:x-y of a multimedia component, or image URL>",
                    ComponentLinkFieldDefinition => "<tcm:x-y of a component>",
                    XhtmlFieldDefinition => "<p>text</p>",
                    NumberFieldDefinition => 0,
                    DateFieldDefinition => "2026-12-22T09:00:00",
                    _ => field.MinOccurs > 0 ? "<required text>" : "<text>"
                };
                template.Properties.Add(new PSNoteProperty(field.Name, field.MaxOccurs == 1 ? sample : new[] { sample }));
            }
            return template;
        }
    }
}
