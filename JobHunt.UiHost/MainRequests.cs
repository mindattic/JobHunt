using System.Collections.Concurrent;
using JobHunt.Contract;
using MindAttic.Components.Electron.Host;

namespace JobHunt.UiHost;

/// <summary>How long a board request may wait for Electron's main process before it fails.</summary>
public sealed class MainRequestOptions
{
    public TimeSpan BoardTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>For <c>board.open</c>, which waits for the window to load and place the view: slow on a busy PC.
    /// Longer than main's own limit (<c>PLACE_TIMEOUT_MS</c> in boards.ts), so main's reason is the one reported.</summary>
    public TimeSpan BoardOpenTimeout { get; set; } = TimeSpan.FromMinutes(3);
}

/// <summary>
/// Requests to Electron: its main process (board.open, board.close, board.show, board.url, board.hasCookie,
/// shell.openExternal, shell.openPath) or its window (shell.pickFile, shell.confirm, shell.inform). The Bridge protocol has no
/// host-to-client call, so a request is the event <c>event.&lt;method&gt;</c> carrying
/// <c>{ id, params }</c>, and Electron answers with <c>jobhunt.main.reply { id, result?, error? }</c>.
/// Board views exist only once main has said <c>jobhunt.main.ready</c>.
/// </summary>
public sealed class MainRequests(IElectronEvents events, ILogger<MainRequests> log)
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<MainReplyResult?>> pending = new();

    /// <summary>True once main can host board views and answer requests.</summary>
    public bool Ready { get; private set; }

    public void MarkReady() => Ready = true;

    /// <summary>Asks main and waits for its answer; <paramref name="timeout"/> null waits for the
    /// person (a file picker or a confirmation). <paramref name="parameters"/> is the event's request record.</summary>
    public async Task<MainReplyResult?> RequestAsync(string method, object parameters, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        var id = Guid.NewGuid().ToString("N");
        var reply = new TaskCompletionSource<MainReplyResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id] = reply;
        try
        {
            events.Publish(method, new { id, @params = parameters });
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (timeout is { } limit) cts.CancelAfter(limit);
            try { return await reply.Task.WaitAsync(cts.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new TimeoutException($"Electron didn't answer {method} within {timeout!.Value.TotalSeconds:0} seconds.");
            }
        }
        finally
        {
            pending.TryRemove(id, out _);
        }
    }

    /// <summary>Tells main without waiting for an answer.</summary>
    public void Send(string method, object parameters) =>
        events.Publish(method, new { id = Guid.NewGuid().ToString("N"), @params = parameters });

    /// <summary>Main's answer to request <paramref name="id"/>; false when nothing waits for it.</summary>
    public bool Reply(string id, MainReplyResult? result, string? error)
    {
        if (!pending.TryRemove(id, out var waiting))
        {
            log.LogDebug("A reply to {Id} arrived with nothing waiting for it", id);
            return false;
        }
        if (error is not null) waiting.TrySetException(new InvalidOperationException(error));
        else waiting.TrySetResult(result);
        return true;
    }
}
