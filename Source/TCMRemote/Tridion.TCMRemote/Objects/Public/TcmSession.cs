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
using Tridion.TCMRemote.Clients;

namespace Tridion.TCMRemote.Objects.Public
{
    /// <summary>
    /// <para type="description">Client session object to the Tridion Sites server instance required for every remote operation as it holds the rest service url and authentication.</para>
    /// <para type="description">Furthermore it tracks your security token, provides direct client access to the rest services API.</para>
    /// <para type="description">Gives access to contract parameters like separators, date formats, batch and chunk sizes.</para>
    /// </summary>
    public class TcmSession : IDisposable
    {
        private readonly TridionCoreServiceClient _client;
        private readonly string _baseUrl;
        private readonly string _authenticationType;
        private readonly string? _accessManagementUrl;
        private readonly DateTime _createdAt;
        private bool _disposed;

        /// <summary>
        /// Creates a session object holding the authenticated REST API client of one Tridion Sites Content Manager.
        /// </summary>
        /// <param name="client">Authenticated REST client.</param>
        /// <param name="baseUrl">Root URL of the Tridion Sites server.</param>
        /// <param name="authenticationType">Browser or ClientCredentials.</param>
        /// <param name="accessManagementUrl">Tridion Access Management URL that issues the tokens.</param>
        /// <exception cref="ArgumentNullException"></exception>
        public TcmSession(TridionCoreServiceClient client, string baseUrl, string authenticationType, string? accessManagementUrl = null)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _baseUrl = baseUrl ?? throw new ArgumentNullException(nameof(baseUrl));
            _authenticationType = authenticationType;
            _accessManagementUrl = accessManagementUrl;
            _createdAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Gets the Tridion Access Management URL that issues the tokens of this session
        /// </summary>
        public string? AccessManagementUrl => _accessManagementUrl;

        /// <summary>
        /// Gets the Tridion Core Service client
        /// </summary>
        public TridionCoreServiceClient Client => _client;

        /// <summary>
        /// Gets the base URL
        /// </summary>
        public string BaseUrl => _baseUrl;

        /// <summary>
        /// Gets the authentication type used
        /// </summary>
        public string AuthenticationType => _authenticationType;

        /// <summary>
        /// Gets the session creation time
        /// </summary>
        public DateTime CreatedAt => _createdAt;

        /// <summary>
        /// Gets the session name for identification
        /// </summary>
        public string Name => $"TcmSession_{_createdAt:yyyyMMddHHmmss}";

        /// <summary>
        /// Disposes the REST client and forgets the cached tokens, so a next New-TcmSession authenticates again.
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _client.AuthenticationService.ClearCachedTokens();
            _client.Dispose();
        }
    }

}
