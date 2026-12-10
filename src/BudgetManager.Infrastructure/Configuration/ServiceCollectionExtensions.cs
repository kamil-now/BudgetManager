using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Infrastructure.Auth.Models;
using BudgetManager.Infrastructure.Auth.Services;
using BudgetManager.Infrastructure.Events;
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

    public static IServiceCollection UseDomainEvents<T>(this IServiceCollection services)
    {
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        var assembly = typeof(T).Assembly;
        var handlerTypes = assembly.GetTypes()
          .Where(t => !t.IsAbstract && !t.IsInterface)
          .Where(t =>
            t.GetInterfaces().Any(i =>
              i.IsGenericType &&
              (
                i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)
              )
            )
          );

        foreach (var handlerType in handlerTypes)
        {
            foreach (var handlerInterface in handlerType.GetInterfaces()
              .Where(i => i.IsGenericType &&
                (
                  i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)
                )
              ))
            {
                services.AddScoped(handlerInterface, handlerType);
            }
        }

        return services;
    }

    public static IServiceCollection UseStore(this IServiceCollection services)
    {
        services.AddScoped<IEntityStore, EntityStore>();

        services.AddScoped<ILedgerReader, LedgerReader>();
        services.AddScoped<ILedgerListReader, LedgerListReader>();
        services.AddScoped<ILedgerStatisticsReader, LedgerStatisticsReader>();
        services.AddScoped<ILedgerFeedReader, LedgerFeedReader>();
        services.AddScoped<IAccountReader, AccountReader>();
        services.AddScoped<IBudgetReader, BudgetReader>();
        services.AddScoped<IAccountTransactionReader, AccountTransactionReader>();
        services.AddScoped<IAccountTransferReader, AccountTransferReader>();
        services.AddScoped<IAllocationTemplateReader, AllocationTemplateReader>();
        services.AddScoped<ILedgerAllocationTemplateReader, LedgerAllocationTemplateReader>();
        services.AddScoped<IFundLabelReader, FundLabelReader>();
        services.AddScoped<IUnallocatedReader, UnallocatedReader>();
        services.AddScoped<IUserPreferencesReader, UserPreferencesReader>();
        services.AddScoped<IResourceOwnerReader, ResourceOwnerReader>();
        services.AddScoped<ISessionReader, SessionReader>();
        services.AddScoped<ICurrentUserReader, CurrentUserReader>();
        services.AddScoped<IExpiredDemoUserReader, ExpiredDemoUserReader>();

        return services;
    }
}
