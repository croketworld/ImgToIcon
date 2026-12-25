using System.Diagnostics.CodeAnalysis;
using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI;

namespace ImgToIconGUI.Tests;

/// <summary>The queue works without any window.</summary>
[SuppressMessage("Reliability", "CA2007", Justification = "The tests have no context to go back to.")]
public sealed class ConversionQueueTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("imgtoicon-queue-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EveryPendingTaskIsConverted(bool parallel)
    {
        using var queue = await CreateAsync();
        var tasks = Enumerable.Range(0, 5).Select(i => queue.Add(Options($"{i}.png"))).ToArray();
        Assert.True(queue.CanRun);

        await (parallel ? queue.RunInParallelAsync() : queue.RunInOrderAsync());

        Assert.All(tasks, static task => Assert.Equal((ConversionTaskState.Completed, 1, 1), (task.State, task.Completed, task.Total)));
        Assert.Equal(5, Directory.GetFiles(_folder, "*.webp").Length);
        Assert.False(queue.CanRun);
    }

    [Fact]
    public async Task InOrderThereIsOnlyOneAtTheSameTime()
    {
        using var queue = await CreateAsync();
        for (var i = 0; i < 4; i++)
            queue.Add(Options($"{i}.png"));
        var most = 0;
        queue.Changed += (_, _) => most = Math.Max(most, queue.Items.Count(static task => task.State == ConversionTaskState.Running));

        await queue.RunInOrderAsync();

        Assert.Equal(1, most);
    }

    [Fact]
    public async Task AFailedTaskKeepsItsErrorAndTheOthersContinue()
    {
        using var queue = await CreateAsync();
        var missing = new ConversionOptions();
        missing.Inputs.Add(Path.Combine(_folder, "missing.png"));
        var failed = queue.Add(missing);
        var good = queue.Add(Options("a.png"));
        var status = string.Empty;
        queue.StatusChanged += (_, text) => status = text;

        await queue.RunInOrderAsync();

        // The status counts the images of all the tasks, not only of the last one.
        Assert.Matches("1.*1", status);
        queue.Add(Options("b.png"));
        await queue.RunInOrderAsync();
        Assert.Matches("2.*1", status);

        Assert.Equal((ConversionTaskState.Failed, ConversionTaskState.Completed), (failed.State, good.State));
        Assert.Contains("missing.png", failed.ProgressText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATaskRemovedWhileOthersRunIsNotConverted()
    {
        using var queue = await CreateAsync();
        queue.Add(Options("a.png"));
        var removed = queue.Add(Options("b.png"));

        var batch = queue.RunInOrderAsync();
        queue.Remove([removed]);
        await batch;

        Assert.Equal(ConversionTaskState.Pending, removed.State);
        Assert.Equal(["a.webp"], Directory.GetFiles(_folder, "*.webp").Select(static f => Path.GetFileName(f)));
    }

    [Fact]
    public async Task ACanceledTaskSaysSoAndARunningOneCannotBeRemoved()
    {
        using var queue = await CreateAsync();
        // It is canceled between images, so there must be some left.
        var options = Options("a.png");
        for (var i = 0; i < 60; i++)
            options.Inputs.AddRange(Options($"{i}.png").Inputs);
        var task = queue.Add(options);

        var running = queue.RunAsync(task);
        queue.Remove([task]);
        Assert.Single(queue.Items);
        ConversionQueue.Cancel([task]);
        await running;

        Assert.Equal(ConversionTaskState.Canceled, task.State);
        Assert.Null(task.Cancellation);
        Assert.InRange(Directory.GetFiles(_folder, "*.webp").Length, 0, 59);
    }

    [Fact]
    public async Task AfterStoppingNothingElseStarts()
    {
        using var queue = await CreateAsync();
        queue.Add(Options("a.png"));
        var second = queue.Add(Options("b.png"));

        var batch = queue.RunInOrderAsync();
        queue.Stop();
        await batch;

        Assert.Equal(ConversionTaskState.Pending, second.State);
        Assert.False(File.Exists(Path.Combine(_folder, "b.webp")));
    }

    [Fact]
    public async Task OnlyATaskThatHasNotStartedCanBeChanged()
    {
        using var queue = await CreateAsync();
        var task = queue.Add(Options("a.png"));
        var changed = Options("b.png");

        Assert.True(queue.TryUpdate(task, changed));
        await queue.RunAsync(task);

        Assert.Same(changed, task.Options);
        Assert.False(queue.TryUpdate(task, Options("c.png")));
        await queue.RunAsync(task);
        Assert.Single(Directory.GetFiles(_folder, "*.webp"));
    }

    [Fact]
    public async Task TheLogIsWrittenAndItsErrorIsShown()
    {
        using var queue = await CreateAsync();
        var log = Path.Combine(_folder, "a.log");
        var good = Options("a.png");
        good.LogPath = log;
        var bad = Options("b.png");
        bad.LogPath = _folder;
        queue.Add(good);
        var failed = queue.Add(bad);

        await queue.RunInOrderAsync();

        Assert.Contains("OK ", await File.ReadAllTextAsync(log), StringComparison.Ordinal);
        Assert.Equal(ConversionTaskState.Failed, failed.State);
        Assert.Contains(_folder, failed.Error, StringComparison.Ordinal);
    }

    private static async Task<ConversionQueue> CreateAsync() => new(await AppSession.LoadAsync());

    private ConversionOptions Options(string name)
    {
        var path = Path.Combine(_folder, name);
        using (var image = new Bitmap(16, 16))
            image.Save(path);
        var options = new ConversionOptions { Format = "webp" };
        options.Inputs.Add(path);
        return options;
    }
}
