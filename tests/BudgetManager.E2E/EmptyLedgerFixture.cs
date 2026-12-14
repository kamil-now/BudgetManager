namespace BudgetManager.E2E;

public class EmptyLedgerFixture : PageFixture
{
    protected override async Task SetUpAsync(IPage page) => await page.RegisterAndCreateLedgerAsync(zeroBalances: true);
}
