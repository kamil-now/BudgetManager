using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Services;
using BudgetManager.Application.Validators;

namespace BudgetManager.Application.Handlers;

public sealed class GetCurrentUserHandler(ICurrentUserService currentUser, ICurrentUserReader userReader)
    : IRequestHandler<GetCurrentUserQuery, CurrentUserDTO>
{
    public async Task<CurrentUserDTO> Handle(GetCurrentUserQuery query, CancellationToken cancellationToken)
        => await userReader.ReadAsync(currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException("User not found.");
}
