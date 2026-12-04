namespace CroketWorld.ImgToIconGUI.Tests;

public sealed class SingleInstancePipeTests
{
    [Fact]
    public async Task PipeServerForwardsLaunchRequestToPrimaryInstanceHandler()
    {
        var pipeName = $"CroketWorld.ImgToIconGUI.Tests.{Guid.NewGuid():N}";
        var received = new TaskCompletionSource<InstanceLaunchRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var server = new SingleInstancePipeServer(pipeName);
        server.Start(request => received.TrySetResult(request));

        var request = new InstanceLaunchRequest
        {
            Arguments = ["--format", "webp", "image.png"],
            ActivateOnly = false,
            WorkingDirectory = Path.GetTempPath()
        };

        Assert.True(SingleInstancePipeServer.TryForward(request, pipeName));
        var forwarded = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(request.Arguments, forwarded.Arguments);
        Assert.Equal(request.ActivateOnly, forwarded.ActivateOnly);
        Assert.Equal(request.WorkingDirectory, forwarded.WorkingDirectory);
    }
}
