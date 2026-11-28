using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

using UserIdentityDesktop.Core;
namespace UserIdentityDesktop.Data;

public class AppConfig
{
    public string ServerUrl { get; set; } = "https://backend.fireuser.net";
    // shortcut: credentials last only for this process; add OS credential storage before restoring automatic sign-in.
    [JsonIgnore]
    public string? SavedRefreshToken { get; set; }
    public string? SavedEmail { get; set; }
    public bool IsDarkMode { get; set; } = true;
}

public class ConfigurationService : IConfigurationService
{
    private readonly string _configFilePath;
    private AppConfig _config;

    public ConfigurationService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UserIdentityDesktop", "config.json"))
    {
    }

    internal ConfigurationService(string configFilePath)
    {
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
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(uri.Host) ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.AbsolutePath != "/")
            throw new ArgumentException("Enter an HTTPS backend origin, without credentials, a path, query or fragment.");
        return uri.GetLeftPart(UriPartial.Authority);
    }

    public string ServerUrl
    {
        get => _config.ServerUrl;
        set
        {
            var clean = NormalizeServerUrl(value);
            if (_config.ServerUrl != clean)
            {
                _config.SavedRefreshToken = null;
                _config.ServerUrl = clean;
                Save();
            }
        }
    }

    public string? SavedRefreshToken
    {
        get => _config.SavedRefreshToken;
        set
        {
            _config.SavedRefreshToken = value;
        }
    }

    public string? SavedEmail
    {
        get => _config.SavedEmail;
        set
        {
            _config.SavedEmail = value;
            Save();
        }
    }

    public bool IsDarkMode
    {
        get => _config.IsDarkMode;
        set
        {
            _config.IsDarkMode = value;
            Save();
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
            catch (ArgumentException) { loaded.ServerUrl = new AppConfig().ServerUrl; }
            return loaded;
        }
        return new AppConfig();
    }

    public void Save()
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
