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
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Duende.IdentityModel.Client;
using Duende.IdentityModel.OidcClient;
using Tridion.TCMRemote.Connection.Exceptions;
using Tridion.TCMRemote.HelperClasses;

namespace Tridion.TCMRemote.Connection
{
    /// <summary>
    /// Provides OAuth2 / OpenID Connect token acquisition for Tridion Sites Content Manager.
    /// Supports two flows:
    /// <list type="bullet">
    ///   <item>Client Credentials — for server-to-server automation (ClientId + ClientSecret).</item>
    ///   <item>Authorization Code with PKCE — for interactive user login via the system browser.</item>
    /// </list>
    /// Tokens are cached per client identifier and Access Management URL, and refreshed using the
    /// stored refresh token before they expire.
    /// </summary>
    /// <remarks>
    /// This is a port of <c>Tridion.AccessManagement.Client.Desktop.AccessManagementDesktopClient</c>
    /// (Tridion Access Management R&amp;D standard client) without its WinForms dependency, so it runs on
    /// Windows PowerShell 5.1 as well as PowerShell 7+ on Windows, Linux and macOS. Keep the two in sync:
    /// same scopes, same token endpoint, same cache key, same LoggedIn landing page.
    /// </remarks>
    public sealed class TcmAccessManagementClient
    {
        // ------------------------------------------------------------------ inner types

        private sealed class Tokens
        {
            internal string AccessToken { get; set; } = string.Empty;
            internal string? IdentityToken { get; set; }
            internal string? RefreshToken { get; set; }
            internal DateTimeOffset AccessTokenExpiration { get; set; }
        }

        // ------------------------------------------------------------------ fields

        /// <summary>Scopes requested for interactive users, identical to the Access Management Desktop client.</summary>
        internal const string OidcScope = "openid profile email role forwarded offline_access";

        /// <summary>How long the browser login may take, generous enough for multi-factor authentication.</summary>
        internal static readonly TimeSpan InteractiveLoginTimeout = TimeSpan.FromMinutes(5);

        private static readonly Dictionary<string, Tokens> _tokensCache = new Dictionary<string, Tokens>(StringComparer.OrdinalIgnoreCase);
        private static readonly SemaphoreSlim _tokensCacheSemaphore = new SemaphoreSlim(1, 1);

        private readonly string _accessManagementBaseUrl;
        private readonly bool _ignoreSslErrors;
        private readonly Policy _oidcPolicy = new Policy
        {
            Discovery = new DiscoveryPolicy
            {
                ValidateIssuerName = false,
                RequireHttps = false,
                AuthorityValidationStrategy = new StringComparisonAuthorityValidationStrategy(StringComparison.OrdinalIgnoreCase)
            }
        };

        private string TokenEndpointUrl => $"{_accessManagementBaseUrl}/connect/token";

        // ------------------------------------------------------------------ public surface

        /// <summary>How long before the token expires the client proactively refreshes it. Default is 1 minute.</summary>
        public TimeSpan RefreshBeforeExpiration { get; set; } = TimeSpan.FromMinutes(1);

        /// <summary>Optional listener notified when interactive browser authentication starts and finishes.</summary>
        public ITcmUserAuthListener? UserAuthListener { get; set; }

        /// <summary>Access Management base URL this client authenticates against.</summary>
        public string AccessManagementBaseUrl => _accessManagementBaseUrl;

        // ------------------------------------------------------------------ constructor

        /// <summary>Initialises a new <see cref="TcmAccessManagementClient"/>.</summary>
        /// <param name="accessManagementBaseUrl">Base URL of Tridion Access Management, e.g. <c>https://tridion.example.com/access-management</c>.</param>
        /// <param name="ignoreSslErrors">Skip TLS certificate validation, for development and test environments only.</param>
        public TcmAccessManagementClient(string accessManagementBaseUrl, bool ignoreSslErrors = false)
        {
            if (string.IsNullOrWhiteSpace(accessManagementBaseUrl))
                throw new ArgumentNullException(nameof(accessManagementBaseUrl));

            _accessManagementBaseUrl = accessManagementBaseUrl.TrimEnd('/');
            _ignoreSslErrors = ignoreSslErrors;
        }

        // ------------------------------------------------------------------ public methods

