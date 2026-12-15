using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;

namespace BudgetManager.Application.Handlers;

public sealed class MoveFundHandler(IEntityStore store) : IRequestHandler<MoveFundCommand>
{
    public async Task Handle(MoveFundCommand command, CancellationToken cancellationToken)
    {
        command.FundId.EnsureNotEmpty("Fund");
        command.BudgetId.EnsureNotEmpty("Budget");

        var fund = await store.GetAsync<Fund>(command.FundId, [x => x.Budget.Funds], cancellationToken);
        if (fund.IsArchived)
        {
            throw new ValidationException("An archived fund cannot be moved.");
        }

        var source = fund.Budget;
        var target = source.Id == command.BudgetId ? source : await store.GetAsync<Budget>(command.BudgetId, [x => x.Funds], cancellationToken);
        var active = target.Funds.Where(x => !x.IsArchived && x.Id != fund.Id).OrderBy(x => x.Sequence).ToList();
        if (command.Sequence < 0 || command.Sequence > active.Count)
        {
            throw new ValidationException($"The sequence must be between 0 and {active.Count}.");
        }

        if (source != target)
        {
            if (target.LedgerId != source.LedgerId)
            {
                throw new ValidationException("A fund can only move to a budget of the same ledger.");
            }
            if (source.Funds.Count == 1)
            {
                throw new ValidationException("A budget must keep at least one fund.");
            }
            active.Append(fund).Select(x => new CreateFundDTO(x.Name)).EnsureValidFunds();

            fund.BudgetId = target.Id;
            Renumber(source.Funds.Where(x => x.Id != fund.Id).OrderBy(x => x.Sequence));
        }

        active.Insert(command.Sequence, fund);
        Renumber([.. active, .. target.Funds.Where(x => x.IsArchived).OrderBy(x => x.Sequence)]);

        await store.SaveChangesAsync(cancellationToken);
    }

    private static void Renumber(IEnumerable<Fund> funds)
    {
        var sequence = 0;
        foreach (var fund in funds)
        {
            fund.Sequence = sequence++;
        }
    }
}
