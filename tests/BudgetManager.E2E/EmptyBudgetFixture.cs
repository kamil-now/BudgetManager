namespace BudgetManager.E2E;

public class EmptyBudgetFixture : PageFixture
{
    protected override async Task SetUpAsync(IPage page) => await page.RegisterAndCreateBudgetAsync(zeroBalances: true);
}
