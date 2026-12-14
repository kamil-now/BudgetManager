namespace BudgetManager.E2E;

// Expects the app of tests/BudgetManager.E2E/compose.yaml to be running at Constants.BaseUrl.
public class BrowserFixture : IAsyncLifetime
{
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;

    public virtual async Task InitializeAsync()
    {
        SetDefaultExpectTimeout(Constants.ExpectTimeout);
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    public async Task<IPage> NewPageAsync(BrowserNewContextOptions options)
    {
        var context = await _browser.NewContextAsync(options);
        context.SetDefaultTimeout(Constants.ActionTimeout);
        context.SetDefaultNavigationTimeout(Constants.NavigationTimeout);
        return await context.NewPageAsync();
    }

    public virtual async Task DisposeAsync()
    {
        await _browser.DisposeAsync();
        _playwright.Dispose();
    }
}
