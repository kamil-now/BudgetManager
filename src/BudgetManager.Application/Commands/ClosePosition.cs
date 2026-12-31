using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record ClosePositionCommand(
  Guid Id,
  DateTimeOffset ClosedOn,
  decimal Value
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Position>(Id)];
}

public sealed class ClosePositionHandler(IRepository repository) : IRequestHandler<ClosePositionCommand>
{
    public async Task Handle(ClosePositionCommand command, CancellationToken cancellationToken)
    {
        command.Value.EnsureValidAmount("Investment value");

        await repository.ClosePositionAsync(command, cancellationToken);
    }
}
