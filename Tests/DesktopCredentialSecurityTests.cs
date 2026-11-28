using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using NSubstitute;
using UserIdentityDesktop.Core;
using UserIdentityDesktop.Data;
using UserIdentityDesktop.ViewModels;
using Xunit;

namespace UserIdentityDesktop.Tests;

public sealed class DesktopCredentialSecurityTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "FireUser-security-" + Guid.NewGuid().ToString("N"));
    private string ConfigPath => Path.Combine(directory, "config.json");
    private ConfigurationService Configuration() => new(ConfigPath);
    private static string AccessToken() => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        claims: [new Claim("nameid", "11111111-1111-1111-1111-111111111111")], expires: DateTime.UtcNow.AddHours(1)));
    private static HttpResponseMessage Tokens(string refresh = "synthetic-refresh") => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new { status = true, data = new { accessToken = AccessToken(), refreshToken = refresh } }), Encoding.UTF8, "application/json")
    };
    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => respond(request);
    }

    [Fact]
    public void Configuration_PersistsPreferencesButNeverRefreshCredentials()
    {
        var config = Configuration();
        config.SavedRefreshToken = "synthetic-secret";
        config.SavedEmail = "fixture@example.invalid";
        config.IsDarkMode = false;
        Assert.Equal("synthetic-secret", config.SavedRefreshToken);
        var json = File.ReadAllText(ConfigPath);
        Assert.DoesNotContain("synthetic-secret", json);
        Assert.DoesNotContain("SavedRefreshToken", json);
        var restored = Configuration();
        Assert.Null(restored.SavedRefreshToken);
        Assert.Equal("fixture@example.invalid", restored.SavedEmail);
        Assert.False(restored.IsDarkMode);
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(ConfigPath));
    }

    [Theory]
    [InlineData("http://legacy.invalid:5000", "https://backend.fireuser.net")]
    [InlineData("", "https://backend.fireuser.net")]
    [InlineData("https://custom.invalid/", "https://custom.invalid")]
    public void Configuration_LoadRemovesLegacyCredentialsBeforeUse(string server, string expected)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(new { ServerUrl = server, SavedRefreshToken = "legacy-synthetic-secret", SavedEmail = "fixture@example.invalid", IsDarkMode = false }));
        var config = Configuration();
        Assert.Equal(expected, config.ServerUrl);
        Assert.Null(config.SavedRefreshToken);
        Assert.Equal("fixture@example.invalid", config.SavedEmail);
        Assert.False(config.IsDarkMode);
        Assert.DoesNotContain("legacy-synthetic-secret", File.ReadAllText(ConfigPath));
        Assert.DoesNotContain("SavedRefreshToken", File.ReadAllText(ConfigPath));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://remote.invalid")]
    [InlineData("http://localhost")]
    [InlineData("ftp://remote.invalid")]
    [InlineData("https://user:password@remote.invalid")]
    [InlineData("https://remote.invalid/api")]
    [InlineData("https://remote.invalid?destination=other")]
    [InlineData("https://remote.invalid#fragment")]
    public void Configuration_InvalidOriginDoesNotMutateState(string? value)
    {
        var config = Configuration();
        config.SavedRefreshToken = "synthetic-secret";
        var disk = File.ReadAllText(ConfigPath);
        Assert.Throws<ArgumentException>(() => config.ServerUrl = value!);
        Assert.Equal("https://backend.fireuser.net", config.ServerUrl);
        Assert.Equal("synthetic-secret", config.SavedRefreshToken);
        Assert.Equal(disk, File.ReadAllText(ConfigPath));
        var login = new LoginViewModel(Substitute.For<IAuthService>(), config) { ServerUrl = value! };
        Assert.False(login.CanRecoverPassword);
        Assert.Null(login.PasswordRecoveryUri);
    }

    [Fact]
    public void PasswordRecoveryUsesTheEnteredOriginWithoutPersistingIt()
    {
        var config = Configuration();
        var saved = config.ServerUrl;
        var login = new LoginViewModel(Substitute.For<IAuthService>(), config)
        {
            ServerUrl = " https://example.invalid:8443/ "
        };
        Assert.True(login.CanRecoverPassword);
        Assert.Equal(new Uri("https://example.invalid:8443/account/forgot-password"), login.PasswordRecoveryUri);
        Assert.Equal(saved, config.ServerUrl);
    }

    [Fact]
    public void Configuration_CanonicalOriginPreservesSessionButDifferentOriginClearsIt()
    {
        var config = Configuration();
        config.ServerUrl = "https://example.invalid";
        config.SavedRefreshToken = "synthetic-secret";
        config.ServerUrl = " HTTPS://EXAMPLE.INVALID:443/ ";
        Assert.Equal("https://example.invalid", config.ServerUrl);
        Assert.Equal("synthetic-secret", config.SavedRefreshToken);
        config.ServerUrl = "https://other.invalid:8443";
        Assert.Null(config.SavedRefreshToken);
        Assert.Equal("https://other.invalid:8443", Configuration().ServerUrl);
    }

    [Fact]
    public void Configuration_MalformedFileFailsWithoutOverwritingIt()
    {
        Directory.CreateDirectory(directory);
        const string malformed = "{\"SavedRefreshToken\":\"synthetic-secret\",";
        File.WriteAllText(ConfigPath, malformed);
        Assert.Throws<JsonException>(() => Configuration());
        Assert.Equal(malformed, File.ReadAllText(ConfigPath));
    }

    [Fact]
    public async Task Auth_ServerChangeCannotReceiveExistingCredentials()
    {
        var config = Configuration();
        config.ServerUrl = "https://original.invalid";
        var requests = new List<Uri>();
        using var client = new HttpClient(new Handler(request =>
        {
            requests.Add(request.RequestUri!);
            return Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("/Login") ? Tokens() : new HttpResponseMessage(HttpStatusCode.NoContent));
        }));
        var auth = new AuthService(config, client);
        try
        {
            Assert.True((await auth.LoginAsync("fixture@example.invalid", "synthetic-password")).Success);
            config.ServerUrl = "https://different.invalid";
            Assert.False(auth.IsAuthenticated);
            Assert.Null(auth.AccessToken);
            Assert.Null(auth.RefreshToken);
            Assert.False(await auth.RefreshTokenAsync());
            Assert.Null(await auth.GetCurrentCredentialAsync());
            Assert.Single(requests);
        }
        finally { await auth.LogoutAsync(); }
        Assert.Equal(new[] { "https://original.invalid/api/User/Login", "https://original.invalid/api/ProfileSettings/LogOut" }, requests.Select(uri => uri.AbsoluteUri));
        Assert.Null(config.SavedRefreshToken);
        Assert.False(auth.IsAuthenticated);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Auth_LateLoginOrRefreshCannotRestoreLoggedOutSession(bool login)
    {
        var config = Configuration();
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var client = new HttpClient(new Handler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith(login ? "/Login" : "/RefreshToken"))
            { reached.TrySetResult(); return response.Task; }
            return Task.FromResult(request.RequestUri.AbsolutePath.EndsWith("/Login") ? Tokens() : new HttpResponseMessage(HttpStatusCode.NoContent));
        }));
        var auth = new AuthService(config, client);
        if (!login) Assert.True((await auth.LoginAsync("fixture@example.invalid", "synthetic-password")).Success);
        async Task<bool> SignIn() => (await auth.LoginAsync("fixture@example.invalid", "synthetic-password")).Success;
        var pending = login ? SignIn() : auth.RefreshTokenAsync();
        await reached.Task.WaitAsync(TestContext.Current.CancellationToken);
        await auth.LogoutAsync();
        response.SetResult(Tokens("late-successor"));
        Assert.False(await pending);
        Assert.False(auth.IsAuthenticated);
        Assert.Null(auth.AccessToken);
        Assert.Null(auth.RefreshToken);
        Assert.Null(auth.CurrentUser);
        Assert.Null(config.SavedRefreshToken);
    }

    [Fact]
    public async Task Auth_ServerChangeRejectsPendingRefreshSuccessor()
    {
        var config = Configuration();
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var client = new HttpClient(new Handler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/RefreshToken"))
            { reached.TrySetResult(); return response.Task; }
            return Task.FromResult(request.RequestUri.AbsolutePath.EndsWith("/Login") ? Tokens() : new HttpResponseMessage(HttpStatusCode.NoContent));
        }));
        var auth = new AuthService(config, client);
        try
        {
            Assert.True((await auth.LoginAsync("fixture@example.invalid", "synthetic-password")).Success);
            var pending = auth.RefreshTokenAsync();
            await reached.Task.WaitAsync(TestContext.Current.CancellationToken);
            config.ServerUrl = "https://different.invalid";
            response.SetResult(Tokens("wrong-origin-successor"));
            Assert.False(await pending);
            Assert.Null(auth.RefreshToken);
            Assert.Null(config.SavedRefreshToken);
            Assert.Null(await auth.GetCurrentCredentialAsync());
        }
        finally { await auth.LogoutAsync(); }
    }

    [Fact]
    public async Task Auth_LateLogoutResponseCannotClearNewLogin()
    {
        var config = Configuration();
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var login = 0;
        var logout = 0;
        using var client = new HttpClient(new Handler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/LogOut"))
            {
                if (++logout == 1) { reached.TrySetResult(); return response.Task; }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }
            return Task.FromResult(Tokens(++login == 1 ? "old-session" : "new-session"));
        }));
        var auth = new AuthService(config, client);
        Assert.True((await auth.LoginAsync("fixture@example.invalid", "synthetic-password")).Success);
        var pending = auth.LogoutAsync();
        await reached.Task.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(auth.IsAuthenticated);
        Assert.True((await auth.LoginAsync("fixture@example.invalid", "synthetic-password")).Success);
        response.SetResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        await pending;
        Assert.True(auth.IsAuthenticated);
        Assert.Equal("new-session", auth.RefreshToken);
        Assert.Equal("new-session", config.SavedRefreshToken);
        await auth.LogoutAsync();
    }

    [Fact]
    public async Task Auth_OldConnectionCannotObtainNewOriginsCredential()
    {
        var config = Configuration();
        config.ServerUrl = "https://original.invalid";
        using var client = new HttpClient(new Handler(request => Task.FromResult(
            request.RequestUri!.AbsolutePath.EndsWith("/Login") ? Tokens() : new HttpResponseMessage(HttpStatusCode.NoContent))));
        var auth = new AuthService(config, client);
        var original = config.ServerUrl;
        try
        {
            Assert.True((await auth.LoginAsync("fixture@example.invalid", "synthetic-password")).Success);
            Assert.Equal(auth.AccessToken, await auth.GetCurrentCredentialAsync(original));
            config.ServerUrl = "https://different.invalid";
            Assert.True((await auth.LoginAsync("fixture@example.invalid", "synthetic-password")).Success);
            Assert.Null(await auth.GetCurrentCredentialAsync(original));
            Assert.NotNull(auth.AccessToken);
            Assert.Equal(auth.AccessToken, await auth.GetCurrentCredentialAsync(config.ServerUrl));
        }
        finally { await auth.LogoutAsync(); }
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
