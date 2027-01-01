using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;

namespace BudgetManager.Application.Commands;

public record UpdateDashboardCommand(
  Guid BudgetId,
  DashboardLayout Dashboard
) : IRequest, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(BudgetId)];
}

public sealed class UpdateDashboardHandler(IRepository repository) : IRequestHandler<UpdateDashboardCommand>
{
    public async Task Handle(UpdateDashboardCommand command, CancellationToken cancellationToken)
    {
        command.Dashboard.EnsureValidDashboard();

        await repository.UpdateDashboardAsync(command, cancellationToken);
    }
}
