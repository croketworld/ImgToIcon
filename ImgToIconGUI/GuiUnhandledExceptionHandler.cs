using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI.Forms;

namespace CroketWorld.ImgToIconGUI;

internal static class GuiUnhandledExceptionHandler
{
    private static readonly ConditionalWeakTable<Exception, object> ReportedExceptions = new();
    private static readonly object ExceptionLock = new();
    private static Func<string, string, string> _localize = static (_, fallback) => fallback;
    private static string _applicationVersion = "unknown";
    private static VisualSettings? _visualSettings;
    private static Form? _owner;
    private static int _registered;

    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0)
            return;

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += ApplicationUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += DomainUnhandledException;
        TaskScheduler.UnobservedTaskException += UnobservedTaskException;
    }

    public static void Configure(AppSession session, Form? owner)
    {
        ArgumentNullException.ThrowIfNull(session);
        _localize = session.Localize;
        _applicationVersion = session.ApplicationAssembly.GetName().Version?.ToString(3) ?? "unknown";
        _visualSettings = session.Visual;
        _owner = owner;
    }

    public static void ReportStartupException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (TryMarkAsReported(exception))
            DisplayException(exception, owner: null);
    }

    private static void ApplicationUnhandledException(object sender, ThreadExceptionEventArgs eventArgs) =>
        DispatchException(eventArgs.Exception);

    private static void DomainUnhandledException(object sender, UnhandledExceptionEventArgs eventArgs)
    {
        var exception = eventArgs.ExceptionObject as Exception
            ?? new InvalidOperationException("The runtime reported an unknown unhandled exception.");
        if (!TryMarkAsReported(exception))
            return;

        if (eventArgs.IsTerminating)
        {
            ShowFatalReport(exception);
            return;
        }

        DispatchMarkedException(exception);
    }

    private static void UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs eventArgs)
    {
        eventArgs.SetObserved();
        DispatchException(eventArgs.Exception);
    }

    private static void DispatchException(Exception exception)
    {
        if (!TryMarkAsReported(exception))
            return;
        DispatchMarkedException(exception);
    }

    private static void DispatchMarkedException(Exception exception)
    {
        var owner = _owner;
        if (owner is not null && !owner.IsDisposed && owner.IsHandleCreated)
        {
            if (owner.InvokeRequired)
            {
                try
                {
                    owner.BeginInvoke(new Action(() => DisplayException(exception, owner)));
                    return;
                }
                catch (InvalidOperationException)
                {
                    // The owner closed between the handle check and BeginInvoke.
                }
            }
            else
            {
                DisplayException(exception, owner);
                return;
            }
        }

        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            DisplayException(exception, owner: null);
        else
            StartReportThread(exception, waitForClose: false);
    }

    [SuppressMessage("Design", "CA1031", Justification = "The exception-reporting path must not allow a failure in its own form to become a second unhandled exception.")]
    private static void DisplayException(Exception exception, Form? owner)
    {
        var exceptionDetails = CrkwExceptionsHandler.HandleException(exception);
        var userMessage = _localize(exceptionDetails.UserMessageKey, exceptionDetails.UserMessage);
        try
        {
            using var report = new ReportErrorForm(
                userMessage,
                exception.Message,
                exception.ToString(),
                exceptionDetails.ReportUrl.AbsoluteUri,
                _applicationVersion,
                _localize,
                _visualSettings);
            if (owner is not null && !owner.IsDisposed)
                report.ShowDialog(owner);
            else
                report.ShowDialog();
        }
        catch (Exception reportException)
        {
            try
            {
                MessageBox.Show(
                    $"{userMessage}{Environment.NewLine}{Environment.NewLine}{exception.Message}{Environment.NewLine}{exceptionDetails.ReportUrl}{Environment.NewLine}{reportException.Message}",
                    "ImgToIcon",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch (Exception)
            {
                Console.Error.WriteLine($"{userMessage} {exception.Message} {exceptionDetails.ReportUrl}");
            }
        }
    }

    private static void ShowFatalReport(Exception exception) => StartReportThread(exception, waitForClose: true);

    private static void StartReportThread(Exception exception, bool waitForClose)
    {
        var reportThread = new Thread(() => DisplayException(exception, owner: null))
        {
            Name = "ImgToIcon error report",
            IsBackground = !waitForClose
        };
        reportThread.SetApartmentState(ApartmentState.STA);
        reportThread.Start();
        if (waitForClose)
            reportThread.Join();
    }

    private static bool TryMarkAsReported(Exception exception)
    {
        lock (ExceptionLock)
        {
            if (ReportedExceptions.TryGetValue(exception, out _))
                return false;
            ReportedExceptions.Add(exception, new object());
            return true;
        }
    }
}
