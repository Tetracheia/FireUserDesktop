using System;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace UserIdentityDesktop.Service;

public static class LinuxTray
{
    public static async Task<bool> HasStatusNotifierHostAsync()
    {
        if (DBusAddress.Session is not { } address) return false;

        try
        {
            using var connection = new DBusConnection(address);
            await connection.ConnectAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(1));
            MessageBuffer request;
            using (var writer = connection.GetMessageWriter())
            {
                const string watcher = "org.kde.StatusNotifierWatcher";
                writer.WriteMethodCallHeader(destination: watcher, path: "/StatusNotifierWatcher",
                    @interface: "org.freedesktop.DBus.Properties", member: "Get", signature: "ss");
                writer.WriteString(watcher);
                writer.WriteString("IsStatusNotifierHostRegistered");
                request = writer.CreateMessage();
            }
            return await connection.CallMethodAsync(request,
                (message, _) => message.GetBodyReader().ReadVariantValue().GetBool()).WaitAsync(TimeSpan.FromSeconds(1));
        }
        catch (Exception error) when (error is DBusExceptionBase or TimeoutException or System.IO.IOException or System.Net.Sockets.SocketException)
        {
            return false;
        }
    }
}
