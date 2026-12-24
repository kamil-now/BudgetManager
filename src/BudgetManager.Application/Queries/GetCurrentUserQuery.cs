using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetCurrentUserQuery() : IRequest<CurrentUserDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetCurrentUserHandler(IRepository repository)
    : IRequestHandler<GetCurrentUserQuery, CurrentUserDTO>
{
    public async Task<CurrentUserDTO> Handle(GetCurrentUserQuery query, CancellationToken cancellationToken)
        => await repository.GetCurrentUserAsync(cancellationToken);
}
