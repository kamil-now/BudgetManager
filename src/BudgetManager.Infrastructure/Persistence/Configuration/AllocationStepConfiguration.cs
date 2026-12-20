using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BudgetManager.Infrastructure.Persistence.Configuration;

public class AllocationStepConfiguration : IEntityTypeConfiguration<AllocationStep>
{
    public void Configure(EntityTypeBuilder<AllocationStep> builder)
    {
        builder.ToTable("AllocationSteps");

        builder.ConfigureEntity();

        builder.Property(x => x.Value)
            .HasPrecision(Constants.MoneyPrecision, Constants.MoneyDecimalPlaces);

        builder.HasOne(x => x.Fund)
            .WithMany(x => x.AllocationSteps)
            .HasForeignKey(x => x.FundId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
