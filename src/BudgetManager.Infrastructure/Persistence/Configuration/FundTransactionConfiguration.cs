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

        builder.Property(x => x.Amount)
            .HasPrecision(Constants.MoneyPrecision, Constants.MoneyDecimalPlaces)
            .IsRequired();

        builder.HasOne(x => x.Fund)
            .WithMany(x => x.Transactions)
            .HasForeignKey(x => x.FundId);

        builder.HasIndex(x => x.AllocationId);
    }
}
