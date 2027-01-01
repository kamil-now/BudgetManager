using System.Text.Json;
using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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

        builder.Property(x => x.EarlierPayouts)
            .HasColumnType("jsonb")
            .HasConversion(
                payouts => SerializePayouts(payouts),
                value => DeserializePayouts(value))
            .IsRequired()
            .Metadata.SetValueComparer(
                new ValueComparer<IReadOnlyList<Payout>>(
                (p1, p2) => SerializePayouts(p1!) == SerializePayouts(p2!),
                p => SerializePayouts(p).GetHashCode(),
                p => DeserializePayouts(SerializePayouts(p))));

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
            .WithOne(x => x.ClosedPosition)
            .HasForeignKey<Position>(x => x.ResultId)
            .OnDelete(DeleteBehavior.SetNull);
    }

    private static string SerializePayouts(IReadOnlyList<Payout> payouts)
        => JsonSerializer.Serialize(payouts);

    private static IReadOnlyList<Payout> DeserializePayouts(string value)
        => JsonSerializer.Deserialize<Payout[]>(value)!;
}
