using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using UserIdentityDesktop.Core.Models;

using UserIdentityDesktop.Core;
namespace UserIdentityDesktop.Data;

public class AuthService : IAuthService
{
    private static readonly SocketsHttpHandler authenticatedTransport = new() { PooledConnectionLifetime = TimeSpan.FromMinutes(5), ConnectTimeout = TimeSpan.FromSeconds(10), UseCookies = false, AllowAutoRedirect = false };
    private readonly IConfigurationService _configService;
    private readonly HttpClient _httpClient;
    public IBackendActionQueue Actions { get; }
    private Timer? _refreshTimer;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly object _sessionLock = new();
    private string? _tokenOrigin;
    private string? _accessToken;
    private string? _refreshToken;
    private int _sessionVersion;

    public UserData? CurrentUser { get; private set; }
    public string? AccessToken { get => _tokenOrigin == _configService.ServerUrl ? _accessToken : null; private set => _accessToken = value; }
    public string? RefreshToken { get => _tokenOrigin == _configService.ServerUrl ? _refreshToken : null; private set => _refreshToken = value; }
    public bool IsAuthenticated => CurrentUser != null && !string.IsNullOrEmpty(AccessToken) && _tokenOrigin == _configService.ServerUrl;

    public event Action<UserData?>? CurrentUserChanged;
    public event Action<bool>? AuthenticationStateChanged;

    public AuthService(IConfigurationService configService, HttpClient? httpClient = null, IBackendActionQueue? actions=null)
    {
        Actions=actions??new BackendActionQueue();
        _configService = configService;
        _httpClient = httpClient ?? new HttpClient(authenticatedTransport, disposeHandler: false);
    }

    public async Task<(bool Success, string? ErrorMessage)> LoginAsync(string email, string password)
    {
        string server;
        int version;
        lock (_sessionLock) { server = _configService.ServerUrl; version = ++_sessionVersion; }
        try
        {
            var url = $"{server}/api/User/Login";
            var request = new LoginRequest { Email = email, Password = password };

            using var response = await _httpClient.PostAsJsonAsync(url, request);

            if (response.IsSuccessStatusCode)
            {
                var tokens = await ApiPayload.ReadAsync<TokenResponse>(response);
                if (tokens != null && !string.IsNullOrEmpty(tokens.AccessToken))
                {
                    lock (_sessionLock)
                    {
                        if (version != _sessionVersion || server != _configService.ServerUrl)
                            return (false, "The sign-in session changed. Please sign in again.");
                        _configService.SavedEmail = email;
                        _configService.SavedRefreshToken = tokens.RefreshToken;
                        SetTokens(tokens.AccessToken, tokens.RefreshToken, server);
                    }
                    return (true, null);
                }
                return (false, "Failed to parse login response.");
            }

            await ApiPayload.ReadAsync<TokenResponse>(response);
            return (false, "Sign in failed.");
        }
        catch (Exception ex)
        {
            return (false, $"Connection error: {ex.Message}");
        }
    }

    public async Task<bool> RefreshTokenAsync()
    {
        await _refreshGate.WaitAsync();
        try { return await RefreshCoreAsync(); }
        finally { _refreshGate.Release(); }
    }

