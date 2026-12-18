using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BudgetManager.Infrastructure.Persistence.Configuration;

public class FundTransactionConfiguration : IEntityTypeConfiguration<FundTransaction>
{
    public void Configure(EntityTypeBuilder<FundTransaction> builder)
    {
        builder.ToTable("FundTransactions");

        builder.ConfigureEntity();

        builder.OwnsOne(x => x.Value, money =>
        {
            money.Property(m => m.Amount)
               .HasColumnName("Amount")
               .HasPrecision(Constants.MoneyPrecision, Constants.MoneyDecimalPlaces)
               .IsRequired();
            money.Property(m => m.Currency)
               .HasColumnName("Currency")
               .HasMaxLength(3)
               .IsRequired();
        });

        builder.Property(x => x.Date)
            .IsRequired();

        builder.HasOne(x => x.Fund)
            .WithMany(x => x.Transactions)
            .HasForeignKey(x => x.FundId);

        builder.HasIndex(x => x.AllocationId);

        // also serves the foreign key, which then gets no index of its own
        builder.HasIndex(x => new { x.FundId, x.Date });
    }
}
