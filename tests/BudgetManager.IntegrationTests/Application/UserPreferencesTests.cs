using System.Text.Json;
using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using BudgetManager.Application.Validators;
using BudgetManager.Domain;
using Shouldly;
using Xunit.Abstractions;

namespace BudgetManager.IntegrationTests.Application;

public class UserPreferencesTests(ITestOutputHelper testOutputHelper, ApplicationFixture fixture) : BaseTest(testOutputHelper, fixture)
{
    private static readonly UpdateUserPreferencesCommand ValidCommand = ToCommand(UserPreferencesTestData.Valid);

    [Fact]
    public async Task GetUserPreferences_WhenNothingWasSet_ShouldReturnDefaults()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        var result = await Mediator.Send(new GetUserPreferencesQuery());

        // Assert
        result.ShouldSatisfyAllConditions(
            x => x.Theme.ShouldBe("system"),
            x => x.DateFormat.ShouldBe("yyyy-MM-dd"),
            x => x.DefaultCurrency.ShouldBe("EUR"),
            x => x.FavoriteCurrencies.ShouldBe(["EUR", "USD", "PLN"]),
            x => x.Language.ShouldBe("en"),
            x => x.Dashboards.ShouldBeEmpty());
    }

    [Fact]
    public async Task UpdateUserPreferences_WhenCommandIsValid_ShouldStoreThem()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(ValidCommand);

        // Assert
        var result = await Mediator.Send(new GetUserPreferencesQuery());
        result.ShouldSatisfyAllConditions(
            x => x.Theme.ShouldBe("dark"),
            x => x.DateFormat.ShouldBe("dd.MM.yyyy"),
            x => x.DefaultCurrency.ShouldBe("PLN"),
            x => x.FavoriteCurrencies.ShouldBe(["PLN", "EUR"]),
            x => x.Language.ShouldBe("pl"));
    }

    [Fact]
    public async Task UpdateUserPreferences_WhenFavoriteCurrenciesAreEmpty_ShouldStoreNone()
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(ValidCommand with { FavoriteCurrencies = [] });

        // Assert
        (await Mediator.Send(new GetUserPreferencesQuery())).FavoriteCurrencies.ShouldBeEmpty();
    }

    [Fact]
    public async Task UpdateUserPreferences_WhenBudgetHasLayout_ShouldKeepIt()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var budget = await SeedBudgetAsync();
        await Mediator.Send(new UpdateDashboardCommand(budget.Id, UserPreferencesTestData.ThreeColumns));

        // Act
        await Mediator.Send(ValidCommand);

        // Assert
        var dashboards = (await Mediator.Send(new GetUserPreferencesQuery())).Dashboards;
        JsonSerializer.Serialize(dashboards[budget.Id]).ShouldBe(JsonSerializer.Serialize(UserPreferencesTestData.ThreeColumns));
    }

    [Fact]
    public async Task UpdateUserPreferences_ShouldNotChangeOtherUsersPreferences()
    {
        // Arrange
        await MockAuthenticatedUserAsync();
        var otherUser = MockCurrentUserService.MockUserId;
        await MockAuthenticatedUserAsync();

        // Act
        await Mediator.Send(ValidCommand);

        // Assert
        MockCurrentUserService.MockUserId = otherUser;
        (await Mediator.Send(new GetUserPreferencesQuery())).Theme.ShouldBe("system");
    }

    [Theory]
    [ClassData(typeof(UserPreferencesTestData.Invalid))]
    public async Task UpdateUserPreferences_WhenPreferencesAreInvalid_ShouldThrowValidationException(UserPreferencesDTO preferences, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<ValidationException>(() => Mediator.Send(ToCommand(preferences)));
        ex.Message.ShouldBe(expectedError);
    }

    [Theory]
    [ClassData(typeof(UserPreferencesTestData.BreakingRules))]
    public async Task UpdateUserPreferences_WhenPreferencesBreakRules_ShouldThrowDomainException(UserPreferencesDTO preferences, string expectedError)
    {
        // Arrange
        await MockAuthenticatedUserAsync();

        // Act & Assert
        var ex = await Should.ThrowAsync<DomainException>(() => Mediator.Send(ToCommand(preferences)));
        ex.Message.ShouldBe(expectedError);
    }

    private static UpdateUserPreferencesCommand ToCommand(UserPreferencesDTO preferences) => new(
        preferences.Theme,
        preferences.DateFormat,
        preferences.DefaultCurrency,
        preferences.FavoriteCurrencies,
        preferences.Language);
}
