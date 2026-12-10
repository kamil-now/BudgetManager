using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace BudgetManager.Api.Configuration;

public sealed class DemoGlobalLimiter(IOptions<DemoRateLimit> options) : IDisposable
{
    public RateLimiter Limiter { get; } = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
    {
        PermitLimit = options.Value.GlobalPermitLimit,
        Window = TimeSpan.FromSeconds(options.Value.WindowSeconds),
        QueueLimit = 0,
    });

    public void Dispose() => Limiter.Dispose();
}
