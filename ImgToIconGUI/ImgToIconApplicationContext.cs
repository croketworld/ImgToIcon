using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using CroketWorld.ImgToIconGUI.Forms;

namespace CroketWorld.ImgToIconGUI;

[SuppressMessage("Reliability", "CA2007", Justification = "The Shown event handler must preserve the WinForms synchronization context.")]
internal sealed class ImgToIconApplicationContext : ApplicationContext, IAsyncDisposable
{
    private readonly string[] _startupArguments;
    private readonly SplashForm _splash;
    private readonly SingleInstancePipeServer _pipeServer = new();
    private readonly ConcurrentQueue<InstanceLaunchRequest> _pendingRequests = new();
    private readonly object _requestLock = new();
    private MainForm? _mainForm;
    private bool _ready;

    public ImgToIconApplicationContext(string[] startupArguments)
    {
        _startupArguments = startupArguments;
        _splash = new SplashForm(System.Reflection.Assembly.GetExecutingAssembly());
        _splash.Shown += async (_, _) => await LoadApplicationAsync();
        _pipeServer.Start(ReceiveRequest);
        _splash.Show();
    }

    public async ValueTask DisposeAsync() => await _pipeServer.DisposeAsync().ConfigureAwait(false);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _splash.Dispose();
            _mainForm?.Dispose();
        }
        base.Dispose(disposing);
    }

    [SuppressMessage("Reliability", "CA2007", Justification = "Startup must resume on the WinForms thread before forms are created and shown.")]
    [SuppressMessage("Design", "CA1031", Justification = "A startup failure must be displayed and close the splash instead of leaving a hung UI loop.")]
    private async Task LoadApplicationAsync()
    {
        try
        {
            var session = await AppSession.LoadAsync();
            session.SetLanguage(session.General.Language);
            GuiUnhandledExceptionHandler.Configure(session, owner: null);
            _splash.ApplyLanguage(session.CurrentTranslation);

            var mainForm = new MainForm(session);
            GuiUnhandledExceptionHandler.Configure(session, mainForm);
            lock (_requestLock)
            {
                _mainForm = mainForm;
                _ready = true;
            }

            MainForm = mainForm;
            mainForm.Show();
            _splash.Close();

            if (_startupArguments.Length > 0)
                mainForm.HandleLaunchRequest(_startupArguments, activateOnly: false, Environment.CurrentDirectory);

            while (_pendingRequests.TryDequeue(out var request))
                mainForm.HandleLaunchRequest(request.Arguments, request.ActivateOnly, request.WorkingDirectory);
        }
        catch (Exception exception)
        {
            GuiUnhandledExceptionHandler.ReportStartupException(exception);
            _splash.Close();
            ExitThread();
        }
    }

    private void ReceiveRequest(InstanceLaunchRequest request)
    {
        MainForm? mainForm;
        lock (_requestLock)
        {
            if (!_ready || _mainForm is null)
            {
                _pendingRequests.Enqueue(request);
                return;
            }

            mainForm = _mainForm;
        }

        if (mainForm.IsDisposed || !mainForm.IsHandleCreated)
        {
            _pendingRequests.Enqueue(request);
            return;
        }

        try
        {
            mainForm.BeginInvoke(new Action(() => mainForm.HandleLaunchRequest(request.Arguments, request.ActivateOnly, request.WorkingDirectory)));
        }
        catch (InvalidOperationException)
        {
            _pendingRequests.Enqueue(request);
        }
    }
}
