namespace BudgetManager.E2E;

public record Item(Guid Id, string Name);

public record Budget(IReadOnlyList<Item> Accounts, IReadOnlyList<Item> Funds)
{
    public Guid AccountId(string name) => Accounts.Single(a => a.Name == name).Id;
    public Guid FundId(string name) => Funds.Single(f => f.Name == name).Id;
}
