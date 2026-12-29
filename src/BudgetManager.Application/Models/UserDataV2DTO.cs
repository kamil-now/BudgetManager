using static BudgetManager.Application.Models.UserDataDTO;

namespace BudgetManager.Application.Models;

public sealed record UserDataV2DTO(PreferencesData Preferences, IReadOnlyList<UserDataV2DTO.BudgetData> Budgets)
{
    /// <summary>
    /// <paramref name="Id"/> is local to the file; <paramref name="Successor"/> is the id of the budget that continues this one.
    /// </summary>
    public sealed record BudgetData(
        int Id,
        int? Successor,
        string Name,
        IReadOnlyList<AccountData> Accounts,
        IReadOnlyList<FundData> Funds,
        IReadOnlyList<TransferData> Transfers,
        IReadOnlyList<ExchangeData> Exchanges,
        IReadOnlyList<InitialAllocationData> InitialAllocations,
        IReadOnlyList<AllocationData> Allocations,
        IReadOnlyList<AllocationTemplateData> AllocationTemplates);

    public static UserDataV2DTO From(UserDataDTO data) => new(
        data.Preferences,
        [.. data.Budgets.Select((x, index) => new BudgetData(
            index + 1,
            null,
            x.Name,
            x.Accounts,
            x.Funds,
            x.Transfers,
            x.Exchanges,
            x.InitialAllocations,
            x.Allocations,
            x.AllocationTemplates))]);
}
