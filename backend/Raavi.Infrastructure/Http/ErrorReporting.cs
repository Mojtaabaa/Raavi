using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Raavi.Application.Common;
using Raavi.Domain.Common;

namespace Raavi.Infrastructure.Http;

/// <summary>Writes to <see cref="IErrorSink"/> and the application log without failing the caller.</summary>
public static partial class ErrorSinkReporter
{
    public const string LoggedItemKey = "raavi.error-logged";

    /// <summary>Application <see cref="Error"/> attached while writing problem details (for the error log when there was no exception).</summary>
    public const string HttpErrorItemKey = "raavi.http-error";

    public static void ReportException(HttpContext httpContext, Exception exception, int statusCode)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is OperationCanceledException)
        {
            return;
        }

        try
        {
            var logger = httpContext.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Raavi.Errors");
            if (logger is not null)
            {
                LogRequestFailed(logger, exception, statusCode, httpContext.Request.Method, httpContext.Request.Path.Value);
            }
            var sink = httpContext.RequestServices.GetService<IErrorSink>();
            if (sink is null)
            {
                return;
            }

            sink.Report(BuildReport(httpContext, exception, statusCode));
            httpContext.Items[LoggedItemKey] = true;
        }
        catch (Exception)
        {
            // logging must never make the response worse
        }
    }

    public static void ReportBackground(IErrorSink? sink, ILogger logger, Exception exception, string path, string? tenantCode = null, Guid? userId = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is OperationCanceledException)
        {
            return;
        }

        LogBackgroundFailed(logger, exception, path);
        sink?.Report(new ErrorReport(
            DateTimeOffset.UtcNow,
            "background",
            tenantCode,
            userId,
            null,
            path,
            null,
            exception.GetType().FullName,
            ErrorText.Clean(exception.Message, ErrorText.MaxMessage),
            ErrorText.Clean(exception.ToString(), ErrorText.MaxStack),
            null,
            null));
    }

    public static void ReportHttpFailure(HttpContext httpContext, int statusCode, string message, string? exceptionType = null)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        if (httpContext.Items.ContainsKey(LoggedItemKey))
        {
            return;
        }

        try
        {
            var logger = httpContext.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Raavi.Errors");
            if (logger is not null)
            {
                LogHttpFailure(logger, statusCode, httpContext.Request.Method, httpContext.Request.Path.Value, message);
            }
            var sink = httpContext.RequestServices.GetService<IErrorSink>();
            if (sink is null)
            {
                return;
            }

            string? tenant = null;
            try
            {
                var context = httpContext.RequestServices.GetService<Raavi.Application.Abstractions.Tenancy.ITenantContext>();
                tenant = context is { IsResolved: true } ? context.Tenant.Code : null;
            }
            catch (Exception)
            {
                // no tenant
            }

            Guid? user = null;
            var sub = httpContext.User.FindFirst("sub")?.Value ?? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(sub, out var parsed))
            {
                user = parsed;
            }

            sink.Report(new ErrorReport(
                DateTimeOffset.UtcNow,
                "server",
                tenant,
                user,
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
                statusCode,
                exceptionType,
                ErrorText.Clean(message, ErrorText.MaxMessage),
                null,
                httpContext.TraceIdentifier,
                ErrorText.Clean(httpContext.Request.Headers.UserAgent.ToString(), 200)));
            httpContext.Items[LoggedItemKey] = true;
        }
        catch (Exception)
        {
            // best-effort
        }
    }

    private static ErrorReport BuildReport(HttpContext httpContext, Exception exception, int statusCode)
    {
        string? tenant = null;
        try
        {
            var context = httpContext.RequestServices.GetService<Raavi.Application.Abstractions.Tenancy.ITenantContext>();
            tenant = context is { IsResolved: true } ? context.Tenant.Code : null;
        }
        catch (Exception)
        {
            // no tenant
        }

        Guid? user = null;
        var sub = httpContext.User.FindFirst("sub")?.Value ?? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (Guid.TryParse(sub, out var parsed))
        {
            user = parsed;
        }

        return new ErrorReport(
            DateTimeOffset.UtcNow,
            "server",
            tenant,
            user,
            httpContext.Request.Method,
            httpContext.Request.Path.Value,
            statusCode,
            exception.GetType().FullName,
            ErrorText.Clean(exception.Message, ErrorText.MaxMessage),
            ErrorText.Clean(exception.ToString(), ErrorText.MaxStack),
            httpContext.TraceIdentifier,
            ErrorText.Clean(httpContext.Request.Headers.UserAgent.ToString(), 200));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Request failed ({StatusCode}): {Method} {Path}")]
    private static partial void LogRequestFailed(ILogger logger, Exception exception, int statusCode, string method, string? path);

    [LoggerMessage(Level = LogLevel.Error, Message = "Background operation failed: {Path}")]
    private static partial void LogBackgroundFailed(ILogger logger, Exception exception, string path);

    [LoggerMessage(Level = LogLevel.Error, Message = "HTTP {StatusCode}: {Method} {Path} — {Message}")]
    private static partial void LogHttpFailure(ILogger logger, int statusCode, string method, string? path, string message);
}

/// <summary>One error as the error log keeps it. Everything is already shortened and redacted by <see cref="ErrorText"/>.</summary>
public sealed record ErrorReport(
    DateTimeOffset At,
    string Source,
    string? TenantCode,
    Guid? UserId,
    string? Method,
    string? Path,
    int? StatusCode,
    string? ExceptionType,
    string Message,
    string? StackTrace,
    string? CorrelationId,
    string? UserAgent);

/// <summary>Where reported errors go (the Tenancy module stores them; hosts without it simply drop them).</summary>
public interface IErrorSink
{
    void Report(ErrorReport report);
}

/// <summary>Cuts and cleans error text before it is stored: secrets in connection strings and tokens never reach the log.</summary>
public static partial class ErrorText
{
    public const int MaxMessage = 1000;
    public const int MaxStack = 6000;

    public static string Clean(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var text = Secret().Replace(value, "$1=***");
        text = Bearer().Replace(text, "Bearer ***");
        return text.Length <= max ? text : text[..max] + "…";
    }

    [GeneratedRegex(@"(?i)\b(password|pwd|secret|token|apikey|api_key|authorization|user id|uid)\s*=\s*[^;,\s]+", RegexOptions.CultureInvariant)]
    private static partial Regex Secret();

    [GeneratedRegex(@"(?i)bearer\s+[A-Za-z0-9._~+/=-]{8,}", RegexOptions.CultureInvariant)]
    private static partial Regex Bearer();
}

/// <summary>Records every unhandled exception of a request and then lets the normal problem-details handler answer (it never handles the exception).</summary>
internal sealed class UnhandledExceptionLogger : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        if (exception is OperationCanceledException)
        {
            return ValueTask.FromResult(false);
        }

        ErrorSinkReporter.ReportException(httpContext, exception, StatusCodes.Status500InternalServerError);
        return ValueTask.FromResult(false);
    }
}

public static class ErrorReportingExtensions
{
    public static IServiceCollection AddRaaviErrorReporting(this IServiceCollection services)
    {
        services.AddExceptionHandler<UnhandledExceptionLogger>();
        return services;
    }
}
