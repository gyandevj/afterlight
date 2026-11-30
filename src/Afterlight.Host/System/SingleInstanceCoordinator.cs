using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace Afterlight.Host.SystemServices;

/// <summary>
/// Per-user single-instance process guard and Named Pipe activation channel (<c>Local\Afterlight.Instance.&lt;UserSid&gt;</c>)
/// so launching <c>Afterlight.exe</c> a second time cleanly signals the running instance to reopen Studio.
/// </summary>
public sealed class SingleInstanceCoordinator : IDisposable
{
    private readonly string _mutexName;
    private readonly string _pipeName;
    private readonly Mutex _mutex;
    private readonly bool _ownsMutex;

    private CancellationTokenSource? _listenerCts;
    private Task? _listenerTask;
    private bool _disposed;

    public SingleInstanceCoordinator(string? instanceScopeSuffix = null)
    {
        string userSid = ResolveCurrentUserToken();
        string suffix = string.IsNullOrWhiteSpace(instanceScopeSuffix)
            ? userSid
            : $"{userSid}.{SanitizeToken(instanceScopeSuffix)}";

        _mutexName = $@"Local\Afterlight.Instance.{suffix}";
        _pipeName = $"Afterlight.Activate.{suffix}";

        _mutex = new Mutex(initiallyOwned: true, _mutexName, out bool createdNew);
        _ownsMutex = createdNew;
        IsPrimaryInstance = createdNew;

        if (IsPrimaryInstance)
        {
            _listenerCts = new CancellationTokenSource();
            CancellationToken ct = _listenerCts.Token;
            _listenerTask = Task.Run(() => ListenLoopAsync(ct), ct);
        }
    }

    public event EventHandler<string>? SecondInstanceActivated;

    public bool IsPrimaryInstance { get; }

    public string PipeName => _pipeName;

    public async Task<bool> SignalPrimaryInstanceAsync(string payload = "OPEN_STUDIO", int timeoutMs = 1200)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out, PipeOptions.Asynchronous);
            using var cts = new CancellationTokenSource(Math.Max(150, timeoutMs));
            await client.ConnectAsync(cts.Token).ConfigureAwait(false);

            byte[] bytes = Encoding.UTF8.GetBytes(string.IsNullOrWhiteSpace(payload) ? "OPEN_STUDIO" : payload);
            await client.WriteAsync(bytes, cts.Token).ConfigureAwait(false);
            await client.FlushAsync(cts.Token).ConfigureAwait(false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        if (_listenerCts is not null)
        {
            try { _listenerCts.Cancel(); } catch { }
            if (_listenerTask is not null)
            {
                try { _listenerTask.Wait(TimeSpan.FromMilliseconds(350)); } catch { }
            }
            _listenerCts.Dispose();
            _listenerCts = null;
        }

        if (_ownsMutex)
        {
            try { _mutex.ReleaseMutex(); } catch { }
        }
        _mutex.Dispose();
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 4,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);

                using var reader = new StreamReader(server, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 512, leaveOpen: true);
                string message = await reader.ReadToEndAsync(ct).ConfigureAwait(false);

                SecondInstanceActivated?.Invoke(this, string.IsNullOrWhiteSpace(message) ? "OPEN_STUDIO" : message.Trim());
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(100, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private static string ResolveCurrentUserToken()
    {
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            string? sid = identity.User?.Value;
            if (!string.IsNullOrWhiteSpace(sid))
            {
                return SanitizeToken(sid);
            }
        }
        catch
        {
            // Fall back to username.
        }

        return SanitizeToken(Environment.UserName);
    }

    private static string SanitizeToken(string raw)
    {
        Span<char> chars = stackalloc char[Math.Min(raw.Length, 96)];
        int n = 0;
        for (int i = 0; i < raw.Length && n < chars.Length; i++)
        {
            char c = raw[i];
            chars[n++] = char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_';
        }
        return n == 0 ? "user" : new string(chars[..n]);
    }
}
