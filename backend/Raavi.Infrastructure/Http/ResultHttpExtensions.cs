using Microsoft.AspNetCore.Http;
using Raavi.Application.Common;

namespace Raavi.Infrastructure.Http;

/// <summary>Maps application <see cref="Result"/> failures to RFC 9457 problem details carrying the stable error <c>code</c>.</summary>
public static class ResultHttpExtensions
{
    public static IResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new ReportedProblemDetailsResult(error);
    }

    internal static int StatusCodeFor(Error error) => error.Kind switch
    {
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
        ErrorKind.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
        ErrorKind.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
        ErrorKind.TooManyRequests => StatusCodes.Status429TooManyRequests,
        _ => StatusCodes.Status400BadRequest,
    };

    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);
        return result.IsSuccess ? onSuccess(result.Value) : result.Error!.ToProblem();
    }

    public static IResult ToHttp(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? Results.NoContent() : result.Error!.ToProblem();
    }
}

/// <summary>Writes RFC 9457 problem details and marks <see cref="Error"/> on the context so 5xx logging records the stable API code.</summary>
internal sealed class ReportedProblemDetailsResult(Error error) : IResult
{
    public Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        httpContext.Items[ErrorSinkReporter.HttpErrorItemKey] = error;
        return Results.Problem(
            statusCode: ResultHttpExtensions.StatusCodeFor(error),
            title: error.Message,
            type: $"https://raavi.dev/errors/{error.Code}",
            extensions: new Dictionary<string, object?> { ["code"] = error.Code }).ExecuteAsync(httpContext);
    }
}
