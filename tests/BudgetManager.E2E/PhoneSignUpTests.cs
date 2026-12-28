namespace BudgetManager.E2E;

public class PhoneSignUpTests(PhoneSignUpTests.PhoneFixture fixture) : IClassFixture<PhoneSignUpTests.PhoneFixture>
{
    public class PhoneFixture : PageFixture
    {
        protected override BrowserNewContextOptions Options => BrowserContexts.Phone();
    }

    private IPage Page => fixture.Page;
    private ILocator Continue => Page.GetByRole(AriaRole.Button, new() { Name = "Continue" });

    [Fact]
    public async Task Register_WhenOnPhone_ShouldNotScrollSideways()
    {
        // Arrange
        await Page.GotoAsync("/register");
        await Page.ExpectNoHorizontalScrollAsync();
        await Page.Locator("#name").FillAsync("Phone Tester");
        await Page.Locator("#email").FillAsync(TestData.UniqueEmail("phone"));
        await Page.Locator("#password").FillAsync(Constants.Password);
        await Page.Locator("#confirmPassword").FillAsync(Constants.Password);
        await Page.ExpectNoHorizontalScrollAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Your preferences" })).ToBeVisibleAsync();
        await Page.GetByLabel("Default currency", new() { Exact = true }).SelectOptionAsync("EUR");
        await Page.GetByLabel("Date format", new() { Exact = true }).SelectOptionAsync("yyyy-MM-dd");
        await Page.ExpectNoHorizontalScrollAsync();

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();

        // Assert
        await Page.WaitForURLAsync("**/new-budget");
    }

    [Fact]
    public async Task NewBudgetWizard_WhenOnPhone_ShouldNotScrollSideways()
    {
        // Arrange
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Create your budget" })).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Set up your funds" })).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add fund" }).ClickAsync();
        await Page.GetByLabel("Fund name").Last.FillAsync("Emergency");
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Add your accounts" })).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
        await Page.FillDefaultBalancesAsync();
        await Continue.ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Allocate your balances" })).ToBeVisibleAsync();
        await Page.ExpectNoHorizontalScrollAsync();
        await Page.AllocateDefaultBalancesAsync();

        // Act
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create budget" }).ClickAsync();

        // Assert
        await Page.WaitForURLAsync("**/dashboard");
    }
}
