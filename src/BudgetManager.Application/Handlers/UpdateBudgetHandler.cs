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
        if (removed.Length > 0)
        {
            await store.DeleteFundsAsync(budget.LedgerId, removed, cancellationToken);
        }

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
}
