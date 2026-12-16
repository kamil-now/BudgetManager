namespace BudgetManager.E2E;

public abstract class PageFixture : BrowserFixture
{
    public IPage Page { get; private set; } = null!;

    protected virtual BrowserNewContextOptions Options => BrowserContexts.Desktop();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page = await NewPageAsync(Options, GetType().Name);
        await SetUpAsync(Page);
    }

    protected virtual Task SetUpAsync(IPage page) => Task.CompletedTask;
}
