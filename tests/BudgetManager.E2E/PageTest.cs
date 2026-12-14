namespace BudgetManager.E2E;

public abstract class PageTest(BrowserFixture browser) : IClassFixture<BrowserFixture>, IAsyncLifetime
{
    protected BrowserFixture Browser => browser;
    protected IPage Page { get; private set; } = null!;

    public async Task InitializeAsync() => Page = await browser.NewPageAsync(BrowserContexts.Desktop());

    public Task DisposeAsync() => Page.Context.CloseAsync();
}
