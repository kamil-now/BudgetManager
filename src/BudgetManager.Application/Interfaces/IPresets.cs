using BudgetManager.Application.Models;

namespace BudgetManager.Application.Interfaces;

public interface IPresets
{
    Task<LedgerDefaultsDTO> ReadLedgerDefaultsAsync(string language, CancellationToken cancellationToken);
}
