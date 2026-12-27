using Microsoft.AspNetCore.Http;
using Raavi.Application.Common;

namespace Raavi.Infrastructure.Http;

/// <summary>Logs HTTP 5xx responses that did not already go through the exception handlers, using the application error code when present.</summary>
internal sealed class ServerErrorLoggingMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context).ConfigureAwait(false);
        var status = context.Response.StatusCode;
        if (status < StatusCodes.Status500InternalServerError)
        {
            return;
        }

        if (context.Items.ContainsKey(ErrorSinkReporter.LoggedItemKey))
        {
            return;
        }

        if (context.Items.TryGetValue(ErrorSinkReporter.HttpErrorItemKey, out var item) && item is Error err)
        {
            ErrorSinkReporter.ReportHttpFailure(context, status, err.Message, err.Code);
            return;
        }

        ErrorSinkReporter.ReportHttpFailure(context, status, $"HTTP {status} without an unhandled exception.", "http.server_error");
    }
}