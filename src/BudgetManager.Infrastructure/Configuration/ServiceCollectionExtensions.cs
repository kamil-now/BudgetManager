using System.Text;
using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Interfaces;
using BudgetManager.Infrastructure.Auth.Interfaces;
using BudgetManager.Infrastructure.Auth.Models;
using BudgetManager.Infrastructure.Auth.Services;
using BudgetManager.Infrastructure.Events;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Readers;
using BudgetManager.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace BudgetManager.Infrastructure.Configuration;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection UseBudgetManagerAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.Configure<RegistrationSettings>(configuration.GetSection(RegistrationSettings.SectionName));
        services.AddSingleton<IRegistrationAllowlist, FileRegistrationAllowlist>();
        var jwtSection = configuration.GetSection("JwtTokenSettings");
        if (!jwtSection.Exists())
            throw new InvalidOperationException("JwtTokenSettings configuration section is missing");

        services.Configure<JwtTokenSettings>(jwtSection);

        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

        services.AddAuthentication("Bearer")
            .AddJwtBearer("Bearer", options =>
            {
                var jwtSettings = jwtSection.Get<JwtTokenSettings>()
                      ?? throw new InvalidOperationException("JwtTokenSettings configuration is invalid");
                if (jwtSettings.Secret == string.Empty)
                {
                    throw new InvalidOperationException("JwtTokenSettings.Secret cannot be empty");
                }
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidAudience = jwtSettings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
                    ClockSkew = TimeSpan.Zero
                };
            });
        services.AddAuthorization();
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

        return services;
    }
}
