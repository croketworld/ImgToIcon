using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace CroketWorld.ImgToIconGUI;

internal sealed class InstanceLaunchRequest
{
    public string[] Arguments { get; init; } = [];
    public bool ActivateOnly { get; init; }
    public string WorkingDirectory { get; init; } = Environment.CurrentDirectory;
}

internal sealed class SingleInstancePipeServer : IAsyncDisposable
{
    private const string DefaultPipeName = "CroketWorld.ImgToIconGUI.Instance";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly CancellationTokenSource _cancellation = new();
    private readonly string _pipeName;
    private Task? _serverTask;

    public SingleInstancePipeServer(string? pipeName = null) =>
        _pipeName = string.IsNullOrWhiteSpace(pipeName) ? DefaultPipeName : pipeName;

    public void Start(Action<InstanceLaunchRequest> requestHandler)
    {
        ArgumentNullException.ThrowIfNull(requestHandler);
        _serverTask ??= Task.Run(() => RunAsync(requestHandler));
    }

    public async ValueTask DisposeAsync()
    {
        await _cancellation.CancelAsync().ConfigureAwait(false);
        if (_serverTask is not null)
        {
            try
            {
                await _serverTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Shutdown requested.
            }
        }

        _cancellation.Dispose();
    }

    public static bool TryForward(InstanceLaunchRequest request) => TryForward(request, DefaultPipeName);

    public static bool TryForward(InstanceLaunchRequest request, string pipeName)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(pipeName);
        var payload = JsonSerializer.Serialize(request, SerializerOptions);
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None);
                pipe.Connect(500);
                using var reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
                using var writer = new StreamWriter(pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 1024, leaveOpen: true)
                {
                    AutoFlush = true
                };
                writer.WriteLine(payload);
                return reader.ReadLine() == "OK";
            }
            catch (IOException)
            {
                Thread.Sleep(150);
            }
            catch (TimeoutException)
            {
                Thread.Sleep(150);
            }
        }

        return false;
    }

    private async Task RunAsync(Action<InstanceLaunchRequest> requestHandler)
    {
        while (!_cancellation.IsCancellationRequested)
        {
            var pipe = new NamedPipeServerStream(
                _pipeName,
                PipeDirection.InOut,
                maxNumberOfServerInstances: 1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await using var pipeLifetime = pipe.ConfigureAwait(false);
            await pipe.WaitForConnectionAsync(_cancellation.Token).ConfigureAwait(false);

            using var reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 1024, leaveOpen: true)
            {
                AutoFlush = true
            };
            var line = await reader.ReadLineAsync(_cancellation.Token).ConfigureAwait(false);
            if (line is null)
                continue;

            try
            {
                var request = JsonSerializer.Deserialize<InstanceLaunchRequest>(line, SerializerOptions);
                if (request is not null)
                    requestHandler(request);
                await writer.WriteLineAsync("OK").ConfigureAwait(false);
            }
            catch (JsonException)
            {
                await writer.WriteLineAsync("INVALID").ConfigureAwait(false);
            }
        }
    }
}
