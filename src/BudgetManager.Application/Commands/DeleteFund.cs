using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record DeleteFundCommand(Guid Id) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Fund>(Id)];
}

public sealed class DeleteFundHandler(IRepository repository) : IRequestHandler<DeleteFundCommand>
{
    public async Task Handle(DeleteFundCommand command, CancellationToken cancellationToken)
        => await repository.DeleteFundAsync(command, cancellationToken);
}
