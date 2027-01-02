using BudgetManager.Domain.Models;
using Shouldly;

namespace BudgetManager.UnitTests.Domain;

public class DashboardLayoutTests
{
    [Fact]
    public void CopyDashboard_WhenFirstColumnIsEmptied_ShouldGiveItsWidthToTheNext()
    {
        // Arrange
        var preferences = new UserPreferences();
        var (from, to) = (Guid.NewGuid(), Guid.NewGuid());
        preferences.SetDashboard(from, new(
        [
            new(30, [new("investments", 100, Guid.NewGuid())]),
            new(70, [new("accounts", 30), new("funds", 30), new("transactions", 40)])
        ]));

        // Act
        preferences.CopyDashboard(from, to, new Dictionary<Guid, Guid>());

        // Assert
        preferences.Dashboards[to].Columns.Single().Width.ShouldBe(100);
    }
}
