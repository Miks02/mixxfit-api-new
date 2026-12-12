using System.Diagnostics;
using System.Runtime.CompilerServices;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Infrastructure.Decorators;

public class LoggingDecorator<TRequest, TResponse>(
    ILogger<LoggingDecorator<TRequest, TResponse>> logger,
    IHandler<TRequest, TResponse> inner)
    : IHandler<TRequest, TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TRequest request, CancellationToken ct = default)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        logger.LogDebug("{RequestName} started", requestName);

        try
        {
            var response = await inner.HandleAsync(request, ct);
            stopwatch.Stop();

            if (response is Error error)
            {
                var hasFailureErrors = error.Type == ErrorType.Failure;
                var logLevel = hasFailureErrors ? LogLevel.Warning : LogLevel.Information;

                logger.Log(logLevel, "{RequestName} failed in {ElapsedMs}ms - error: {@Error}",
                    requestName, stopwatch.ElapsedMilliseconds, error);
            }
            else
            {
                logger.LogInformation(
                    "{RequestName} completed in {ElapsedMs}ms",
                    requestName, stopwatch.ElapsedMilliseconds);
            }

            return response;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            stopwatch.Stop();

            logger.LogWarning(
                "{RequestName} threw an unhandled exception after {ElapsedMs}ms", 
                requestName, stopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}