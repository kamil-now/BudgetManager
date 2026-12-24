using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record CreateAllocationTemplateCommand(
  Guid LedgerId,
  string Name,
  IEnumerable<AllocationStepDTO> Steps
) : IRequest<Guid>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Ledger>(LedgerId)];
}

public sealed class CreateAllocationTemplateHandler(IRepository repository) : IRequestHandler<CreateAllocationTemplateCommand, Guid>
{
    public async Task<Guid> Handle(CreateAllocationTemplateCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Allocation template name").EnsureNotLongerThan(Constants.MaxNameLength, "Allocation template name");
        command.Steps.EnsureValidAllocationSteps();

        return await repository.CreateAllocationTemplateAsync(command, cancellationToken);
    }
}
