using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace BudgetManager.E2E;

public static class PageExtensions
{
    private const string FetchScript = """
        async ({ method, path, body }) => {
          const readToken = () => {
            const cookie = document.cookie.split('; ').find((c) => c.startsWith('XSRF-TOKEN='));
            return cookie ? decodeURIComponent(cookie.slice('XSRF-TOKEN='.length)) : null;
          };
          if (readToken() === null) await fetch('/api/users/me');
          const response = await fetch(path, {
            method,
            headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': readToken() ?? '' },
            body: body ?? undefined,
          });
          if (!response.ok) throw new Error(`${method} ${path} answered ${response.status}`);
          return await response.text();
        }
        """;

    public static async Task<string> RegisterUserAsync(this IPage page, string? email = null)
    {
        email ??= TestData.UniqueEmail();
        await page.FillRegistrationAsync(email);
        await page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();

        // Step 2 suggests the preferences of the en-US browser; the tests expect EUR amounts and ISO dates.
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your preferences" })).ToBeVisibleAsync();
        await page.GetByLabel("Default currency", new() { Exact = true }).SelectOptionAsync("EUR");
        await page.GetByLabel("Date format", new() { Exact = true }).SelectOptionAsync("yyyy-MM-dd");
        await page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();
        await page.WaitForURLAsync("**/new-ledger");
        return email;
    }

    public static async Task FillRegistrationAsync(this IPage page, string email)
    {
        await page.GotoAsync("/register");
        await page.GetByLabel("Name", new() { Exact = true }).FillAsync("E2E Tester");
        await page.GetByLabel("Email", new() { Exact = true }).FillAsync(email);
        await page.GetByLabel("Password", new() { Exact = true }).FillAsync(Constants.Password);
        await page.GetByLabel("Confirm password", new() { Exact = true }).FillAsync(Constants.Password);
    }

