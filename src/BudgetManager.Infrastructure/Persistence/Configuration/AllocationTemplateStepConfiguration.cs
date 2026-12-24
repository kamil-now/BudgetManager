using BudgetManager.Domain;
using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BudgetManager.Infrastructure.Persistence.Configuration;

public class AllocationTemplateStepConfiguration : IEntityTypeConfiguration<AllocationTemplateStep>
{
    public void Configure(EntityTypeBuilder<AllocationTemplateStep> builder)
    {
        builder.ToTable("AllocationTemplateSteps");

        builder.ConfigureEntity();

        builder.Property(x => x.Value)
            .HasPrecision(Constants.MoneyPrecision, Constants.MoneyDecimalPlaces);
    }
}
