using BudgetManager.Application.Interfaces;
using BudgetManager.Infrastructure.Auth.Models;
using BudgetManager.Infrastructure.Auth.Services;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Presets;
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

    public static IServiceCollection UsePresets(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PresetsSettings>(configuration.GetSection(PresetsSettings.SectionName));
        services.AddSingleton<IPresets, JsonPresets>();
        return services;
    }

    public static IServiceCollection UsePostgreSQL(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IRepository, Repository>();
        return services;
    }
}
