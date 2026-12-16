namespace BudgetManager.E2E;

// Expects the app of tests/BudgetManager.E2E/compose.yaml to be running at Constants.BaseUrl.
public class BrowserFixture : IAsyncLifetime
{
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private readonly Dictionary<IBrowserContext, string> _traces = [];

    public virtual async Task InitializeAsync()
    {
        SetDefaultExpectTimeout(Constants.ExpectTimeout);
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    // Every page records a trace, saved to Constants.TracesFolder when its context closes, so a failure can be replayed.
    public async Task<IPage> NewPageAsync(BrowserNewContextOptions options, string name)
    {
        var context = await _browser.NewContextAsync(options);
        context.SetDefaultTimeout(Constants.ActionTimeout);
        context.SetDefaultNavigationTimeout(Constants.NavigationTimeout);
        await context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true });
        _traces[context] = $"{DateTime.UtcNow:HHmmss.fff}-{name}.zip";
        return await context.NewPageAsync();
    }

    public async Task CloseAsync(IBrowserContext context)
    {
        await context.Tracing.StopAsync(new() { Path = Path.Combine(Constants.TracesFolder, _traces[context]) });
        _traces.Remove(context);
        await context.CloseAsync();
    }

    public virtual async Task DisposeAsync()
    {
        foreach (var context in _traces.Keys.ToList())
        {
            await CloseAsync(context);
        }

        await _browser.DisposeAsync();
        _playwright.Dispose();
    }
}
