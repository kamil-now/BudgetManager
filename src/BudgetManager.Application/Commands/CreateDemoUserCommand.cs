using BudgetManager.Application.Models;
using BudgetManager.Application.Security;

namespace BudgetManager.Application.Commands;

public record CreateDemoUserCommand : IRequest<SessionDTO>, IAnonymousRequest;
