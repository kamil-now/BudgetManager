using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;
using BudgetManager.Application.Validators;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Application.Queries;

public record GetBudgetQuery(Guid Id) : IRequest<BudgetDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [Resource.Of<Budget>(Id)];
}

public sealed class GetBudgetHandler(IBudgetReader budgetReader) : IRequestHandler<GetBudgetQuery, BudgetDTO>
{
    public async Task<BudgetDTO> Handle(GetBudgetQuery query, CancellationToken cancellationToken)
        => await budgetReader.ReadAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException($"Budget {query.Id} not found.");
}
