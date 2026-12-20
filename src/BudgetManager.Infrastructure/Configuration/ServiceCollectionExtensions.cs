using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Infrastructure.Auth.Models;
using BudgetManager.Infrastructure.Auth.Services;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Readers;
using BudgetManager.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BudgetManager.Infrastructure.Configuration;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection UseBudgetManagerAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.Configure<RegistrationSettings>(configuration.GetSection(RegistrationSettings.SectionName));
        services.AddSingleton<IRegistrationAllowlist, FileRegistrationAllowlist>();
        var sessionSection = configuration.GetSection(SessionSettings.SectionName);
        if (sessionSection.Get<SessionSettings>() is not { LifetimeDays: > 0 })
            throw new InvalidOperationException($"{SessionSettings.SectionName}:LifetimeDays must be set to a positive number of days");

        services.Configure<SessionSettings>(sessionSection);
        services.AddSingleton<ISessionTokenGenerator, SessionTokenGenerator>();
        return services;
    }

    public static IServiceCollection UsePostgreSQL(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(connectionString));
        services.UseStore();
        return services;
    }

    public static IServiceCollection UseStore(this IServiceCollection services)
    {
        services.AddScoped<IEntityStore, EntityStore>();

        services.AddScoped<ILedgerReader, LedgerReader>();
        services.AddScoped<ILedgerListReader, LedgerListReader>();
        services.AddScoped<ILedgerStatisticsReader, LedgerStatisticsReader>();
        services.AddScoped<ILedgerFeedReader, LedgerFeedReader>();
        services.AddScoped<IRepository, Repository>();
        services.AddScoped<IBudgetReader, BudgetReader>();
        services.AddScoped<IResourceOwnerReader, ResourceOwnerReader>();

        return services;
    }
}
