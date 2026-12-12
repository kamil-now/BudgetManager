using BudgetManager.Application.Commands;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class UpdateBudgetHandler(IEntityStore store) : IRequestHandler<UpdateBudgetCommand>
{
    public async Task Handle(UpdateBudgetCommand command, CancellationToken cancellationToken)
    {
        command.Id.EnsureNotEmpty();
        command.Name.EnsureNotEmpty("Budget name").EnsureNotLongerThan(Constants.MaxNameLength, "Budget name");
        var funds = command.Funds.EnsureValidFunds();

        var budget = await store.GetAsync<Budget>(command.Id, [x => x.Funds], cancellationToken);

        var existing = budget.Funds.ToDictionary(x => x.Id);
        if (funds.FirstOrDefault(x => x.Id is { } id && !existing.ContainsKey(id)) is { } unknown)
        {
            throw new ValidationException($"Fund {unknown.Id} is not a fund of budget {budget.Id}.");
        }

        if (await store.ExistsAsync<Budget>(
            x => x.LedgerId == budget.LedgerId && x.Name == command.Name && x.Id != command.Id,
            cancellationToken))
        {
            throw new ConflictException($"Budget with name {command.Name} already exists in ledger {budget.LedgerId}.");
        }

        budget.Name = command.Name;

        var archivedBefore = existing.Values.Where(x => x.IsArchived).OrderBy(x => x.Sequence).ToArray();
        var kept = funds.Where(x => x.Id is not null).Select(x => x.Id!.Value).ToHashSet();
        var removed = existing.Values.Where(x => !kept.Contains(x.Id) && !x.IsArchived).Select(x => x.Id).ToArray();
        await RemoveFundsAsync(budget, removed, cancellationToken);

        var listed = new List<Fund>();
        foreach (var fund in funds)
        {
            if (fund.Id is { } id)
            {
                existing[id].Name = fund.Name;
                existing[id].IsArchived = fund.IsArchived;
                listed.Add(existing[id]);
            }
            else
            {
                // the id is set at construction, so a fund found only through Funds would be taken for an existing row
                var added = budget.AddFund(fund.Name);
                added.IsArchived = fund.IsArchived;
                await store.CreateAsync(added, cancellationToken);
                listed.Add(added);
            }
        }

        Fund[] order = [
            .. listed.Where(x => !x.IsArchived),
            .. archivedBefore.Where(x => x.IsArchived),
            .. listed.Where(x => x.IsArchived && !archivedBefore.Contains(x))];
        for (var i = 0; i < order.Length; i++)
        {
            order[i].Sequence = i;
        }

        await store.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Deletes the funds with their rows, which deallocates what they hold, then the allocations that had rows only in
    /// those funds. A fund that a template step uses cannot be deleted.
    /// </summary>
    private async Task RemoveFundsAsync(Budget budget, Guid[] fundIds, CancellationToken cancellationToken)
    {
        if (fundIds.Length == 0)
        {
            return;
        }

        if (await store.ExistsAsync<AllocationTemplateLine>(x => fundIds.Contains(x.FundId), cancellationToken))
        {
            throw new ValidationException("A fund used by an allocation template cannot be removed, archive it instead.");
        }

        var allocations = await store.GetAsync<Allocation>(
            x => x.LedgerId == budget.LedgerId
                && x.Transactions.Any(t => fundIds.Contains(t.FundId))
                && x.Transactions.All(t => fundIds.Contains(t.FundId)),
            cancellationToken);
        foreach (var allocation in allocations)
        {
            await store.DeleteAsync<Allocation>(allocation.Id, cancellationToken);
        }

        foreach (var fundId in fundIds)
        {
            await store.DeleteAsync<Fund>(fundId, cancellationToken);
        }
    }
}