    private async Task<bool> RefreshCoreAsync()
    {
        string server;
        string? refresh;
        int version;
        lock (_sessionLock)
        {
            server = _configService.ServerUrl;
            version = _sessionVersion;
            if (_tokenOrigin != null && _tokenOrigin != server) return false;
            refresh = RefreshToken ?? _configService.SavedRefreshToken;
        }
        if (string.IsNullOrEmpty(refresh))
            return false;

        try
        {
            var url = $"{server}/api/User/RefreshToken";
            using var content = new StringContent(JsonSerializer.Serialize(refresh), Encoding.UTF8, "application/json");

            using var response = await _httpClient.PostAsync(url, content);
            if (response.IsSuccessStatusCode)
            {
                var tokens = await ApiPayload.ReadAsync<TokenResponse>(response);
                if (!string.IsNullOrEmpty(tokens.AccessToken) && !string.IsNullOrEmpty(tokens.RefreshToken))
                {
                    lock (_sessionLock)
                    {
                        if (version != _sessionVersion || server != _configService.ServerUrl) return false;
                        _configService.SavedRefreshToken = tokens.RefreshToken;
                        SetTokens(tokens.AccessToken, tokens.RefreshToken, server);
                    }
                    return true;
                }
            }

            if (response.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
                await LogoutCoreAsync(version);
            return false;
        }
        catch
        {
            return false;
        }
    }

    public Task LogoutAsync() => LogoutCoreAsync();

    private async Task LogoutCoreAsync(int? expectedVersion = null)
    {
        string? refresh;
        string? access;
        string server;
        lock (_sessionLock)
        {
            if (expectedVersion.HasValue && expectedVersion.Value != _sessionVersion) return;
            ++_sessionVersion;
            refresh = _refreshToken;
            access = _accessToken;
            server = _tokenOrigin ?? _configService.ServerUrl;
            StopRefreshTimer();
            AccessToken = null;
            RefreshToken = null;
            _tokenOrigin = null;
            CurrentUser = null;
            _configService.SavedRefreshToken = null;
            Actions.SetAccount("");
            UserIdentityDesktop.Core.Locale.LocaleCatalog.Set("en");
            CurrentUserChanged?.Invoke(null);
            AuthenticationStateChanged?.Invoke(false);
        }
        if (!string.IsNullOrEmpty(refresh))
        {
            try
            {
                var url = $"{server}/api/ProfileSettings/LogOut";
                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(JsonSerializer.Serialize(refresh), Encoding.UTF8, "application/json")
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
                using var response = await _httpClient.SendAsync(request);
            }
            catch
            {
                // ignore
            }
        }

    }

    public HttpClient CreateAuthenticatedClient()
    {
        var owner=CurrentUser?.Id;var server=_configService.ServerUrl;
        var client = new HttpClient(new QueuedAuthenticatedHandler(Actions,()=>FreshCredential(server),authenticatedTransport,()=>CurrentUser?.Id==owner&&IsAuthenticated&&_configService.ServerUrl==server,timeProvider:TimeProvider.System)) { Timeout=Timeout.InfiniteTimeSpan };
        if (!string.IsNullOrEmpty(AccessToken))
        {
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", AccessToken);
        }
        return client;
    }

    public Task<string?> GetCurrentCredentialAsync()=>FreshCredential();
    public Task<string?> GetCurrentCredentialAsync(string serverOrigin) => FreshCredential(serverOrigin);
    private async Task<string?> FreshCredential(string? expectedOrigin = null)
    {
        string access;
        int version;
        lock (_sessionLock)
        {
            var current = AccessToken;
            if(string.IsNullOrEmpty(current) || _tokenOrigin != _configService.ServerUrl ||
                expectedOrigin != null && expectedOrigin != _tokenOrigin)return null;
            access = current;
            version = _sessionVersion;
        }
        var token=new JwtSecurityTokenHandler().ReadJwtToken(access);
        if(token.ValidTo<=DateTime.UtcNow.AddSeconds(30) && !await RefreshTokenAsync())return null;
        lock (_sessionLock)
            return version == _sessionVersion && _tokenOrigin == _configService.ServerUrl &&
                (expectedOrigin == null || expectedOrigin == _tokenOrigin) ? AccessToken : null;
    }
    private void SetTokens(string accessToken, string refreshToken, string server)
    {
        AccessToken = accessToken;
        RefreshToken = refreshToken;
        _tokenOrigin = server;

        CurrentUser = ParseUserDataFromToken(accessToken);
        Actions.SetAccount(CurrentUser==null?"":server+"|"+CurrentUser.Id);
        CurrentUserChanged?.Invoke(CurrentUser);
        AuthenticationStateChanged?.Invoke(IsAuthenticated);

        ScheduleTokenRefresh(accessToken);
    }

    private UserData? ParseUserDataFromToken(string token)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwt = handler.ReadJwtToken(token);

            var nameId = jwt.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier)?.Value;
            var firstName = jwt.Claims.FirstOrDefault(c => c.Type == "FirstName")?.Value ?? "";
            var lastName = jwt.Claims.FirstOrDefault(c => c.Type == "LastName")?.Value ?? "";
            var email = jwt.Claims.FirstOrDefault(c => c.Type == "Email" || c.Type == ClaimTypes.Email)?.Value ?? "";
            var role = jwt.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role)?.Value ?? "";
            var dobClaim = jwt.Claims.FirstOrDefault(c => c.Type == "DateOfBirth")?.Value;

            DateTime? dob = null;
            if (!string.IsNullOrEmpty(dobClaim) && DateTime.TryParse(dobClaim, out var parsedDob))
                dob = parsedDob;

            if (Guid.TryParse(nameId, out var userId))
            {
                return new UserData
                {
                    Id = userId,
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email,
                    Role = role,
                    DateOfBirth = dob
                };
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error decoding token: {ex.Message}");
        }

        return null;
    }

    private void ScheduleTokenRefresh(string token)
    {
        StopRefreshTimer();

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwt = handler.ReadJwtToken(token);
            var exp = jwt.ValidTo;
            var remaining = exp - DateTime.UtcNow;

            // Refresh 2 minutes before expiry or halfway if short-lived
            var refreshDelay = remaining > TimeSpan.FromMinutes(3)
                ? remaining - TimeSpan.FromMinutes(2)
                : remaining * 0.7;

            if (refreshDelay < TimeSpan.FromSeconds(10))
                refreshDelay = TimeSpan.FromSeconds(10);

            _refreshTimer = new Timer(async _ =>
            {
                await RefreshTokenAsync();
            }, null, refreshDelay, Timeout.InfiniteTimeSpan);
        }
        catch
        {
            // ignore timer schedule error
        }
    }

    private void StopRefreshTimer()
    {
        _refreshTimer?.Dispose();
        _refreshTimer = null;
    }
}
