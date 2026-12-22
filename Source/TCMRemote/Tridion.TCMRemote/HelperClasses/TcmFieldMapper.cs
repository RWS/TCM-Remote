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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.HelperClasses
{
    /// <summary>
    /// Maps JSON field values onto Schema-based content and metadata (FieldsValueDictionary), like the import_component_json and
    /// update_item_fields tools of the R&amp;D Content Manager MCP server:
    /// keyword fields accept a keyword title, link fields accept a TCM URI (made BluePrint-context correct),
    /// multimedia link fields also accept an http(s) URL or local file that is uploaded as multimedia component,
    /// XHTML fields accept an HTML fragment or plain text.
    /// </summary>
    internal sealed class TcmFieldMapper
    {
        private const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";
        private static readonly Regex UniquenessConflictRegex = new Regex(@"Source or sources of conflict: (tcm:[0-9-]+)", RegexOptions.Compiled);

        private readonly OpenApiTCM30Client _api;
        private readonly string _containerId;
        private readonly int _publicationId;
        private readonly Action<string> _warn;
        private readonly Dictionary<string, ICollection<Keyword>> _keywordsByCategory = new Dictionary<string, ICollection<Keyword>>(StringComparer.OrdinalIgnoreCase);
        private string? _defaultMultimediaSchemaId;

        /// <summary>Multimedia components created while mapping (uploaded from URLs or files).</summary>
        internal List<IdentifiableObject> CreatedMultimediaComponents { get; } = new List<IdentifiableObject>();

        internal TcmFieldMapper(OpenApiTCM30Client api, string containerId, Action<string> warn)
        {
            _api = api;
            _containerId = containerId;
            _publicationId = TcmJson.GetPublicationId(containerId);
            _warn = warn;
        }

        /// <summary>Builds new field values from JSON. Unknown fields are reported and skipped.</summary>
        internal FieldsValueDictionary Map(JObject source, FieldsDefinitionDictionary? definitions, string path = "")
        {
            var result = new FieldsValueDictionary();
            if (definitions == null || definitions.Count == 0)
            {
                if (source.Properties().Any(p => !IsPseudoField(p.Name)))
                    _warn($"Fields were given{Describe(path)}, but the Schema defines none; they were ignored.");
                return result;
            }
            foreach (var property in source.Properties())
            {
                if (IsPseudoField(property.Name)) continue;
                if (!TryGetDefinition(definitions, property.Name, out var definition))
                {
                    _warn($"Field '{path}{property.Name}' does not exist in the Schema and was ignored. Known fields: {string.Join(", ", definitions.Keys)}.");
                    continue;
                }
                if (property.Value.Type == JTokenType.Null) continue;
                result[definition.Name] = ConvertValue(property.Value, definition, path + definition.Name);
            }
            SortBySchema(result, definitions);
            return result;
        }

        /// <summary>
        /// Puts the fields in Schema order: the Content Manager serializes the dictionary to XML in this order and
        /// rejects elements out of sequence. Entries that are no fields (such as "$type") stay in front.
        /// </summary>
        internal static void SortBySchema(FieldsValueDictionary fields, FieldsDefinitionDictionary definitions)
        {
            var entries = fields.ToList();
            fields.Clear();
            foreach (var entry in entries.Where(e => !definitions.ContainsKey(e.Key)))
                fields[entry.Key] = entry.Value;
            foreach (var name in definitions.Keys)
            {
                foreach (var entry in entries.Where(e => e.Key == name))
                    fields[entry.Key] = entry.Value;
            }
        }

        /// <summary>Merges JSON into existing field values; returns the number of changed fields.</summary>
        internal int Merge(FieldsValueDictionary target, JObject source, FieldsDefinitionDictionary? definitions, string path = "")
        {
            if (definitions == null || definitions.Count == 0)
                throw new ArgumentException($"The Schema defines no fields{Describe(path)}.");
            int changed = 0;
            foreach (var property in source.Properties())
            {
                if (IsPseudoField(property.Name)) continue;
                if (!TryGetDefinition(definitions, property.Name, out var definition))
                    throw new ArgumentException($"Field '{path}{property.Name}' does not exist in the Schema. Known fields: {string.Join(", ", definitions.Keys)}.");

                string fieldPath = path + definition.Name;
                if (property.Value.Type == JTokenType.Null)
                {
                    if (target.Remove(definition.Name)) changed++;
                    continue;
                }

                target.TryGetValue(definition.Name, out var existing);
                if (definition is EmbeddedSchemaFieldDefinition embedded && existing != null)
                {
                    if (definition.MaxOccurs == 1 && property.Value is JObject sourceObject)
                    {
                        var existingFields = ToFieldsValueDictionary(existing);
                        changed += Merge(existingFields, sourceObject, embedded.EmbeddedFields, fieldPath + ".");
                        target[definition.Name] = existingFields;
                        continue;
                    }
                    if (definition.MaxOccurs != 1 && property.Value is JArray sourceArray)
                    {
                        // positional merge: value i merges into existing value i, extra values are appended
                        var existingValues = (TcmJson.FromApiObject(existing) as JArray)?.Select(ToFieldsValueDictionary).ToList() ?? new List<FieldsValueDictionary>();
                        for (int i = 0; i < sourceArray.Count; i++)
                        {
                            if (sourceArray[i] is not JObject item)
                                throw new ArgumentException($"Field '{fieldPath}[{i}]' must be an object with the embedded fields.");
                            if (i < existingValues.Count)
                                changed += Merge(existingValues[i], item, embedded.EmbeddedFields, $"{fieldPath}[{i}].");
                            else
                            {
                                existingValues.Add(WithTypeMarker(Map(item, embedded.EmbeddedFields, $"{fieldPath}[{i}].")));
                                changed++;
                            }
                        }
                        target[definition.Name] = existingValues.ToArray();
                        continue;
                    }
                }

                target[definition.Name] = ConvertValue(property.Value, definition, fieldPath);
                changed++;
            }
            SortBySchema(target, definitions);
            return changed;
        }

        private object? ConvertValue(JToken value, ItemFieldDefinition definition, string path)
        {
            if (definition.MaxOccurs == 1)
            {
                if (value is JArray array)
                {
                    if (array.Count == 0) return null;
                    if (array.Count > 1) _warn($"Field '{path}' holds one value; only the first of {array.Count} values was used.");
                    value = array[0];
                }
                return ConvertSingle(value, definition, path);
            }
            var values = value is JArray many ? many.ToList() : new List<JToken> { value };
            return values.Select((v, i) => ConvertSingle(v, definition, $"{path}[{i}]")).ToArray();
        }

        private object? ConvertSingle(JToken value, ItemFieldDefinition definition, string path)
        {
            switch (definition)
            {
                case EmbeddedSchemaFieldDefinition embedded:
                    if (value is not JObject embeddedObject)
                        throw new ArgumentException($"Field '{path}' is an embedded field: give an object with its fields ({string.Join(", ", embedded.EmbeddedFields?.Keys ?? (IEnumerable<string>)Array.Empty<string>())}).");
                    return WithTypeMarker(Map(embeddedObject, embedded.EmbeddedFields, path + "."));

                case KeywordFieldDefinition keywordField:
                    return GetKeywordLink(value, keywordField, path);

                case MultimediaLinkFieldDefinition mmField:
                    return GetMultimediaLink(value, mmField.AllowedTargetSchemas?.FirstOrDefault()?.IdRef, path);

                case ComponentLinkFieldDefinition componentField:
                    var uri = GetUri(value);
                    if (uri != null) return new Link { IdRef = TcmJson.InContextOf(uri, _publicationId) };
                    if (componentField.AllowMultimediaLinks == true && IsUploadSource(GetString(value)))
                        return GetMultimediaLink(value, null, path);
                    throw new ArgumentException($"Field '{path}' is a component link: give the TCM URI of a component.");

                case NumberFieldDefinition:
                    if (value.Type == JTokenType.Integer || value.Type == JTokenType.Float) return value.Value<double>();
                    if (double.TryParse(GetString(value), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return number;
                    throw new ArgumentException($"Field '{path}' is a number field; '{value}' is not a number.");

                case DateFieldDefinition:
                    var dateText = GetString(value);
                    if (DateTime.TryParse(dateText, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date))
                        return date.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
                    throw new ArgumentException($"Field '{path}' is a date field; '{dateText}' is not a date (use ISO 8601, e.g. 2026-12-22T09:00:00).");

                case XhtmlFieldDefinition:
                    return ToXhtml(GetString(value));

                default:
                    return GetString(value);
            }
        }

        private Link GetKeywordLink(JToken value, KeywordFieldDefinition definition, string path)
        {
            var uri = GetUri(value);
            if (uri != null)
                return new Link { IdRef = TcmJson.InContextOf(uri, _publicationId) };

            var title = GetString(value);
            var categoryId = definition.Category?.IdRef;
            if (string.IsNullOrEmpty(categoryId))
                throw new ArgumentException($"Field '{path}' is a keyword field without category; give the keyword's TCM URI.");
            categoryId = TcmJson.InContextOf(categoryId!, _publicationId);
            if (!_keywordsByCategory.TryGetValue(categoryId, out var keywords))
            {
                keywords = _api.GetKeywordsAsync(categoryId.Replace(":", "_")).GetAwaiter().GetResult() ?? new List<Keyword>();
                _keywordsByCategory[categoryId] = keywords;
            }
            var keyword = keywords.FirstOrDefault(k => string.Equals(k.Title, title, StringComparison.OrdinalIgnoreCase))
                ?? keywords.FirstOrDefault(k => string.Equals(k.Key, title, StringComparison.OrdinalIgnoreCase));
            if (keyword == null)
            {
                var available = string.Join(", ", keywords.Select(k => k.Title).Take(40));
                throw new ArgumentException($"Field '{path}': no keyword '{title}' in category {definition.Category?.Title ?? categoryId}. Available: {available}.");
            }
            return new Link { IdRef = keyword.Id };
        }

        private Link GetMultimediaLink(JToken value, string? schemaId, string path)
        {
            var uri = GetUri(value);
            if (uri != null)
                return new Link { IdRef = TcmJson.InContextOf(uri, _publicationId) };

            var source = GetString(value);
            if (!IsUploadSource(source))
                throw new ArgumentException($"Field '{path}' is a multimedia link: give the TCM URI of a multimedia component, or an http(s) URL or file path to upload.");

            schemaId = string.IsNullOrEmpty(schemaId) ? GetDefaultMultimediaSchemaId() : TcmJson.InContextOf(schemaId!, _publicationId);
            if (string.IsNullOrEmpty(schemaId))
                throw new ArgumentException($"Field '{path}': no multimedia schema is allowed by the field and the publication has no default multimedia schema.");

            string fileName = GetFileName(source);
            try
            {
                using var stream = OpenUploadSource(source);
                var component = _api.UploadMultimediaComponentAsync(new FileParameter(stream, fileName), _containerId.Replace(":", "_"), fileName, schemaId).GetAwaiter().GetResult();
                CreatedMultimediaComponents.Add(component);
                return new Link { IdRef = component.Id };
            }
            catch (OpenApiTCM30Exception ex) when (ex.StatusCode == 409)
            {
                // a component with this title already exists in the folder: link it
                var match = UniquenessConflictRegex.Match(ex.Response ?? ex.Message);
                if (match.Success)
                {
                    _warn($"Field '{path}': multimedia component '{fileName}' already exists, linked {match.Groups[1].Value}.");
                    return new Link { IdRef = match.Groups[1].Value };
                }
                throw;
            }
        }

        private string? GetDefaultMultimediaSchemaId()
        {
            if (_defaultMultimediaSchemaId == null && _publicationId > 0)
            {
                var publication = _api.GetItemAsync($"tcm_0-{_publicationId}-1", null).GetAwaiter().GetResult() as Repository;
                _defaultMultimediaSchemaId = publication?.DefaultMultimediaSchema?.IdRef ?? string.Empty;
            }
            return _defaultMultimediaSchemaId;
        }

        private static Stream OpenUploadSource(string source)
        {
            if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                using var http = TcmHttpClientFactory.Create(ignoreSslErrors: false, timeout: TimeSpan.FromMinutes(2));
                var bytes = http.GetByteArrayAsync(source).GetAwaiter().GetResult();
                return new MemoryStream(bytes);
            }
            var path = source.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ? new Uri(source).LocalPath : source;
            return File.OpenRead(path);
        }

        private static bool IsUploadSource(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            if (value!.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                return true;
            try { return Path.IsPathRooted(value) && File.Exists(value); }
            catch (ArgumentException) { return false; }
        }

        private static string GetFileName(string source)
        {
            var path = source;
            if (Uri.TryCreate(source, UriKind.Absolute, out var uri) && !uri.IsFile) path = uri.AbsolutePath;
            else if (source.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) path = new Uri(source).LocalPath;
            var name = Uri.UnescapeDataString(path.Replace('\\', '/').Split('/').Last());
            return string.IsNullOrWhiteSpace(name) ? $"upload-{Guid.NewGuid():N}" : name;
        }

        /// <summary>Returns an XHTML fragment: markup is kept (namespace added when missing), plain text is escaped into paragraphs.</summary>
        internal static string ToXhtml(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var value = text!.Trim();
            if (value.Contains(XhtmlNamespace)) return value;
            if (value.StartsWith("<"))
                return $"<div xmlns=\"{XhtmlNamespace}\">{value}</div>";
            var paragraphs = Regex.Split(value, @"\r?\n\s*\r?\n")
                .Select(p => WebUtility.HtmlEncode(p.Trim()).Replace("\r\n", "<br/>").Replace("\n", "<br/>"))
                .Where(p => p.Length > 0);
            return string.Concat(paragraphs.Select(p => $"<p xmlns=\"{XhtmlNamespace}\">{p}</p>"));
        }

        private static FieldsValueDictionary WithTypeMarker(FieldsValueDictionary fields)
        {
            // embedded field values are typed objects in the REST API, as returned by the server
            var result = new FieldsValueDictionary { ["$type"] = "FieldsValueDictionary" };
            foreach (var pair in fields)
                if (pair.Key != "$type") result[pair.Key] = pair.Value;
            return result;
        }

        private static FieldsValueDictionary ToFieldsValueDictionary(object? value)
        {
            if (value is FieldsValueDictionary fields) return WithTypeMarker(fields);
            var result = new FieldsValueDictionary { ["$type"] = "FieldsValueDictionary" };
            if (TcmJson.FromApiObject(value) is JObject jObject)
                foreach (var property in jObject.Properties())
                    if (property.Name != "$type") result[property.Name] = property.Value;
            return result;
        }

        private static bool TryGetDefinition(FieldsDefinitionDictionary definitions, string name, out ItemFieldDefinition definition)
        {
            if (definitions.TryGetValue(name, out definition!)) return true;
            var match = definitions.FirstOrDefault(d => string.Equals(d.Key, name, StringComparison.OrdinalIgnoreCase));
            definition = match.Value;
            return definition != null;
        }

        private static bool IsPseudoField(string name) => name.StartsWith("tcm:", StringComparison.OrdinalIgnoreCase) || name == "$type" || name == "@id";

        private static string? GetUri(JToken value)
        {
            if (value is JObject obj)
            {
                var idRef = obj.Properties().FirstOrDefault(p => string.Equals(p.Name, "IdRef", StringComparison.OrdinalIgnoreCase) || string.Equals(p.Name, "Id", StringComparison.OrdinalIgnoreCase));
                return idRef?.Value.ToString();
            }
            var text = GetString(value);
            return TcmJson.IsTcmUri(text) || (text?.StartsWith("ecl:", StringComparison.OrdinalIgnoreCase) ?? false) ? text!.Trim() : null;
        }

        private static string GetString(JToken value) => value.Type == JTokenType.String ? value.Value<string>()! : value.ToString(Newtonsoft.Json.Formatting.None, Array.Empty<Newtonsoft.Json.JsonConverter>()).Trim('"'); // the params overload exists in every Newtonsoft.Json 13.x; PowerShell 7.4 loads 13.0.3 which lacks ToString(Formatting)

        private static string Describe(string path) => string.IsNullOrEmpty(path) ? string.Empty : $" for '{path.TrimEnd('.')}'";
    }
}
