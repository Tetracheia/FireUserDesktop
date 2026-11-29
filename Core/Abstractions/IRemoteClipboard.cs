using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UserIdentityDesktop.Core;

public sealed record RemoteClipboardContent(string? Text, IReadOnlyList<string> Paths, bool IsDeferredRemoteFiles = false);
public interface IRemoteClipboard
{
    bool SupportsDeferredFiles => false;
    Task WriteDeferredFilesAsync(int count, System.Func<Task<RemoteClipboardContent>> fetch, CancellationToken ct) =>
        throw new System.NotSupportedException();
    Task<RemoteClipboardContent> ReadAsync(CancellationToken ct);
    Task WriteAsync(RemoteClipboardContent content, CancellationToken ct);
    async Task<RemoteClipboardContent> ReadAfterCopyAsync(System.Func<Task> copy,CancellationToken ct)
    {
        await copy();await Task.Delay(100,ct);return await ReadAsync(ct);
    }
}
