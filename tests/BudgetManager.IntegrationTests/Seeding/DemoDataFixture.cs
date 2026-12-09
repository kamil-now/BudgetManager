using BudgetManager.Application.Commands;
using BudgetManager.Application.Configuration;
using BudgetManager.Application.Interfaces;
using BudgetManager.Application.Services;
using BudgetManager.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Infrastructure.Auth.Models;
using BudgetManager.Infrastructure.Auth.Services;
using BudgetManager.Infrastructure.Configuration;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.IntegrationTests.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BudgetManager.IntegrationTests.Seeding;

public class DemoDataFixture : IAsyncLifetime
{
    public ServiceProvider Services { get; private set; } = null!;

    public Guid UserId { get; private set; }

    public async Task InitializeAsync()
    {
        var connectionString = TestDatabase.CreateMigratedDatabase();
        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton<MockCurrentUserService>();
        services.AddSingleton<ICurrentUserService>(s => s.GetRequiredService<MockCurrentUserService>());
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddOptions();
        services.AddSingleton<IRegistrationAllowlist, FileRegistrationAllowlist>();
        services.AddSingleton<ISessionTokenGenerator>(new SessionTokenGenerator(Options.Create(new SessionSettings(30))));
        services.UseStore();
        services.UseMediator();
        Services = services.BuildServiceProvider();

        await using var scope = Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IEntityStore>();
        var user = await store.CreateAsync(new User
        {
            Name = "Test User",
            Email = $"test{Guid.NewGuid()}@email.com",
            HashedPassword = "Test Hashed Password"
        });
        await store.SaveChangesAsync();
        UserId = user.Id;

        Services.GetRequiredService<MockCurrentUserService>().MockUserId = UserId.ToString();
        await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new CreateDemoDataCommand());
    }

    public async Task DisposeAsync() => await Services.DisposeAsync();
}
