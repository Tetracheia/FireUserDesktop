using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

using UserIdentityDesktop.Core;
namespace UserIdentityDesktop.Data;

public class AppConfig
{
    public string ServerUrl { get; set; } = "https://backend.fireuser.net";
    [JsonIgnore]
    public string? SavedRefreshToken { get; set; }
    public Guid? RefreshCredentialId { get; set; }
    public string? SavedEmail { get; set; }
    public bool IsDarkMode { get; set; } = true;
}

public class ConfigurationService : IConfigurationService
{
    private readonly string _configFilePath;
    private readonly AppConfig _config;
    private readonly IRefreshCredentialStore? _credentials;
    private readonly object _gate = new();

    public ConfigurationService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UserIdentityDesktop", "config.json"), new RefreshCredentialStore())
    {
    }

    internal ConfigurationService(string configFilePath, IRefreshCredentialStore? credentials = null)
    {
        _credentials = credentials;
        _configFilePath = Path.GetFullPath(configFilePath);
        var dir = Path.GetDirectoryName(_configFilePath)!;
        Directory.CreateDirectory(dir);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        _config = Load();
        // Remove legacy plaintext credentials before exposing a usable configuration.
        Save();
    }

    private static string NormalizeServerUrl(string? value)
    {
        if (!ServerOrigin.TryParse(value, out var uri))
            throw new ArgumentException("Enter an HTTPS backend origin, without credentials, a path, query or fragment.");
        return uri.GetLeftPart(UriPartial.Authority);
    }

    public string ServerUrl
    {
        get => _config.ServerUrl;
        set
        {
            var clean = NormalizeServerUrl(value);
            lock (_gate)
            {
                if (_config.ServerUrl == clean) return;
                ForgetRefreshToken();
                _config.ServerUrl = clean;
                Save();
            }
        }
    }

    public string? SavedRefreshToken
    {
        get => ReadRefreshToken(ServerUrl);
        set => SetRefreshToken(ServerUrl, value);
    }

    public string? ReadRefreshToken(string origin)
    {
        lock (_gate)
        {
            if (_config.ServerUrl != origin) return null;
            if (_config.SavedRefreshToken == null && _config.RefreshCredentialId is { } id && _credentials != null)
            {
                try { _config.SavedRefreshToken = _credentials.Read(CredentialKey(origin, id)); }
                catch (Exception ex) when (VaultUnavailable(ex)) { }
            }
            return _config.SavedRefreshToken;
        }
    }

    public bool SetRefreshToken(string origin, string? token)
    {
        lock (_gate)
        {
            if (_config.ServerUrl != origin) return false;
            if (string.IsNullOrEmpty(token))
            {
                ForgetRefreshToken();
                return true;
            }

            _config.SavedRefreshToken = token;
            if (_credentials == null) return true;

            var id = _config.RefreshCredentialId ?? Guid.NewGuid();
            var key = CredentialKey(origin, id);
            bool saved;
            try { saved = _credentials.Write(key, token); }
            catch (Exception ex) when (VaultUnavailable(ex)) { saved = false; }

            if (!saved)
            {
                ForgetRefreshToken();
                _config.SavedRefreshToken = token;
                return true;
            }

            if (_config.RefreshCredentialId == id) return true;
            _config.RefreshCredentialId = id;
            try { Save(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _config.RefreshCredentialId = null;
                DeleteCredential(key);
            }
            return true;
        }
    }

    private void ForgetRefreshToken()
    {
        _config.SavedRefreshToken = null;
        if (_config.RefreshCredentialId is not { } id) return;
        _config.RefreshCredentialId = null;
        try { Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        finally { DeleteCredential(CredentialKey(_config.ServerUrl, id)); }
    }

    private void DeleteCredential(string key)
    {
        try { _credentials?.Delete(key); }
        catch (Exception ex) when (VaultUnavailable(ex)) { }
    }

    private static string CredentialKey(string origin, Guid id) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{origin}|{id:N}")));

    private static bool VaultUnavailable(Exception ex) =>
        ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException;

    public string? SavedEmail
    {
        get => _config.SavedEmail;
        set
        {
            lock (_gate)
            {
                if (_config.SavedEmail == value) return;
                _config.SavedEmail = value;
                Save();
            }
        }
    }

    public bool IsDarkMode
    {
        get => _config.IsDarkMode;
        set
        {
            lock (_gate)
            {
                if (_config.IsDarkMode == value) return;
                _config.IsDarkMode = value;
                Save();
            }
        }
    }

    private AppConfig Load()
    {
        if (File.Exists(_configFilePath))
        {
            var loaded = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(_configFilePath))
                ?? throw new InvalidDataException("The desktop configuration is invalid.");
            try
            {
                loaded.ServerUrl = NormalizeServerUrl(loaded.ServerUrl);
            }
            catch (ArgumentException)
            {
                loaded.ServerUrl = new AppConfig().ServerUrl;
                loaded.RefreshCredentialId = null;
            }
            return loaded;
        }
        return new AppConfig();
    }

    public void Save()
    {
        lock (_gate) SaveCore();
    }

    private void SaveCore()
    {
        var temporary = _configFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temporary, options))
                JsonSerializer.Serialize(stream, _config, new JsonSerializerOptions { WriteIndented = true });
            File.Move(temporary, _configFilePath, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
