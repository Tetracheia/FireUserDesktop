using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
    private static readonly DataFormat<byte[]> GnomeFiles = DataFormat.CreateBytesPlatformFormat("x-special/gnome-copied-files");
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
        public IReadOnlyList<DataFormat> Formats => OperatingSystem.IsLinux() ? [DataFormat.File, GnomeFiles] : [DataFormat.File];
        public IReadOnlyList<IAsyncDataTransferItem> Items { get; } =
            Enumerable.Range(0, count).Select(index => (IAsyncDataTransferItem)new DeferredItem(index, pending)).ToArray();
        public void Dispose() { }
    }

    private sealed class DeferredItem(int index, Lazy<Task<IStorageItem?[]>> pending) : IAsyncDataTransferItem
    {
        public IReadOnlyList<DataFormat> Formats => index == 0 && OperatingSystem.IsLinux() ? [DataFormat.File, GnomeFiles] : [DataFormat.File];
        public async Task<object?> TryGetRawAsync(DataFormat format)
        {
            if (!Formats.Contains(format)) return null;
            try
            {
                var files = await pending.Value.ConfigureAwait(false);
                return format == DataFormat.File ? files[index] : EncodeGnomeFiles(files.OfType<IStorageItem>().Select(item => item.Path));
            }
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
        if (paths.Length == 0 && OperatingSystem.IsLinux() && await clipboard.TryGetValueAsync(GnomeFiles) is { } gnomeFiles)
            paths = DecodeGnomeFiles(gnomeFiles);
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
        ct.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsLinux()) { await clipboard.SetFilesAsync(files); return; }

        var data = new DataTransfer();
        for (var i = 0; i < files.Count; i++)
        {
            var item = DataTransferItem.Create(DataFormat.File, files[i]);
            if (i == 0) item.Set(GnomeFiles, EncodeGnomeFiles(files.Select(file => file.Path)));
            data.Add(item);
        }
        await clipboard.SetDataAsync(data);
    });

    internal static byte[] EncodeGnomeFiles(IEnumerable<Uri> files) =>
        Encoding.UTF8.GetBytes("copy\n" + string.Join('\n', files.Select(uri => uri.AbsoluteUri)));

    internal static string[] DecodeGnomeFiles(byte[] data)
    {
        var lines = Encoding.UTF8.GetString(data).TrimEnd('\0').Split('\n', StringSplitOptions.TrimEntries);
        if (lines[0] is not ("copy" or "cut")) return [];
        return lines.Skip(1).Select(line => Uri.TryCreate(line, UriKind.Absolute, out var uri) && uri.IsFile && uri.IsLoopback ? uri.LocalPath : null)
            .OfType<string>().ToArray();
    }
}
