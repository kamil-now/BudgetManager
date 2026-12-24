using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record DeleteAccountTransferCommand(Guid AccountId, Guid Id) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Account>(AccountId), Resource.Of<AccountTransfer>(Id)];
}

public sealed class DeleteAccountTransferHandler(IRepository repository) : IRequestHandler<DeleteAccountTransferCommand>
{
    public async Task Handle(DeleteAccountTransferCommand command, CancellationToken cancellationToken)
        => await repository.DeleteAccountTransferAsync(command, cancellationToken);
}
