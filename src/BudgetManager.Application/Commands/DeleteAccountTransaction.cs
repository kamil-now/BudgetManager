using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record DeleteAccountTransactionCommand(Guid AccountId, Guid Id) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Account>(AccountId), Resource.Of<AccountTransaction>(Id)];
}

public sealed class DeleteAccountTransactionHandler(IRepository repository) : IRequestHandler<DeleteAccountTransactionCommand>
{
    public async Task Handle(DeleteAccountTransactionCommand command, CancellationToken cancellationToken)
        => await repository.DeleteAccountTransactionAsync(command, cancellationToken);
}