        /// <summary>
        /// Acquires an access token using the OAuth2 Client Credentials flow.
        /// The token is cached and re-requested when it is about to expire.
        /// </summary>
        public async Task<string> GetAccessTokenForClientCredentialsAsync(
            string clientId,
            string clientSecret,
            CancellationToken cancellationToken = default)
        {
            await _tokensCacheSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var tokens = await GetCachedTokensAsync(clientId, cancellationToken).ConfigureAwait(false);
                if (tokens == null)
                {
                    using var httpClient = TcmHttpClientFactory.Create(_ignoreSslErrors, TimeSpan.FromSeconds(100));
                    // Same as the Access Management Desktop client: no scope, Access Management grants the client's configured scopes
                    var response = await httpClient.RequestClientCredentialsTokenAsync(
                        new ClientCredentialsTokenRequest
                        {
                            Address = TokenEndpointUrl,
                            ClientId = clientId,
                            ClientSecret = clientSecret
                        }, cancellationToken).ConfigureAwait(false);

                    ThrowOnError(response, "Error requesting Access Token");

                    tokens = new Tokens
                    {
                        AccessToken = response.AccessToken!,
                        RefreshToken = response.RefreshToken,
                        AccessTokenExpiration = DateTimeOffset.UtcNow.AddSeconds(response.ExpiresIn)
                    };
                }
                _tokensCache[GetTokensCacheKey(clientId)] = tokens;
                return tokens.AccessToken;
            }
            finally
            {
                _tokensCacheSemaphore.Release();
            }
        }

