using System;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Infrastructure;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class RetryPolicyTests
{
    [Fact]
    public async Task ExecuteAsync_SucceedsAfterTransientFailures()
    {
        int attempts = 0;

        int result = await RetryPolicy.ExecuteAsync(ct =>
        {
            attempts++;
            if (attempts < 3)
            {
                throw new InvalidOperationException("transient");
            }

            return Task.FromResult(42);
        }, maxAttempts: 3, delay: _ => TimeSpan.Zero);

        Assert.Equal(42, result);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_ThrowsAfterMaxAttempts()
    {
        int attempts = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RetryPolicy.ExecuteAsync<int>(ct =>
            {
                attempts++;
                throw new InvalidOperationException("always fails");
            }, maxAttempts: 3, delay: _ => TimeSpan.Zero));

        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_DoesNotRetryOnCancellation()
    {
        int attempts = 0;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            RetryPolicy.ExecuteAsync<int>(ct =>
            {
                attempts++;
                return Task.FromResult(1);
            }, maxAttempts: 3, delay: _ => TimeSpan.Zero, cancellationToken: cts.Token));

        Assert.Equal(0, attempts);
    }
}
