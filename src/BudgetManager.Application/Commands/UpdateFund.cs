using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record UpdateFundCommand(
  Guid Id,
  string Name,
  bool IsArchived = false
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Fund>(Id)];
}

public sealed class UpdateFundHandler(IRepository repository) : IRequestHandler<UpdateFundCommand>
{
    public async Task Handle(UpdateFundCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Fund name").EnsureNotLongerThan(Constants.MaxNameLength, "Fund name");

        await repository.UpdateFundAsync(command, cancellationToken);
    }
}
