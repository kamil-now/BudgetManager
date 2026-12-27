using BudgetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BudgetManager.Infrastructure.Persistence.Configuration;

public class DemoUserConfiguration : IEntityTypeConfiguration<DemoUser>
{
    private const int MaxDescriptionLength = 500;

    public void Configure(EntityTypeBuilder<DemoUser> builder)
    {
        builder.ToTable("Demo");

        builder.ConfigureEntity();

        builder.Property(x => x.Description)
            .IsRequired()
            .HasMaxLength(MaxDescriptionLength);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.UserId).IsUnique();
        builder.HasIndex(x => x.DemoId);
    }
}
