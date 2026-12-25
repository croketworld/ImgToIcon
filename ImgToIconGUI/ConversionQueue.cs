using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CroketWorld.ImgToIcon;
using ImgToIconConverter = CroketWorld.ImgToIcon.ImageConverter;

namespace CroketWorld.ImgToIconGUI;

internal enum ConversionTaskState
{
    Pending,
    Running,
    Completed,
    Failed,
    Canceled
}

/// <summary>One row of the queue: what to convert and how it goes.</summary>
internal sealed class ConversionTaskItem(ConversionOptions options, AppSession session)
{
    private readonly AppSession _session = session;

    public ConversionOptions Options { get; set; } = options;
    public ConversionTaskState State { get; set; }
    public int Completed { get; set; }
    public int Total { get; set; }
    public int Failed { get; set; }
    public string? LastInput { get; set; }
    public string? Error { get; set; }
    public CancellationTokenSource? Cancellation { get; set; }

    public string DisplayName => Options.Inputs.Count == 1
        ? Path.GetFileName(Options.Inputs[0].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        : $"{Options.Inputs.Count} × {Options.Format.ToUpperInvariant()}";

    /// <summary>The name and the format, because the same image can be in several tasks.</summary>
    public string TaskText => Options.Inputs.Count == 1 ? $"{DisplayName} → {Options.Format.ToUpperInvariant()}" : DisplayName;

    public string StateText => State switch
    {
        ConversionTaskState.Pending => _session.Localize("MainForm.$values.task.pending", "Pending"),
        ConversionTaskState.Running => _session.Localize("MainForm.$values.task.running", "Running"),
        ConversionTaskState.Completed => _session.Localize("MainForm.$values.task.completed", "Completed"),
        ConversionTaskState.Failed => _session.Localize("MainForm.$values.task.failed", "Failed"),
        ConversionTaskState.Canceled => _session.Localize("MainForm.$values.task.canceled", "Canceled"),
        _ => string.Empty
    };

    public string ProgressText => State switch
    {
        ConversionTaskState.Pending => string.Empty,
        _ when !string.IsNullOrEmpty(Error) => Error,
        _ when Total > 0 => string.IsNullOrEmpty(LastInput) ? $"{Completed}/{Total}" : $"{Completed}/{Total} · {LastInput}",
        _ => string.Empty
    };
}

/// <summary>Keeps the conversion tasks and runs them, without knowing anything about the window.</summary>
[SuppressMessage("Reliability", "CA2007", Justification = "The queue continues on the thread of the window that uses it.")]
internal sealed class ConversionQueue(AppSession session) : IDisposable
{
    private readonly AppSession _session = session;
    private bool _batchRunning;
    private bool _stopped;

    public BindingList<ConversionTaskItem> Items { get; } = [];

    /// <summary>Occurs when a task or the queue changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Occurs with a text for the status bar.</summary>
    public event EventHandler<string>? StatusChanged;

    public bool CanRun => !_batchRunning && Items.Any(static task => task.State == ConversionTaskState.Pending);

    public bool IsRunning => Items.Any(static task => task.State == ConversionTaskState.Running);

    public ConversionTaskItem Add(ConversionOptions options)
    {
        var task = new ConversionTaskItem(options, _session);
        Items.Add(task);
        Changed?.Invoke(this, EventArgs.Empty);
        return task;
    }

    /// <summary>Changes the settings of a task that has not started.</summary>
    /// <returns>Whether the task was changed.</returns>
    public bool TryUpdate(ConversionTaskItem task, ConversionOptions options)
    {
        if (task.State != ConversionTaskState.Pending || !Items.Contains(task))
            return false;
        task.Options = options;
        Refresh(task);
        return true;
    }

