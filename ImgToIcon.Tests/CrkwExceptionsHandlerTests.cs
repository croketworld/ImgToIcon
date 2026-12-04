using System.Globalization;
using CroketWorld.ImgToIcon;

namespace CroketWorld.ImgToIcon.Tests;

public sealed class CrkwExceptionsHandlerTests
{
    [Fact]
    public void HandleExceptionReturnsLocalizedMessageAndIssueUrl()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
            var spanish = CrkwExceptionsHandler.HandleException(new InvalidOperationException("sample"));
            Assert.Contains("telemetría automática", spanish.UserMessage, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("dos minutos", spanish.UserMessage, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(new Uri(CrkwExceptionsHandler.ReportUrl), spanish.ReportUrl);

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-GB");
            var english = CrkwExceptionsHandler.HandleException(new InvalidOperationException("sample"));
            Assert.Contains("automatic telemetry", english.UserMessage, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("two minutes", english.UserMessage, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void CreateIssueTemplateIncludesEnglishFieldsAndExceptionDetails()
    {
        var template = CrkwExceptionsHandler.CreateIssueTemplate("sample failure", "InvalidOperationException: sample failure", "1.2.3");

        Assert.Contains("## Summary", template, StringComparison.Ordinal);
        Assert.Contains("## Steps to reproduce", template, StringComparison.Ordinal);
        Assert.Contains("### Expected behaviour", template, StringComparison.Ordinal);
        Assert.Contains("### Actual behaviour", template, StringComparison.Ordinal);
        Assert.Contains("## Exception details", template, StringComparison.Ordinal);
        Assert.Contains("sample failure", template, StringComparison.Ordinal);
        Assert.Contains("1.2.3", template, StringComparison.Ordinal);
    }

    [Fact]
    public void RegisterConsoleHandlersCanBeCalledRepeatedly()
    {
        CrkwExceptionsHandler.RegisterConsoleHandlers();
        CrkwExceptionsHandler.RegisterConsoleHandlers();
    }
}
