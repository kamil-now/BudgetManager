using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Queries;

public record GetUserDataQuery() : IRequest<UserDataFileDTO>, IRequiresAccess
{
    IEnumerable<Resource> IRequiresAccess.Resources => [];
}

public sealed class GetUserDataHandler(IRepository repository)
    : IRequestHandler<GetUserDataQuery, UserDataFileDTO>
{
    public async Task<UserDataFileDTO> Handle(GetUserDataQuery query, CancellationToken cancellationToken)
        => await repository.GetCurrentUserDataAsync(cancellationToken);
}
