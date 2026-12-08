namespace BudgetManager.Application.Interfaces;

public interface ISessionTokenGenerator
{
    TimeSpan Lifetime { get; }
    string Generate();
    string Hash(string token);
}
