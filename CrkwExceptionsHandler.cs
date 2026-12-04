using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;

namespace CroketWorld.ImgToIcon;

/// <summary>Contains user-facing details for an unexpected application exception.</summary>
[SuppressMessage("Design", "CA1515", Justification = "The desktop project and the console entry point share this public exception-reporting API.")]
public sealed record CrkwExceptionHandlingResult
{
    /// <summary>Initializes an exception-report response.</summary>
    /// <param name="userMessageKey">The translation key for the user-facing message.</param>
    /// <param name="userMessage">A message in the current UI language.</param>
    /// <param name="reportUrl">The public GitHub issue form URL.</param>
    public CrkwExceptionHandlingResult(string userMessageKey, string userMessage, Uri reportUrl)
    {
        UserMessageKey = userMessageKey;
        UserMessage = userMessage;
        ReportUrl = reportUrl;
    }

    /// <summary>Gets the localization key for the user-facing error message.</summary>
    public string UserMessageKey { get; }

    /// <summary>Gets the user-facing error message in the current UI language.</summary>
    public string UserMessage { get; }

    /// <summary>Gets the URL where the user can create an issue report.</summary>
    public Uri ReportUrl { get; }
}

/// <summary>Builds issue-report information and handles unhandled console exceptions.</summary>
[SuppressMessage("Design", "CA1515", Justification = "This public handler is shared with the ImgToIconGUI project.")]
public static class CrkwExceptionsHandler
{
    /// <summary>Gets the GitHub issue creation page for ImgToIcon.</summary>
    public const string ReportUrl = "https://github.com/croketworld/ImgToIcon/issues/new";

    /// <summary>Gets the translation key used for the unexpected-error message.</summary>
    public const string UserMessageTranslationKey = "ReportErrorForm.$messages.unhandledException";

    private static int _consoleHandlersRegistered;

    /// <summary>Creates localized user-facing details for an unexpected exception.</summary>
    /// <param name="exception">The exception to report.</param>
    /// <returns>The user-facing message and the issue-report URL.</returns>
    public static CrkwExceptionHandlingResult HandleException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var isSpanish = string.Equals(
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            "es",
            StringComparison.OrdinalIgnoreCase);
        var message = isSpanish
            ? "ImgToIcon ha encontrado un error inesperado. La aplicación no envía telemetría automática. Agradeceremos que dediques dos minutos a compartir un informe para ayudarnos a mejorarla."
            : "ImgToIcon has encountered an unexpected error. The app does not send automatic telemetry. We would appreciate you taking two minutes to share a report and help us improve it.";
        return new CrkwExceptionHandlingResult(UserMessageTranslationKey, message, new Uri(ReportUrl, UriKind.Absolute));
    }

    /// <summary>Creates an English issue-report template containing exception and environment details.</summary>
    /// <param name="exception">The exception to include in the template.</param>
    /// <param name="applicationVersion">The application version, or an empty string when unavailable.</param>
    /// <returns>An editable Markdown report template.</returns>
    public static string CreateIssueTemplate(Exception exception, string? applicationVersion = null)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return CreateIssueTemplate(exception.Message, exception.ToString(), applicationVersion);
    }

    /// <summary>Creates an English issue-report template from exception text.</summary>
    /// <param name="exceptionMessage">The exception message to include in the report.</param>
    /// <param name="exceptionDetails">The full exception details, such as its stack trace.</param>
    /// <param name="applicationVersion">The application version, or an empty string when unavailable.</param>
    /// <returns>An editable Markdown report template.</returns>
    public static string CreateIssueTemplate(string exceptionMessage, string exceptionDetails, string? applicationVersion = null)
    {
        ArgumentNullException.ThrowIfNull(exceptionMessage);
        ArgumentNullException.ThrowIfNull(exceptionDetails);
        return $"""
            ## Error report

            ### Summary
            [Describe what happened.]

            ### Steps to reproduce
            1. [Add the steps that led to the error.]

            ### Expected behaviour
            [Describe what you expected to happen.]

            ### Actual behaviour
            [Describe what happened instead.]

            ### Exception message
            {exceptionMessage}

            ### Exception details
            ```text
            {exceptionDetails}
            ```

            ### Environment
            - ImgToIcon version: {applicationVersion ?? "unknown"}
            - Operating system: {RuntimeInformation.OSDescription}
            - .NET runtime: {Environment.Version}
            """;
    }

    /// <summary>Registers process-wide console handlers for unhandled and unobserved exceptions.</summary>
    public static void RegisterConsoleHandlers()
    {
        if (Interlocked.Exchange(ref _consoleHandlersRegistered, 1) != 0)
            return;

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs eventArgs)
    {
        var exception = eventArgs.ExceptionObject as Exception
            ?? new InvalidOperationException("The runtime reported an unknown unhandled exception.");
        WriteConsoleReport(exception);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs eventArgs)
    {
        WriteConsoleReport(eventArgs.Exception);
        eventArgs.SetObserved();
    }

    private static void WriteConsoleReport(Exception exception)
    {
        var details = HandleException(exception);
        try
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine(details.UserMessage);
            Console.Error.WriteLine($"Report this error: {details.ReportUrl}");
            Console.Error.WriteLine();
            Console.Error.WriteLine(exception);
        }
        catch (Exception outputException) when (outputException is IOException or InvalidOperationException)
        {
            // Avoid throwing a second exception while reporting an unhandled one.
        }
    }
}