    /// <summary>Removes the tasks that are not running.</summary>
    public void Remove(IEnumerable<ConversionTaskItem> tasks)
    {
        foreach (var task in tasks.Where(static task => task.State != ConversionTaskState.Running).ToArray())
        {
            Items.Remove(task);
            task.Cancellation?.Dispose();
            task.Cancellation = null;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public static void Cancel(IEnumerable<ConversionTaskItem> tasks)
    {
        foreach (var task in tasks.Where(static task => task.State == ConversionTaskState.Running))
            task.Cancellation?.Cancel();
    }

    public Task RunInOrderAsync() => RunBatchAsync(1);

    public Task RunInParallelAsync() => RunBatchAsync(Math.Clamp(_session.Behavior.MaximumParallelTasks, 1, 16));

    /// <summary>Runs one task, unless it has already started or is no longer in the queue.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "Conversion failures are isolated to the row so the queue and UI remain usable.")]
    public async Task RunAsync(ConversionTaskItem task)
    {
        if (_stopped || task.State != ConversionTaskState.Pending || !Items.Contains(task))
            return;

        task.State = ConversionTaskState.Running;
        using var cancellation = new CancellationTokenSource();
        task.Cancellation = cancellation;
        Refresh(task);
        SetStatus(string.Format(CultureInfo.CurrentCulture, _session.Localize("MainForm.$values.runningTask", "Converting {0}…"), task.DisplayName));

        var progress = new Progress<ConversionProgress>(update =>
        {
            // The last notices can arrive when the task has already finished.
            if (task.State != ConversionTaskState.Running)
                return;
            task.Completed = update.Completed;
            task.Total = update.Total;
            task.LastInput = Path.GetFileName(update.Result.InputPath);
            Refresh(task);
        });
        try
        {
            var summary = await ImgToIconConverter.ConvertAsync(task.Options, progress, cancellation.Token);
            task.State = summary.Failed > 0 ? ConversionTaskState.Failed : ConversionTaskState.Completed;
            task.Completed = summary.Results.Count;
            task.Total = summary.Results.Count;
            task.Failed = summary.Failed;
            task.LastInput = Path.GetFileName(summary.Results[^1].InputPath);
            task.Error = summary.Results.FirstOrDefault(static result => !result.Succeeded)?.Error;
            if (task.Options.LogPath is { } log && await Task.Run(() => ConversionLog.TryWrite(log, summary)) is { } logError)
            {
                task.State = ConversionTaskState.Failed;
                task.Error ??= logError;
            }

            ShowSummary();
        }
        catch (OperationCanceledException)
        {
            task.State = ConversionTaskState.Canceled;
            SetStatus(_session.Localize("MainForm.$values.canceled", "Conversion canceled."));
        }
        catch (Exception exception)
        {
            task.State = ConversionTaskState.Failed;
            task.Error = exception.Message;
            SetStatus(exception.Message);
        }
        finally
        {
            task.Cancellation = null;
            Refresh(task);
        }
    }

    /// <summary>Cancels what is running and does not start anything else.</summary>
    public void Stop()
    {
        _stopped = true;
        Cancel(Items);
    }

    public void Dispose() => Stop();

    private async Task RunBatchAsync(int atTheSameTime)
    {
        if (!CanRun)
            return;
        _batchRunning = true;
        Changed?.Invoke(this, EventArgs.Empty);
        using var turns = new SemaphoreSlim(atTheSameTime);
        try
        {
            var tasks = Items.Where(static item => item.State == ConversionTaskState.Pending).ToArray();
            await Task.WhenAll(tasks.Select(async task =>
            {
                await turns.WaitAsync();
                try
                {
                    await RunAsync(task);
                }
                finally
                {
                    turns.Release();
                }
            }));
            if (!_stopped && tasks.Length > 1)
                ShowSummary();
        }
        finally
        {
            _batchRunning = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    // The images of all the tasks that are in the queue, as the person sees them in the table.
    private void ShowSummary()
    {
        var finished = Items.Where(static task => task.State is ConversionTaskState.Completed or ConversionTaskState.Failed).ToArray();
        SetStatus(string.Format(CultureInfo.CurrentCulture, _session.Localize("MainForm.$values.completedSummary", "Completed: {0}; failed: {1}."), finished.Sum(static task => task.Completed - task.Failed), finished.Sum(static task => task.Failed)));
    }

    private void Refresh(ConversionTaskItem task)
    {
        var index = Items.IndexOf(task);
        if (index >= 0)
            Items.ResetItem(index);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SetStatus(string text) => StatusChanged?.Invoke(this, text);
}
