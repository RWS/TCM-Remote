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
using System.Net;
using System.Net.Http;

namespace Tridion.TCMRemote.HelperClasses
{
    /// <summary>
    /// Creates the <see cref="HttpClient"/> and <see cref="HttpMessageHandler"/> instances used for
    /// Tridion Sites REST calls, capability discovery and Access Management token requests.
    /// </summary>
    /// <remarks>
    /// Certificate validation is relaxed per handler, never process-wide. The earlier
    /// ServicePointManager based approach did not apply to HttpClient on .NET (PowerShell 7+)
    /// and leaked into every other module loaded in the same PowerShell session on .NET Framework.
    /// </remarks>
    internal static class TcmHttpClientFactory
    {
        internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

        /// <summary>Creates a new handler; caller (or the owning HttpClient) disposes it.</summary>
        internal static HttpClientHandler CreateHandler(bool ignoreSslErrors)
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            if (ignoreSslErrors)
            {
                handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
            }
            return handler;
        }

        /// <summary>Creates a new HttpClient that owns its handler.</summary>
        internal static HttpClient Create(bool ignoreSslErrors, TimeSpan? timeout = null)
        {
            return new HttpClient(CreateHandler(ignoreSslErrors), disposeHandler: true)
            {
                Timeout = timeout ?? DefaultTimeout
            };
        }
    }
}
