using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using UserIdentityDesktop.Service;
using UserIdentityDesktop.ViewModels;

namespace UserIdentityDesktop.Views;

public partial class MainWindow : Window
{
    public bool AllowClose { get; set; }
    private int trayRequest;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
    }

    public void ShowFromTray()
    {
        trayRequest++;
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void OpenAccount_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control target && DataContext is MainViewModel { CurrentView: WorkspaceViewModel workspace })
            ChatView.OpenAccountMenu(target, workspace.Chat);
    }

    internal static bool HidesOnClose(bool allowClose, WindowCloseReason reason) => !allowClose && reason is WindowCloseReason.WindowClosing or WindowCloseReason.Undefined;

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!HidesOnClose(AllowClose, e.CloseReason)) return;

        e.Cancel = true;
        var request = ++trayRequest;
        var hasTray = !OperatingSystem.IsLinux() || await LinuxTray.HasStatusNotifierHostAsync();
        if (AllowClose || request != trayRequest) return;

        if (hasTray) Hide();
        else WindowState = WindowState.Minimized;
    }
}
