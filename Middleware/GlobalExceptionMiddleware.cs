
using System.Data.Common;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Token2Core.Middleware
{
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        public GlobalExceptionMiddleware(
            RequestDelegate next,
            ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                if (context.Response.HasStarted)
                {
                    throw;
                }

                _logger.LogError(
                    ex,
                    "Unhandled exception. Request: {Method} {Path}. TraceId: {TraceId}",
                    context.Request.Method,
                    context.Request.Path,
                    context.TraceIdentifier
                );

                context.Response.Clear();

                if (IsTransientDatabaseFailure(ex))
                {
                    _logger.LogWarning(
                        "Temporary database failure detected. Returning HTTP 503. TraceId: {TraceId}",
                        context.TraceIdentifier
                    );

                    context.Response.StatusCode =
                        StatusCodes.Status503ServiceUnavailable;

                    context.Response.Headers["Retry-After"] = "5";

                    var problem = new ProblemDetails
                    {
                        Status = StatusCodes.Status503ServiceUnavailable,
                        Title = "Service temporarily unavailable.",
                        Detail = "The database is temporarily unavailable. Please try again later.",
                        Instance = context.Request.Path
                    };

                    problem.Extensions["traceId"] =
                        context.TraceIdentifier;

                    await context.Response.WriteAsJsonAsync(
                        problem,
                        cancellationToken: context.RequestAborted
                    );

                    return;
                }

                _logger.LogWarning(
                    "Returning HTTP 500 for a non-transient exception. TraceId: {TraceId}",
                    context.TraceIdentifier
                );

                context.Response.StatusCode =
                    (int)HttpStatusCode.InternalServerError;

                var errorProblem = new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "An unexpected server error occurred.",
                    Detail = "Please try again later.",
                    Instance = context.Request.Path
                };

                errorProblem.Extensions["traceId"] =
                    context.TraceIdentifier;

                await context.Response.WriteAsJsonAsync(
                    errorProblem,
                    cancellationToken: context.RequestAborted
                );
            }
        }

        private bool IsTransientDatabaseFailure(Exception exception)
        {
            Exception? currentException = exception;

            while (currentException != null)
            {
                // SQL Server specific errors
                if (currentException is SqlException sqlException)
                {
                    _logger.LogWarning(
                        "SQL Server error detected. Number: {ErrorNumber}, Message: {Message}",
                        sqlException.Number,
                        sqlException.Message
                    );

                    // SQL command timeout
                    if (sqlException.Number == -2)
                    {
                        _logger.LogWarning(
                            "SQL command timeout detected."
                        );

                        return true;
                    }

                    // Other transient SQL errors
                    if (sqlException.IsTransient)
                    {
                        return true;
                    }
                }

                // Generic database errors
                if (currentException is DbException dbException &&
                    dbException.IsTransient)
                {
                    return true;
                }

                if (currentException is TimeoutException)
                {
                    return true;
                }

                currentException = currentException.InnerException;
            }

            return false;
        }
    }
    }


