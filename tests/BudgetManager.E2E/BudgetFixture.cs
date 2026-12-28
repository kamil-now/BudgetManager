namespace BudgetManager.E2E;

public class BudgetFixture : PageFixture
{
    protected override async Task SetUpAsync(IPage page) => await page.RegisterAndCreateBudgetAsync();
}
