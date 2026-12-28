using BudgetManager.Application.Models;

namespace BudgetManager.Application.Interfaces;

public interface IPresets
{
    Task<BudgetDefaultsDTO> ReadBudgetDefaultsAsync(string language, CancellationToken cancellationToken);

    Task<DemoUsersPreset> ReadDemoUsersAsync(string language, CancellationToken cancellationToken);
}
