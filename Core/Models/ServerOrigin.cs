using System;
using System.Diagnostics.CodeAnalysis;

namespace UserIdentityDesktop.Core;

public static class ServerOrigin
{
    public static bool TryParse(string? value, [NotNullWhen(true)] out Uri? origin)
    {
        origin = null;
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(uri.Host) ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 ||
            uri.Fragment.Length != 0 || uri.AbsolutePath != "/")
        {
            return false;
        }

        origin = uri;
        return true;
    }
}
