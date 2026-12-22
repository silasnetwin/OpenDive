using System.Diagnostics;
using System.IO.Pipes;

namespace OpenDive.Platform.SingleInstance;

/// <summary>
/// Keeps one OpenDive process per Windows session and forwards activation requests
/// from a second process to the primary instance.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly string _pipeName;
    private readonly Mutex? _mutex;
    private readonly bool _ownsMutex;
    private readonly CancellationTokenSource _pipeCancellation = new();
    private readonly object _serverLock = new();
    private readonly Task? _pipeServerTask;
    private NamedPipeServerStream? _activeServer;
    private bool _disposed;

    private SingleInstanceGuard(string appId, Mutex? mutex, bool ownsMutex)
    {
        _mutex = mutex;
        _ownsMutex = ownsMutex;
        _pipeName = BuildPipeName(appId);
        IsPrimary = ownsMutex;

        if (IsPrimary)
        {
            _pipeServerTask = Task.Run(() => RunPipeServerAsync(_pipeCancellation.Token));
        }
    }

    public bool IsPrimary { get; }

    public event EventHandler? ActivationRequested;

    public static SingleInstanceGuard Create(string appId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        var mutexName = $@"Local\{Sanitize(appId)}.SingleInstance";
        var mutex = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
        if (createdNew)
        {
            return new SingleInstanceGuard(appId, mutex, ownsMutex: true);
        }

        mutex.Dispose();
        return new SingleInstanceGuard(appId, mutex: null, ownsMutex: false);
    }

    public bool SignalExistingInstance(TimeSpan timeout)
    {
        if (IsPrimary)
        {
            return true;
        }

        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < timeout)
        {
            try
            {
                using var client = new NamedPipeClientStream(
                    ".",
                    _pipeName,
                    PipeDirection.Out,
                    PipeOptions.Asynchronous);

                var remaining = timeout - stopwatch.Elapsed;
                client.Connect(Math.Max(1, (int)remaining.TotalMilliseconds));
                client.WriteByte(1);
                client.Flush();
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
            catch (IOException)
            {
                Thread.Sleep(50);
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        return false;
    }

    private async Task RunPipeServerAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                lock (_serverLock)
                {
                    _activeServer = server;
                }

                await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                _ = server.ReadByte();
                server.Dispose();

                lock (_serverLock)
                {
                    _activeServer = null;
                }

                ActivationRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (IOException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                lock (_serverLock)
                {
                    _activeServer?.Dispose();
                    _activeServer = null;
                }
            }
        }
    }

    private static string Sanitize(string value) =>
        string.Concat(value.Select(character => char.IsLetterOrDigit(character) || character is '.' or '-' or '_'
            ? character
            : '_'));

    private static string BuildPipeName(string appId) =>
        $"{Sanitize(appId)}.Activation.{Environment.UserName}.{Process.GetCurrentProcess().SessionId}";

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pipeCancellation.Cancel();

        lock (_serverLock)
        {
            _activeServer?.Dispose();
            _activeServer = null;
        }

        try
        {
            _pipeServerTask?.Wait(TimeSpan.FromSeconds(1));
        }
        catch (AggregateException)
        {
            // The server loop owns its shutdown exceptions.
        }

        _pipeCancellation.Dispose();

        if (_ownsMutex && _mutex is not null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // The mutex was already released.
            }

            _mutex.Dispose();
        }
    }
}
