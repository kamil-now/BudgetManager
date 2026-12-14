namespace BudgetManager.E2E;

public record Item(Guid Id, string Name);

public record Budget(Guid Id, string Name, IReadOnlyList<Item> Funds)
{
    public Guid FundId(string name) => Funds.Single(f => f.Name == name).Id;
}

public record Ledger(IReadOnlyList<Item> Accounts, IReadOnlyList<Budget> Budgets)
{
    public Guid AccountId(string name) => Accounts.Single(a => a.Name == name).Id;
    public Budget MainBudget => Budgets.Single(b => b.Name == "Main budget");
}
