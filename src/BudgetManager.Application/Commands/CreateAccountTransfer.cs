using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record CreateAccountTransferCommand(
  Guid AccountId,
  Guid TargetAccountId,
  Money Value,
  DateTimeOffset Date,
  string? Title
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Account>(AccountId), Resource.Of<Account>(TargetAccountId)];
}

public sealed class CreateAccountTransferHandler(IRepository repository) : IRequestHandler<CreateAccountTransferCommand, Guid>
{
    public async Task<Guid> Handle(CreateAccountTransferCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidMoney();
        command.Title?.EnsureNotLongerThan(Constants.MaxTitleLength);

        return await repository.CreateAccountTransferAsync(command, cancellationToken);
    }
}
