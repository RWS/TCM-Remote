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
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Tridion.TCMRemote.Connection.Exceptions;

namespace Tridion.TCMRemote.Connection
{
    /// <summary>
    /// Lightweight embedded HTTP server bound to a random free port on 127.0.0.1, used as the
    /// OAuth2 / OIDC redirect-URI receiver during interactive browser login.
    /// </summary>
    /// <remarks>Port of <c>Tridion.AccessManagement.Client.Desktop.LocalHttpEndpoint</c>.</remarks>
    internal sealed class TcmLocalHttpEndpoint : IDisposable
    {
        private readonly HttpListener _httpListener;
        private bool _disposed;

        /// <summary>Redirect URI registered with Access Management, e.g. <c>http://127.0.0.1:52301</c> (no trailing slash).</summary>
        internal string BaseUrl { get; }

        /// <summary>Path Access Management redirects to when it reports an error.</summary>
        internal string ErrorUrlPath { get; set; } = "/error";

        internal HttpListenerContext? Context { get; private set; }

        internal TcmLocalHttpEndpoint()
        {
            BaseUrl = $"http://127.0.0.1:{GetFreePort()}";
            _httpListener = new HttpListener();
            _httpListener.Prefixes.Add($"{BaseUrl}/");
        }

        internal void StartListening() => _httpListener.Start();

        /// <summary>Blocks until the browser calls back, or <paramref name="cancellationToken"/> is cancelled.</summary>
        internal void AwaitHttpRequest(CancellationToken cancellationToken)
        {
            Task<HttpListenerContext> contextTask = _httpListener.GetContextAsync();

            while (!contextTask.IsCompleted)
            {
                cancellationToken.ThrowIfCancellationRequested();
                contextTask.Wait(100);
            }

            if (contextTask.IsCanceled)
                throw new TaskCanceledException();
            if (contextTask.IsFaulted)
                throw new TcmClientException("Failed to receive the authentication callback.", contextTask.Exception!.GetBaseException());

            Context = contextTask.Result;

            var request = Context.Request;
            if (request?.RawUrl != null && request.RawUrl.StartsWith(ErrorUrlPath, StringComparison.OrdinalIgnoreCase))
                HandleErrorNotification(request.QueryString["msg"]);
        }

        internal void HandleErrorNotification(string? errorMessage)
        {
            WriteHttpResponseAsync("text/plain", "Error received.", CancellationToken.None).GetAwaiter().GetResult();

            var exceptionMessage = "Error reported by Tridion Access Management";
            if (!string.IsNullOrEmpty(errorMessage))
                exceptionMessage += $": {errorMessage}";
            throw new TcmClientException(exceptionMessage);
        }

        /// <summary>Returns the callback parameters: the query string for GET, the body for form_post.</summary>
        internal string? GetRequestData()
        {
            var request = Context?.Request;
            if (request == null)
                return null;

            if (!request.HasEntityBody)
                return request.Url?.Query.Length > 1 ? request.Url.Query.Substring(1) : string.Empty;

            using var bodyReader = new StreamReader(request.InputStream, request.ContentEncoding);
            return bodyReader.ReadToEnd();
        }

        internal async Task WriteHttpResponseAsync(string contentType, string responseBody, CancellationToken cancellationToken)
        {
            if (Context == null) return;

            var buffer = Encoding.UTF8.GetBytes(responseBody);
            var response = Context.Response;
            response.ContentLength64 = buffer.Length;
            response.ContentType = contentType;
            using var bodyStream = response.OutputStream;
            await bodyStream.WriteAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
        }

        internal Task SendHttpRedirectAsync(string redirectUrl, CancellationToken cancellationToken)
        {
            var encodedUrl = WebUtility.HtmlEncode(redirectUrl);
            var responseBody = $"<html><head><meta http-equiv='refresh' content='0;url={encodedUrl}'></head><body>Authentication completed, you can close this window and return to PowerShell. <a href='{encodedUrl}'>Continue</a></body></html>";
            return WriteHttpResponseAsync("text/html; charset=utf-8", responseBody, cancellationToken);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _httpListener.Stop(); } catch { /* best-effort */ }
            try { _httpListener.Close(); } catch { /* best-effort */ }
        }

        private static int GetFreePort()
        {
            var tcpListener = new TcpListener(IPAddress.Loopback, 0);
            tcpListener.Start();
            try
            {
                return ((IPEndPoint)tcpListener.LocalEndpoint).Port;
            }
            finally
            {
                tcpListener.Stop();
            }
        }
    }
}
