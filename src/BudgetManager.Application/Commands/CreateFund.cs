using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record CreateFundCommand(
  Guid BudgetId,
  string Name
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId)];
}

public sealed class CreateFundHandler(IRepository repository) : IRequestHandler<CreateFundCommand, Guid>
{
    public async Task<Guid> Handle(CreateFundCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Fund name").EnsureNotLongerThan(Constants.MaxNameLength, "Fund name");

        return await repository.CreateFundAsync(command, cancellationToken);
    }
}
