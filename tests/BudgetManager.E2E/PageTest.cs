namespace BudgetManager.E2E;

public abstract class PageTest(BrowserFixture browser) : IClassFixture<BrowserFixture>, IAsyncLifetime
{
    protected BrowserFixture Browser => browser;
    protected IPage Page { get; private set; } = null!;

    public async Task InitializeAsync() => Page = await browser.NewPageAsync(BrowserContexts.Desktop(), GetType().Name);

    public Task DisposeAsync() => browser.CloseAsync(Page.Context);
}
