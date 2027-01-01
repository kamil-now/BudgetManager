using System.Text.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using BudgetManager.Domain.Models;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UpdateDashboardTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly DashboardLayout OneColumn = new([new(100, [new("accounts", 30), new("funds", 30), new("transactions", 40)])]);

    private static readonly DashboardColumn[] FirstTwoColumns = [UserPreferencesTestData.ThreeColumns.Columns[0], UserPreferencesTestData.ThreeColumns.Columns[1]];

    private const string PanelsError = "Dashboard must show each of the panels accounts, funds, transactions once.";

    /// <summary>
    /// Refused by the validators with a ValidationException.
    /// </summary>
    public sealed class Invalid : TheoryData<DashboardLayout, string>
    {
        public Invalid()
        {
            Add(null!, "Dashboard cannot be empty.");
            Add(new([.. FirstTwoColumns, new(20, null!)]), "Dashboard column must have panels.");
        }
    }

    /// <summary>
    /// Refused by <see cref="UserPreferences"/> with a DomainException.
    /// </summary>
    public sealed class BreakingRules : TheoryData<DashboardLayout, string>
    {
        public BreakingRules()
        {
            Add(new([]), "Dashboard must have between 1 and 3 columns.");
            Add(new([.. UserPreferencesTestData.ThreeColumns.Columns, new(10, [new("accounts", 100)])]), "Dashboard must have between 1 and 3 columns.");
            Add(new([.. FirstTwoColumns, new(20, [])]), PanelsError);
            Add(new([.. FirstTwoColumns, new(20, [new("funds", 100)])]), PanelsError);
            Add(new([.. FirstTwoColumns, new(20, [new("goals", 100)])]), PanelsError);
            Add(new([.. FirstTwoColumns, new(20, [new("accounts", 50), new("accounts", 50)])]), PanelsError);
            Add(new([.. FirstTwoColumns, new(25, [new("accounts", 100)])]), "Dashboard column widths must each be at least 10 and add up to 100.");
            Add(new([new(91, [new("transactions", 100)]), new(9, [new("accounts", 50), new("funds", 50)])]), "Dashboard column widths must each be at least 10 and add up to 100.");
            Add(new([new(100, [new("transactions", 50), new("accounts", 45), new("funds", 4)])]), "Dashboard panel heights must each be at least 10 and add up to 100.");
        }
    }

    [Fact]
    public async Task UpdateDashboard_WhenUserHasTwoBudgets_ShouldChangeOnlyTheGivenOne()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var changed = await SeedBudgetAsync();
        var other = await SeedBudgetAsync();
        await Mediator.Send(new UpdateDashboardCommand(changed.Id, OneColumn));
        await Mediator.Send(new UpdateDashboardCommand(other.Id, OneColumn));

        // Act
        await Mediator.Send(new UpdateDashboardCommand(changed.Id, UserPreferencesTestData.ThreeColumns));

        // Assert
        var dashboards = (await Mediator.Send(new GetUserPreferencesQuery())).Dashboards;
        JsonSerializer.Serialize(dashboards[changed.Id]).ShouldBe(JsonSerializer.Serialize(UserPreferencesTestData.ThreeColumns));
        JsonSerializer.Serialize(dashboards[other.Id]).ShouldBe(JsonSerializer.Serialize(OneColumn));
    }

    [Fact]
    public async Task UpdateDashboard_WhenBudgetIsClosed_ShouldStoreLayout()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var (closed, _) = await SeedClosedBudgetAsync();

        // Act
        await Mediator.Send(new UpdateDashboardCommand(closed, OneColumn));

        // Assert
        var dashboards = (await Mediator.Send(new GetUserPreferencesQuery())).Dashboards;
        JsonSerializer.Serialize(dashboards[closed]).ShouldBe(JsonSerializer.Serialize(OneColumn));
    }

    [Fact]
    public async Task UpdateDashboard_WhenBudgetBelongsToAnotherUser_ShouldThrowAuthorizationException()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await MockAuthenticatedUserAsync();

        // Act & Assert
        await Should.ThrowAsync<AuthorizationException>(() => Mediator.Send(new UpdateDashboardCommand(budget.Id, OneColumn)));
    }

    [Theory]
    [ClassData(typeof(Invalid))]
    public async Task UpdateDashboard_WhenLayoutIsInvalid_ShouldThrowValidationException(DashboardLayout dashboard, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(new UpdateDashboardCommand(budget.Id, dashboard)));
        ex.Message.ShouldBe(expectedError);
    }

    [Theory]
    [ClassData(typeof(BreakingRules))]
    public async Task UpdateDashboard_WhenLayoutBreaksRules_ShouldThrowDomainException(DashboardLayout dashboard, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(new UpdateDashboardCommand(budget.Id, dashboard)));
        ex.Message.ShouldBe(expectedError);
    }
}
