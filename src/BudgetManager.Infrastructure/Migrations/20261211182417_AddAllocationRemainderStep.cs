using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAllocationRemainderStep : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "AllocationTemplateLines" AS l SET "Type" = 2, "Percent" = NULL, "UpdatedAt" = now()
                WHERE l."Type" = 1 AND l."Percent" = 100
                  AND NOT EXISTS (SELECT 1 FROM "AllocationTemplateLines" AS o
                                  WHERE o."AllocationTemplateId" = l."AllocationTemplateId" AND o."Sequence" > l."Sequence");
                """);

            migrationBuilder.Sql("""
                INSERT INTO "AllocationTemplateLines" ("Id", "AllocationTemplateId", "FundId", "Sequence", "Type", "CreatedAt")
                SELECT gen_random_uuid(), l."AllocationTemplateId", l."FundId", l."Sequence" + 1, 2, now()
                FROM "AllocationTemplateLines" AS l
                WHERE l."Type" <> 2
                  AND NOT EXISTS (SELECT 1 FROM "AllocationTemplateLines" AS o
                                  WHERE o."AllocationTemplateId" = l."AllocationTemplateId" AND o."Sequence" > l."Sequence");
                """);

            migrationBuilder.Sql("""
                UPDATE "LedgerAllocationTemplateLines" AS l SET "Type" = 2, "Percent" = NULL, "UpdatedAt" = now()
                WHERE l."Type" = 1 AND l."Percent" = 100
                  AND NOT EXISTS (SELECT 1 FROM "LedgerAllocationTemplateLines" AS o
                                  WHERE o."LedgerAllocationTemplateId" = l."LedgerAllocationTemplateId" AND o."Sequence" > l."Sequence");
                """);

            migrationBuilder.Sql("""
                INSERT INTO "LedgerAllocationTemplateLines" ("Id", "LedgerAllocationTemplateId", "BudgetId", "Sequence", "Type", "CreatedAt")
                SELECT gen_random_uuid(), l."LedgerAllocationTemplateId", l."BudgetId", l."Sequence" + 1, 2, now()
                FROM "LedgerAllocationTemplateLines" AS l
                WHERE l."Type" <> 2
                  AND NOT EXISTS (SELECT 1 FROM "LedgerAllocationTemplateLines" AS o
                                  WHERE o."LedgerAllocationTemplateId" = l."LedgerAllocationTemplateId" AND o."Sequence" > l."Sequence");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "AllocationTemplateLines" SET "Type" = 1, "Percent" = 100 WHERE "Type" = 2;""");
            migrationBuilder.Sql("""UPDATE "LedgerAllocationTemplateLines" SET "Type" = 1, "Percent" = 100 WHERE "Type" = 2;""");
        }
    }
}
