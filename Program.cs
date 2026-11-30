using Avalonia;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using UserIdentityDesktop.Core;
using UserIdentityDesktop.Service;

namespace UserIdentityDesktop;

sealed class Program
{
    public static IAppInstanceService? AppInstanceService { get; private set; }
    public static bool StartupSmokeTest { get; private set; }

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static int Main(string[] args)
    {
        StartupSmokeTest = args.Contains("--startup-smoke-test", StringComparer.Ordinal);
        if(OperatingSystem.IsWindows()&&!StartupSmokeTest)
            SystemNotificationService.InitializeWindowsProcessIdentity();
        var deepLink = ParseDeepLinkArgument(args);
        App.PendingDeepLink = deepLink;

        AppInstanceService = CreateInstanceService();
        if (AppInstanceService != null && !AppInstanceService.TryAcquire())
        {
            if (!string.IsNullOrWhiteSpace(deepLink))
                AppInstanceService.SendToExistingInstanceAsync(deepLink).GetAwaiter().GetResult();
            else
                AppInstanceService.SendToExistingInstanceAsync("fireuserconnect://activate").GetAwaiter().GetResult();

            AppInstanceService.Dispose();
            return 0;
        }

        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        finally { AppInstanceService?.Dispose(); }
    }

    private static IAppInstanceService? CreateInstanceService()
    {
        if (OperatingSystem.IsWindows())
            return new WindowsAppInstanceService();

        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            return new UnixAppInstanceService();

        return null;
    }

    private static string? ParseDeepLinkArgument(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--open-chat", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length)
                    return args[i + 1];

                return null;
            }

            if (arg.StartsWith("fireuserconnect://", StringComparison.OrdinalIgnoreCase))
                return arg;
        }

        return null;
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new X11PlatformOptions { WmClass = ApplicationIdentity.LinuxDesktopId });

        if (Environment.GetEnvironmentVariable("FIREUSER_FORCE_X11") != "1" && !UsePlasmaXWayland())
            builder.UseWaylandWithFallback();

        return builder
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont().With(DesktopFonts.Defaults).ConfigureFonts(DesktopFonts.Configure)
            .LogToTrace();
    }

    private static bool UsePlasmaXWayland()
    {
        // shortcut: native Wayland on Plasma needs position and taskbar support before using it for floating alerts.
        if (!OperatingSystem.IsLinux() ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY")) ||
            Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")?.Split(':').Contains("KDE", StringComparer.OrdinalIgnoreCase) != true)
            return false;

        try
        {
            XInitThreads();
            var display = XOpenDisplay(IntPtr.Zero);
            if (display == IntPtr.Zero) return false;
            XCloseDisplay(display);
            return true;
        }
        catch (DllNotFoundException) { return false; }
    }

    [DllImport("libX11.so.6")]
    private static extern int XInitThreads();

    [DllImport("libX11.so.6")]
    private static extern IntPtr XOpenDisplay(IntPtr name);

    [DllImport("libX11.so.6")]
    private static extern int XCloseDisplay(IntPtr display);
}