        /// <summary>
        /// Acquires an access token for a human user via an interactive browser login
        /// (Authorization Code flow with PKCE). The token is cached and refreshed using the refresh token.
        /// </summary>
        /// <param name="applicationClientId">Public client identifier configured in Access Management, e.g. <c>Tridion_Sites_Desktop_Client</c>.</param>
        /// <param name="cancellationToken">Optional cancellation token.</param>
        public async Task<string> GetAccessTokenForUserAsync(
            string applicationClientId,
            CancellationToken cancellationToken = default)
        {
            await _tokensCacheSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var tokens = await GetCachedTokensAsync(applicationClientId, cancellationToken).ConfigureAwait(false)
                             ?? await AuthenticateUserAsync(applicationClientId, cancellationToken).ConfigureAwait(false);

                _tokensCache[GetTokensCacheKey(applicationClientId)] = tokens;
                return tokens.AccessToken;
            }
            finally
            {
                _tokensCacheSemaphore.Release();
            }
        }

        /// <summary>
        /// Forgets the cached tokens of <paramref name="clientId"/> for this Access Management instance,
        /// so the next call authenticates again (for example as another user).
        /// </summary>
        public void ClearCachedTokens(string clientId)
        {
            _tokensCacheSemaphore.Wait();
            try
            {
                _tokensCache.Remove(GetTokensCacheKey(clientId));
            }
            finally
            {
                _tokensCacheSemaphore.Release();
            }
        }

        // ------------------------------------------------------------------ private methods

        private string GetTokensCacheKey(string clientId) => $"{clientId}@{_accessManagementBaseUrl}";

        private async Task<Tokens?> GetCachedTokensAsync(string clientId, CancellationToken cancellationToken)
        {
            if (!_tokensCache.TryGetValue(GetTokensCacheKey(clientId), out var tokens))
                return null;

            if (tokens.AccessTokenExpiration > DateTimeOffset.UtcNow + RefreshBeforeExpiration)
                return tokens;

            if (string.IsNullOrWhiteSpace(tokens.RefreshToken))
                return null;

            try
            {
                await RefreshTokensAsync(clientId, tokens, cancellationToken).ConfigureAwait(false);
                return tokens;
            }
            catch (TcmTokenException)
            {
                // Refresh token expired or revoked: forget it and let the caller authenticate again
                _tokensCache.Remove(GetTokensCacheKey(clientId));
                return null;
            }
        }

        private async Task RefreshTokensAsync(string clientId, Tokens tokens, CancellationToken cancellationToken)
        {
            using var httpClient = TcmHttpClientFactory.Create(_ignoreSslErrors, TimeSpan.FromSeconds(100));
            var response = await httpClient.RequestRefreshTokenAsync(
                new RefreshTokenRequest
                {
                    Address = TokenEndpointUrl,
                    ClientId = clientId, // required by Access Management for public clients
                    RefreshToken = tokens.RefreshToken!
                }, cancellationToken).ConfigureAwait(false);

            ThrowOnError(response, "Error requesting Refresh Token");

            tokens.AccessToken = response.AccessToken!;
            tokens.IdentityToken = response.IdentityToken ?? tokens.IdentityToken;
            tokens.RefreshToken = response.RefreshToken ?? tokens.RefreshToken;
            tokens.AccessTokenExpiration = DateTimeOffset.UtcNow.AddSeconds(response.ExpiresIn);
        }

        private async Task<Tokens> AuthenticateUserAsync(string clientId, CancellationToken cancellationToken)
        {
            using var timeoutCts = new CancellationTokenSource(InteractiveLoginTimeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
            var token = linkedCts.Token;
            UserAuthListener?.OnAuthStarting(linkedCts);
            try
            {
                using var localHttpEndpoint = new TcmLocalHttpEndpoint();
                var oidcClient = new OidcClient(new OidcClientOptions
                {
                    Authority = _accessManagementBaseUrl,
                    ClientId = clientId,
                    Scope = OidcScope,
                    RedirectUri = localHttpEndpoint.BaseUrl,
                    Policy = _oidcPolicy,
                    BackchannelHandler = TcmHttpClientFactory.CreateHandler(_ignoreSslErrors)
                });

                AuthorizeState state = await oidcClient.PrepareLoginAsync(cancellationToken: token).ConfigureAwait(false);

                localHttpEndpoint.StartListening();
                OpenBrowser(state.StartUrl);

                try
                {
                    localHttpEndpoint.AwaitHttpRequest(token);
                }
                catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                {
                    throw new TcmClientException($"Interactive authentication timed out after {InteractiveLoginTimeout.TotalMinutes} minutes. Complete the login in the browser window that opened, or use -ClientId/-ClientSecret for unattended scenarios.");
                }

                var data = localHttpEndpoint.GetRequestData();
                if (string.IsNullOrEmpty(data))
                    throw new TcmClientException("No data received from Access Management.");

                // Land the browser on the standard Access Management page, like every other Tridion desktop client
                await localHttpEndpoint.SendHttpRedirectAsync(
                    $"{_accessManagementBaseUrl}/Account/LoggedIn?clientId={Uri.EscapeDataString(clientId)}", token).ConfigureAwait(false);

                LoginResult loginResult = await oidcClient.ProcessResponseAsync(data, state, cancellationToken: token).ConfigureAwait(false);
                if (loginResult.IsError)
                    throw new TcmClientException("Error processing authentication response: " + loginResult.Error, loginResult.TokenResponse?.Exception!);
                if (string.IsNullOrEmpty(loginResult.AccessToken))
                    throw new TcmClientException("No Access Token received.");

                return new Tokens
                {
                    AccessToken = loginResult.AccessToken,
                    IdentityToken = loginResult.IdentityToken,
                    RefreshToken = loginResult.RefreshToken,
                    AccessTokenExpiration = loginResult.AccessTokenExpiration
                };
            }
            finally
            {
                UserAuthListener?.OnAuthFinished();
            }
        }

        private static void OpenBrowser(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            catch
            {
                try
                {
                    if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                        Process.Start("xdg-open", url);
                    else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                        Process.Start("open", url);
                    else
                        throw;
                }
                catch (Exception ex)
                {
                    throw new TcmClientException($"Failed to open a browser for authentication, open this url manually: {url}", ex);
                }
            }
        }

        private static void ThrowOnError(TokenResponse response, string messagePrefix)
        {
            if (!response.IsError) return;

            var message = $"{messagePrefix}: {response.Error}";
            if (!string.IsNullOrEmpty(response.ErrorDescription))
                message += $" — {response.ErrorDescription}";

            if (response.ErrorType == ResponseErrorType.Protocol)
                throw new TcmTokenException(message, GetTokenErrorCode(response.Error));

            throw new TcmClientException(message, response.Exception!);
        }

        private static TcmTokenErrorCode GetTokenErrorCode(string? error) =>
            (error ?? string.Empty).ToLowerInvariant() switch
            {
                "invalid_request"        => TcmTokenErrorCode.InvalidRequest,
                "invalid_client"         => TcmTokenErrorCode.InvalidClient,
                "invalid_grant"          => TcmTokenErrorCode.InvalidGrant,
                "unauthorized_client"    => TcmTokenErrorCode.UnauthorizedClient,
                "unsupported_grant_type" => TcmTokenErrorCode.UnsupportedGrantType,
                "invalid_scope"          => TcmTokenErrorCode.InvalidScope,
                _                        => TcmTokenErrorCode.Unknown
            };
    }
}
