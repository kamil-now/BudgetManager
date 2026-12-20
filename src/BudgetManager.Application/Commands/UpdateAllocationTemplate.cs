using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Commands;

public record UpdateAllocationTemplateCommand(
  Guid Id,
  string Name,
  IEnumerable<AllocationStepDTO> Steps
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<AllocationTemplate>(Id)];
}

public sealed class UpdateAllocationTemplateHandler(IRepository repository) : IRequestHandler<UpdateAllocationTemplateCommand>
{
    public async Task Handle(UpdateAllocationTemplateCommand command, CancellationToken cancellationToken)
    {
        command.Name.EnsureNotEmpty("Allocation template name").EnsureNotLongerThan(Constants.MaxNameLength, "Allocation template name");
        command.Steps.EnsureValidAllocationSteps();

        await repository.UpdateAllocationTemplateAsync(command, cancellationToken);
    }
}
