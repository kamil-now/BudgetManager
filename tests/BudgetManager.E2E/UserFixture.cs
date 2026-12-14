namespace BudgetManager.E2E;

public class UserFixture : PageFixture
{
    protected override async Task SetUpAsync(IPage page) => await page.RegisterUserAsync();
}
