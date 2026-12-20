using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdateIncomeCommand(
  Guid Id,
  Guid AccountId,
  Money Value,
  DateTimeOffset Date,
  string? Title,
  IEnumerable<AllocationStepDTO> Steps
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources =>
      [
        Resource.Of<Account>(AccountId),
        Resource.Of<AccountTransaction>(Id),
        .. AllocationStepDTO.ToResources(Steps),
      ];
}

public sealed class UpdateIncomeHandler(IRepository repository)
    : IRequestHandler<UpdateExpenseCommand>
{
    public async Task Handle(UpdateExpenseCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidMoney();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);
        command.Steps?.EnsureValidAllocationSteps();

        var transaction = await store.GetAsync<AccountTransaction>(command.Id, [x => x.Account, x => x.InTransfer, x => x.OutTransfer], cancellationToken);
        var account = await store.GetAsync<Account>(command.AccountId, cancellationToken);
        var fund = command.FundId is { } fundId ? await store.GetAsync<Fund>(fundId, [x => x.Budget], cancellationToken) : null;
        var existing = (await store.GetAsync<Allocation>(x => x.IncomeId == command.Id, [x => x.Transactions], cancellationToken)).SingleOrDefault();

        transaction.Update(account, command.Value, command.Date, command.Title, fund);

        if (command.Steps is null)
        {
            existing?.FollowIncome(transaction);
        }
        else
        {
            if (existing is not null)
            {
                await store.DeleteAsync<Allocation>(existing.Id, cancellationToken);
            }
            if (command.Steps.Any())
            {
                var funds = await store.GetAsync<Fund>(x => x.Budget.LedgerId == account.LedgerId, [x => x.Budget], cancellationToken);

                await store.CreateAsync(Allocation.CreateForIncome(transaction, command.Steps.Select(x => x.ToStep()), funds), cancellationToken);
            }
        }

        await store.SaveChangesAsync(cancellationToken);
    }
}
