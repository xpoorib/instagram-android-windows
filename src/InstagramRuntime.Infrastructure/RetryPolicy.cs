using System;
using System.Threading;
using System.Threading.Tasks;

namespace InstagramRuntime.Infrastructure;

/// <summary>Simple exponential-backoff retry helper for transient failures.</summary>
public static class RetryPolicy
{
    /// <summary>
    /// Executes <paramref name="operation"/> until it succeeds or
    /// <paramref name="maxAttempts"/> attempts have been made.
    /// Operation-canceled exceptions are never retried.
    /// </summary>
    public static async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        int maxAttempts = 3,
        Func<int, TimeSpan>? delay = null,
        CancellationToken cancellationToken = default)
    {
        if (operation is null) throw new ArgumentNullException(nameof(operation));
        if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts));

        delay ??= attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));

        Exception? lastException = null;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await operation(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastException = ex;
                if (attempt < maxAttempts)
                {
                    await Task.Delay(delay(attempt), cancellationToken);
                }
            }
        }

        throw lastException ?? new InvalidOperationException("Retry policy failed without an exception.");
    }

    /// <summary>Non-generic overload of <see cref="ExecuteAsync{T}"/>.</summary>
    public static async Task ExecuteAsync(
        Func<CancellationToken, Task> operation,
        int maxAttempts = 3,
        Func<int, TimeSpan>? delay = null,
        CancellationToken cancellationToken = default)
    {
        await ExecuteAsync(async ct =>
        {
            await operation(ct);
            return 0;
        }, maxAttempts, delay, cancellationToken);
    }
}
