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
using System.Collections;
using System.Management.Automation;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Tridion.TCMRemote.HelperClasses
{
    /// <summary>
    /// Conversions between PowerShell values (hashtables, PSCustomObjects, JSON strings) and Newtonsoft JSON tokens,
    /// plus TCM URI helpers. Field values travel as JSON so cmdlets behave the same from PowerShell and from MCP.
    /// </summary>
    internal static class TcmJson
    {
        private static readonly Regex TcmUriRegex = new Regex(@"^tcm:(\d+)-(\d+)(-(-?\d+))?(-v\d+)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        internal static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore
        };

        internal static JsonSerializer Serializer => JsonSerializer.Create(Settings);

        /// <summary>Converts a hashtable, PSCustomObject, JSON string, array or scalar to a JToken.</summary>
        internal static JToken? ToJToken(object? value)
        {
            switch (value)
            {
                case null:
                    return null;
                case JToken token:
                    return token;
                case PSObject pso:
                    if (pso.BaseObject is PSCustomObject)
                    {
                        var obj = new JObject();
                        foreach (var property in pso.Properties)
                        {
                            if (property.MemberType == PSMemberTypes.NoteProperty || property.MemberType == PSMemberTypes.Property)
                                obj[property.Name] = ToJToken(property.Value) ?? JValue.CreateNull();
                        }
                        return obj;
                    }
                    return ToJToken(pso.BaseObject);
                case string text:
                    var trimmed = text.Trim();
                    if ((trimmed.StartsWith("{") && trimmed.EndsWith("}")) || (trimmed.StartsWith("[") && trimmed.EndsWith("]")))
                    {
                        try { return JToken.Parse(trimmed); }
                        catch (JsonReaderException) { /* plain text that happens to start with a bracket */ }
                    }
                    return new JValue(text);
                case IDictionary dictionary:
                    var jObject = new JObject();
                    foreach (DictionaryEntry entry in dictionary)
                        jObject[entry.Key.ToString()!] = ToJToken(entry.Value) ?? JValue.CreateNull();
                    return jObject;
                case IEnumerable enumerable:
                    var array = new JArray();
                    foreach (var item in enumerable)
                        array.Add(ToJToken(item) ?? JValue.CreateNull());
                    return array;
                case DateTime dateTime:
                    return new JValue(dateTime.ToString("yyyy-MM-ddTHH:mm:ss"));
                case DateTimeOffset dateTimeOffset:
                    return new JValue(dateTimeOffset.ToString("yyyy-MM-ddTHH:mm:ss"));
                case bool or int or long or double or float or decimal or short or byte:
                    return new JValue(value);
                default:
                    return JToken.FromObject(value, Serializer);
            }
        }

        /// <summary>Parses a parameter value that must be a JSON object (hashtable, PSCustomObject or JSON string).</summary>
        internal static JObject ToJObject(object? value, string parameterName)
        {
            var token = ToJToken(value);
            if (token is JObject jObject)
                return jObject;
            throw new ArgumentException($"-{parameterName} must be a JSON object, a hashtable or a PSCustomObject, e.g. {{\"fieldName\":\"value\"}}.", parameterName);
        }

        /// <summary>Converts a JToken to PowerShell-friendly objects: PSCustomObject, object[] and scalars. Drops "$type" markers.</summary>
        internal static object? ToPowerShell(JToken? token)
        {
            switch (token)
            {
                case null:
                    return null;
                case JObject jObject:
                    var pso = new PSObject();
                    foreach (var property in jObject.Properties())
                    {
                        if (property.Name == "$type" || property.Value.Type == JTokenType.Null) continue;
                        pso.Properties.Add(new PSNoteProperty(property.Name, ToPowerShell(property.Value)));
                    }
                    return pso;
                case JArray jArray:
                    var result = new object?[jArray.Count];
                    for (int i = 0; i < jArray.Count; i++)
                        result[i] = ToPowerShell(jArray[i]);
                    return result;
                case JValue jValue:
                    return jValue.Value;
                default:
                    return token.ToString();
            }
        }

        /// <summary>Serializes an API object (or field dictionary) to a JToken, using the client's $type-aware converters.</summary>
        internal static JToken? FromApiObject(object? value) => value == null ? null : JToken.FromObject(value, Serializer);

        internal static bool IsTcmUri(string? value) => value != null && TcmUriRegex.IsMatch(value.Trim());

        internal static int GetPublicationId(string? tcmUri)
        {
            if (tcmUri == null) return 0;
            var match = TcmUriRegex.Match(tcmUri.Trim());
            return match.Success ? int.Parse(match.Groups[1].Value) : 0;
        }

        /// <summary>Returns the TCM URI in the context of the given publication (BluePrint context), e.g. tcm:4-276 in 5 is tcm:5-276.</summary>
        internal static string InContextOf(string tcmUri, int publicationId)
        {
            var match = TcmUriRegex.Match(tcmUri.Trim());
            if (!match.Success || publicationId <= 0 || match.Groups[2].Value == "0" && match.Groups[1].Value == "0")
                return tcmUri.Trim();
            // publications themselves (item type 1, tcm:0-n-1) keep publication id 0
            if (match.Groups[4].Value == "1")
                return tcmUri.Trim();
            return $"tcm:{publicationId}-{match.Groups[2].Value}{match.Groups[3].Value}";
        }

        internal static string InContextOf(string tcmUri, string contextUri) => InContextOf(tcmUri, GetPublicationId(contextUri));

        /// <summary>Makes a file name from a title: lowercase, letters, digits and hyphens.</summary>
        internal static string ToFileName(string title)
        {
            var name = Regex.Replace(title.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
            return string.IsNullOrEmpty(name) ? "page" : (name.Length > 80 ? name.Substring(0, 80).TrimEnd('-') : name);
        }
    }
}
