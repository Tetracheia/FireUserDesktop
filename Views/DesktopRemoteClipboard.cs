using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using UserIdentityDesktop.Core;

namespace UserIdentityDesktop.Views;

internal sealed class DesktopRemoteClipboard : IRemoteClipboard
{
    public bool SupportsDeferredFiles => true;

    public async Task WriteDeferredFilesAsync(int count, Func<Task<RemoteClipboardContent>> fetch, CancellationToken ct) =>
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            ct.ThrowIfCancellationRequested();
            var window = MainWindow;
            var clipboard = window.Clipboard ?? throw new InvalidOperationException("The operating system clipboard is unavailable.");
            var provider = window.StorageProvider;
            var pending = new Lazy<Task<IStorageItem?[]>>(() => Task.Run(async () =>
            {
                var content = await fetch().ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                return await Task.WhenAll(content.Paths.Select(path => OpenItem(provider, path))).ConfigureAwait(false);
            }));
            await clipboard.SetDataAsync(new DeferredTransfer(count, pending));
        });

    private static async Task<IStorageItem?> OpenItem(IStorageProvider provider, string path) =>
        System.IO.Directory.Exists(path)
            ? await provider.TryGetFolderFromPathAsync(new Uri(path)).ConfigureAwait(false)
            : await provider.TryGetFileFromPathAsync(new Uri(path)).ConfigureAwait(false);

    private sealed class DeferredTransfer(int count, Lazy<Task<IStorageItem?[]>> pending) : IAsyncDataTransfer
    {
        public IReadOnlyList<DataFormat> Formats => [DataFormat.File];
        public IReadOnlyList<IAsyncDataTransferItem> Items { get; } =
            Enumerable.Range(0, count).Select(index => (IAsyncDataTransferItem)new DeferredItem(index, pending)).ToArray();
        public void Dispose() { }
    }

    private sealed class DeferredItem(int index, Lazy<Task<IStorageItem?[]>> pending) : IAsyncDataTransferItem
    {
        public IReadOnlyList<DataFormat> Formats => [DataFormat.File];
        public async Task<object?> TryGetRawAsync(DataFormat format)
        {
            if (format != DataFormat.File) return null;
            try { return (await pending.Value.ConfigureAwait(false))[index]; }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException or System.IO.IOException
                or InvalidOperationException)
            { return null; }
        }
    }

    public async Task<RemoteClipboardContent> ReadAfterCopyAsync(Func<Task> copy,CancellationToken ct)
    {
        if(!OperatingSystem.IsWindows()){await copy();await Task.Delay(100,ct);return await ReadAsync(ct);}
        await Dispatcher.UIThread.InvokeAsync(async()=>
        {
            ct.ThrowIfCancellationRequested();
            using var change=new WindowsClipboardChange();
            await copy();await change.Changed.Task.WaitAsync(TimeSpan.FromSeconds(2),ct);
        });
        return await ReadAsync(ct);
    }
    private static Window MainWindow => (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow
        ?? throw new InvalidOperationException("Clipboard is unavailable in this desktop session.");
    public async Task<RemoteClipboardContent> ReadAsync(CancellationToken ct) => await Dispatcher.UIThread.InvokeAsync(async () =>
    {
        ct.ThrowIfCancellationRequested();
        var clipboard = MainWindow.Clipboard ?? throw new InvalidOperationException("The operating system clipboard is unavailable.");
        if (await clipboard.TryGetInProcessDataAsync() is DeferredTransfer)
            return new RemoteClipboardContent(null, Array.Empty<string>(), IsDeferredRemoteFiles: true);
        var files = await clipboard.TryGetFilesAsync();
        var paths = files?.Select(x => x.TryGetLocalPath()).Where(x => x != null).Cast<string>().ToArray() ?? Array.Empty<string>();
        return new RemoteClipboardContent(paths.Length == 0 ? await clipboard.TryGetTextAsync() : null, paths);
    });
    public async Task WriteAsync(RemoteClipboardContent content, CancellationToken ct) => await Dispatcher.UIThread.InvokeAsync(async () =>
    {
        ct.ThrowIfCancellationRequested();
        var window = MainWindow;
        var clipboard = window.Clipboard ?? throw new InvalidOperationException("The operating system clipboard is unavailable.");
        if (content.Paths.Count == 0) { await clipboard.SetTextAsync(content.Text ?? ""); return; }
        var files = new List<IStorageItem>();
        foreach (var path in content.Paths)
        {
            ct.ThrowIfCancellationRequested();
            IStorageItem? item = System.IO.Directory.Exists(path) ? await window.StorageProvider.TryGetFolderFromPathAsync(new Uri(path)) : await window.StorageProvider.TryGetFileFromPathAsync(new Uri(path));
            if (item == null) throw new InvalidOperationException("A received clipboard item is no longer available.");
            files.Add(item);
        }
        ct.ThrowIfCancellationRequested(); await clipboard.SetFilesAsync(files);
    });
}
