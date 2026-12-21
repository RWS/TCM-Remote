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
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;
using System.Threading.Tasks;
using Tridion.TCMRemote.Objects.Public;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.Cmdlets
{
    /// <summary>
    /// Base class for cmdlets that call the Tridion Sites REST API directly through the generated
    /// <see cref="OpenApiTCM30Client"/>. Takes care of the -TcmSession fallback, TCM URI escaping,
    /// unwrapping collections onto the pipeline and turning REST failures into readable ErrorRecords.
    /// </summary>
    public abstract class TcmApiCmdlet : TridionCmdlet
    {
        /// <summary>
        /// <para type="description">Session to use. When omitted, the session stored by New-TcmSession is used.</para>
        /// </summary>
        [Parameter(Mandatory = false)]
        public TcmSession? TcmSession { get; set; }

        private TcmSession? _resolvedSession;
        private OpenApiTCM30Client? _api;

        /// <summary>The resolved session, available from ProcessRecord onwards.</summary>
        protected TcmSession Session => _resolvedSession ?? throw new InvalidOperationException(TCMRemoteSessionStateTcmSessionException);

        protected override void BeginProcessing()
        {
            _resolvedSession = TcmSession
                ?? GetSessionVariable()?.Value as TcmSession;

            if (_resolvedSession == null)
                ThrowTerminatingError(new ErrorRecord(
                    new InvalidOperationException(TCMRemoteSessionStateTcmSessionException),
                    "NoTcmSession", ErrorCategory.InvalidOperation, null));

            base.BeginProcessing();
        }

        /// <summary>Authenticated REST client; the bearer token is refreshed on every call.</summary>
        protected OpenApiTCM30Client Api()
        {
            // GetApiClientAsync refreshes the bearer token on the shared HttpClient, the client object itself can be reused
            var api = Session.Client.GetApiClientAsync().GetAwaiter().GetResult();
            _api = api;
            return _api;
        }

        /// <summary>Escapes a TCM URI for use in a REST path, tcm:1-2-16 becomes tcm_1-2-16.</summary>
        protected static string Escape(string tcmUri) => tcmUri.Trim().Replace(":", "_");

        /// <summary>Builds a <see cref="Link"/> to a TCM URI, or null when the URI is empty.</summary>
        protected static Link? ToLink(string? tcmUri) => string.IsNullOrWhiteSpace(tcmUri) ? null : new Link { IdRef = tcmUri!.Trim() };

        /// <summary>Calls the API and writes the result; collections are enumerated onto the pipeline.</summary>
        protected void InvokeApi<T>(Func<OpenApiTCM30Client, Task<T>> call, string errorId, object? target, bool enumerateCollection = true)
        {
            try
            {
                var result = call(Api()).GetAwaiter().GetResult();
                WriteResult(result, enumerateCollection);
            }
            catch (Exception ex)
            {
                WriteApiError(ex, errorId, target);
            }
        }

        /// <summary>Calls an API operation without a response body.</summary>
        protected bool InvokeApi(Func<OpenApiTCM30Client, Task> call, string errorId, object? target)
        {
            try
            {
                call(Api()).GetAwaiter().GetResult();
                return true;
            }
            catch (Exception ex)
            {
                WriteApiError(ex, errorId, target);
                return false;
            }
        }

        /// <summary>Writes a result to the pipeline, unwrapping collections and paged results.</summary>
        protected void WriteResult(object? result, bool enumerateCollection = true)
        {
            switch (result)
            {
                case null:
                    return;
                case string s:
                    WriteObject(s);
                    return;
                case PageOfItems page:
                    if (page.Items != null)
                        foreach (var item in page.Items) WriteObject(item);
                    if (page.HasMore == true)
                        WriteVerbose($"More results are available beyond this page (PageSize[{page.PageSize}] TotalPages[{page.TotalPages}]), request the next -PageIndex.");
                    return;
                case IDictionary dictionary when enumerateCollection:
                    foreach (var value in dictionary.Values) WriteObject(value);
                    return;
                case IEnumerable enumerable when enumerateCollection:
                    foreach (var item in enumerable) WriteObject(item);
                    return;
                default:
                    WriteObject(result);
                    return;
            }
        }

        /// <summary>Turns REST and authentication failures into a non-terminating ErrorRecord with the server message.</summary>
        protected void WriteApiError(Exception ex, string errorId, object? target)
        {
            var root = ex is AggregateException agg && agg.InnerExceptions.Count == 1 ? agg.InnerExceptions[0] : ex;
            string message;
            ErrorCategory category;
            if (root is OpenApiTCM30Exception apiException)
            {
                var serverMessage = ExtractServerMessage(apiException.Response);
                message = $"Tridion Sites REST API returned HTTP {apiException.StatusCode}" + (string.IsNullOrEmpty(serverMessage) ? "" : $": {serverMessage}");
                category = apiException.StatusCode switch
                {
                    400 => ErrorCategory.InvalidArgument,
                    401 => ErrorCategory.AuthenticationError,
                    403 => ErrorCategory.PermissionDenied,
                    404 => ErrorCategory.ObjectNotFound,
                    409 => ErrorCategory.ResourceExists,
                    _ => ErrorCategory.InvalidResult
                };
            }
            else
            {
                message = root.Message;
                category = root is Connection.Exceptions.TcmClientException ? ErrorCategory.AuthenticationError : ErrorCategory.NotSpecified;
            }
            WriteError(new ErrorRecord(new InvalidOperationException($"{GetType().Name}: {message}", root), errorId, category, target));
        }

        private static string ExtractServerMessage(string? response)
        {
            if (string.IsNullOrWhiteSpace(response)) return string.Empty;
            try
            {
                var token = Newtonsoft.Json.Linq.JToken.Parse(response!);
                var text = token.SelectToken("Message")?.ToString()
                           ?? token.SelectToken("message")?.ToString()
                           ?? token.SelectToken("ErrorMessage")?.ToString();
                if (!string.IsNullOrEmpty(text)) return text!;
            }
            catch
            {
                // not JSON, fall through to the raw text
            }
            var raw = response!.Trim();
            return raw.Length > 1000 ? raw.Substring(0, 1000) + "..." : raw;
        }

        /// <summary>Returns null for an empty array, so optional array parameters stay optional on the wire.</summary>
        protected static IEnumerable<T>? NullIfEmpty<T>(T[]? values) => values == null || values.Length == 0 ? null : values.ToList();
    }
}
