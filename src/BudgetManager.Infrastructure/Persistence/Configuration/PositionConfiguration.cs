using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BudgetManager.Infrastructure.Persistence.Configuration;

public class PositionConfiguration : IEntityTypeConfiguration<Position>
{
    private const int PercentPrecision = 5;

    public void Configure(EntityTypeBuilder<Position> builder)
    {
        builder.ToTable("Positions");

        builder.ConfigureEntity();

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(Constants.MaxNameLength);

        builder.OwnsOne(x => x.OpeningValue, money =>
        {
            money.Property(m => m.Amount)
               .HasColumnName("OpeningAmount")
               .HasPrecision(Constants.MoneyPrecision, Constants.MoneyDecimalPlaces)
               .IsRequired();
            money.Property(m => m.Currency)
               .HasColumnName("Currency")
               .HasMaxLength(Constants.CurrencyCodeLength)
               .IsRequired();
        });

        builder.Property(x => x.LastValue)
            .HasPrecision(Constants.MoneyPrecision, Constants.MoneyDecimalPlaces);

        builder.Property(x => x.TaxPercent)
            .HasPrecision(PercentPrecision, Constants.PercentDecimalPlaces);

        builder.HasOne(x => x.Account)
            .WithMany(x => x.Positions)
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Fund)
            .WithMany(x => x.Positions)
            .HasForeignKey(x => x.FundId)
            .OnDelete(DeleteBehavior.Cascade);

        // SetNull: a cascade that deletes the transaction must not be blocked by its position
        builder.HasOne(x => x.Result)
            .WithOne(x => x.Position)
            .HasForeignKey<Position>(x => x.ResultId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