    public static async Task CreateLedgerAsync(this IPage page, string? name = null, bool zeroBalances = false)
    {
        await page.GotoAsync("/new-ledger");
        await Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Create (your|a new) ledger$") })).ToBeVisibleAsync();
        if (name is not null)
        {
            await page.GetByLabel("Name", new() { Exact = true }).FillAsync(name);
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Set up your budgets" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Add your accounts" })).ToBeVisibleAsync();
        if (!zeroBalances)
        {
            await page.FillDefaultBalancesAsync();
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Allocate your balances" })).ToBeVisibleAsync();
        if (!zeroBalances)
        {
            await page.AllocateDefaultBalancesAsync();
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Create ledger" }).ClickAsync();
        await page.WaitForURLAsync("**/dashboard");
        await Expect(page.LedgerNav().Locator("[aria-current=\"true\"]")).ToContainTextAsync(name ?? "Default Ledger");
        await page.SeedDefaultTemplateAsync();
    }

    public static async Task<string> RegisterAndCreateLedgerAsync(this IPage page, bool zeroBalances = false)
    {
        var email = await page.RegisterUserAsync();
        await page.CreateLedgerAsync(zeroBalances: zeroBalances);
        return email;
    }

    // One balance for each account of presets/new-ledger.en.json.
    public static async Task FillDefaultBalancesAsync(this IPage page)
    {
        string[] balances = ["256", "2048", "4096"];
        for (var i = 0; i < balances.Length; i++)
        {
            await page.Locator($"#a-bal-{i}").FillAsync(balances[i]);
        }
    }

    // Splits the default 6,400.00 EUR of the wizard's allocate step between the funds of the main budget.
    public static async Task AllocateDefaultBalancesAsync(this IPage page)
    {
        (string Fund, int Amount)[] initial = [("Food", 600), ("Rent", 800), ("Utilities", 200), ("Entertainment", 960), ("Savings", 3840)];
        foreach (var (fund, amount) in initial)
        {
            await page.GetByLabel($"EUR: Main budget / {fund}", new() { Exact = true }).FillAsync(amount.ToString());
        }
    }

    public static async Task OpenNewAsync(this IPage page, string item)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "New", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = item, Exact = true }).ClickAsync();
    }

    // The new step goes before the remainder; until it renders, "Fund {line}" still names the remainder.
    public static async Task AddStepAsync(this ILocator dialog, int line)
    {
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Add step", Exact = true }).ClickAsync();
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = $"Remove line {line}", Exact = true })).ToBeVisibleAsync();
    }

    public static ILocator LedgerNav(this IPage page) => page.GetByRole(AriaRole.Navigation, new() { Name = "Ledgers" });

    public static Task<string> LedgerIdAsync(this IPage page) =>
        page.EvaluateAsync<string>($"() => localStorage.getItem('{Constants.LedgerIdKey}')");

    public static async Task<Ledger> GetLedgerAsync(this IPage page) =>
        await page.ApiAsync<Ledger>("GET", $"/api/ledgers/{await page.LedgerIdAsync()}");

    public static async Task<T> ApiAsync<T>(this IPage page, string method, string path, object? body = null) =>
        JsonSerializer.Deserialize<T>(await page.SendAsync(method, path, body), JsonSerializerOptions.Web)!;

    public static Task ApiAsync(this IPage page, string method, string path, object? body = null) =>
        page.SendAsync(method, path, body);

    public static async Task ExpectNoHorizontalScrollAsync(this IPage page)
    {
        var widths = await page.EvaluateAsync<int[]>(
            "() => [document.documentElement.scrollWidth, document.documentElement.clientWidth, document.body.scrollWidth]");
        var (scroll, client, body) = (widths[0], widths[1], widths[2]);

        scroll.ShouldBeLessThanOrEqualTo(client, $"document {scroll}px wider than {client}px");
        body.ShouldBeLessThanOrEqualTo(client);
    }

    public static async Task ExpectNothingPastTheEdgeAsync(this IPage page, ILocator root)
    {
        var offenders = await root.EvaluateAsync<string[]>("""
            (el) => {
              const edge = window.innerWidth + 1;
              return Array.from(el.querySelectorAll('*'))
                .filter((child) => {
                  const box = child.getBoundingClientRect();
                  return box.width > 1 && box.height > 1 && box.right > edge;
                })
                .slice(0, 5)
                .map((child) => `${child.tagName.toLowerCase()}.${child.className}`);
            }
            """);

        offenders.ShouldBeEmpty($"elements past the right edge of the {page.ViewportSize?.Width}px viewport");
    }

    private static Task<string> SendAsync(this IPage page, string method, string path, object? body) =>
        page.EvaluateAsync<string>(FetchScript, new
        {
            method,
            path,
            body = body is null ? null : JsonSerializer.Serialize(body, JsonSerializerOptions.Web),
        });

    public static Task AddExpenseAsync(this IPage page, Guid accountId, Guid fundId, decimal amount, string title, int daysAgo = 0) =>
        page.ApiAsync("POST", $"/api/accounts/{accountId}/transaction", new
        {
            accountId,
            fundId,
            value = new { amount = -amount, currency = "EUR" },
            date = TestData.Midnight(daysAgo),
            title,
        });

    public static Task AddIncomeAsync(this IPage page, Guid accountId, decimal amount, string title, object[] steps) =>
        page.ApiAsync("POST", $"/api/accounts/{accountId}/income", new
        {
            accountId,
            value = new { amount, currency = "EUR" },
            date = TestData.Midnight(),
            title,
            allocations = steps,
        });

    // The split every test expects: Rent 800, Utilities 200, Food 600, Entertainment 20%, Savings the rest.
    public static object[] DefaultSteps(this Budget budget)
    {
        const int Fixed = 0;
        const int Percent = 1;
        const int Remainder = 2;

        return
        [
            new { fundId = budget.FundId("Rent"), sequence = 0, type = Fixed, value = 800 },
            new { fundId = budget.FundId("Utilities"), sequence = 1, type = Fixed, value = 200 },
            new { fundId = budget.FundId("Food"), sequence = 2, type = Fixed, value = 600 },
            new { fundId = budget.FundId("Entertainment"), sequence = 3, type = Percent, value = 20 },
            new { fundId = budget.FundId("Savings"), sequence = 4, type = Remainder },
        ];
    }

    private static async Task SeedDefaultTemplateAsync(this IPage page)
    {
        var ledgerId = await page.LedgerIdAsync();
        var budget = (await page.GetLedgerAsync()).MainBudget;

        await page.ApiAsync("POST", $"/api/ledgers/{ledgerId}/allocationTemplates", new
        {
            ledgerId,
            name = "Default",
            steps = budget.DefaultSteps(),
        });
    }
}
