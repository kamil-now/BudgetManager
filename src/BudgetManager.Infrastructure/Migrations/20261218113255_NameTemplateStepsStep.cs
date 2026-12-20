using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NameTemplateStepsStep : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "LedgerAllocationTemplateLines",
                newName: "LedgerAllocationTemplateSteps");

            migrationBuilder.Sql("""ALTER TABLE "LedgerAllocationTemplateSteps" RENAME CONSTRAINT "PK_LedgerAllocationTemplateLines" TO "PK_LedgerAllocationTemplateSteps";""");
            migrationBuilder.Sql("""ALTER TABLE "LedgerAllocationTemplateSteps" RENAME CONSTRAINT "FK_LedgerAllocationTemplateLines_Funds_FundId" TO "FK_LedgerAllocationTemplateSteps_Funds_FundId";""");
            migrationBuilder.Sql("""ALTER TABLE "LedgerAllocationTemplateSteps" RENAME CONSTRAINT "FK_LedgerAllocationTemplateLines_LedgerAllocationTemplates_Led~" TO "FK_LedgerAllocationTemplateSteps_LedgerAllocationTemplates_Led~";""");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplateLines_FundId",
                table: "LedgerAllocationTemplateSteps",
                newName: "IX_LedgerAllocationTemplateSteps_FundId");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplateLines_LedgerAllocationTemplateId",
                table: "LedgerAllocationTemplateSteps",
                newName: "IX_LedgerAllocationTemplateSteps_LedgerAllocationTemplateId");

            migrationBuilder.AddColumn<decimal>(
                name: "Value",
                table: "LedgerAllocationTemplateSteps",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.Sql("""UPDATE "LedgerAllocationTemplateSteps" SET "Value" = COALESCE("Amount", "Percent");""");

            migrationBuilder.DropColumn(
                name: "Amount",
                table: "LedgerAllocationTemplateSteps");

            migrationBuilder.DropColumn(
                name: "Percent",
                table: "LedgerAllocationTemplateSteps");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Amount",
                table: "LedgerAllocationTemplateSteps",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Percent",
                table: "LedgerAllocationTemplateSteps",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.Sql("""UPDATE "LedgerAllocationTemplateSteps" SET "Amount" = "Value" WHERE "Type" = 0;""");
            migrationBuilder.Sql("""UPDATE "LedgerAllocationTemplateSteps" SET "Percent" = "Value" WHERE "Type" = 1;""");

            migrationBuilder.DropColumn(
                name: "Value",
                table: "LedgerAllocationTemplateSteps");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplateSteps_LedgerAllocationTemplateId",
                table: "LedgerAllocationTemplateSteps",
                newName: "IX_LedgerAllocationTemplateLines_LedgerAllocationTemplateId");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplateSteps_FundId",
                table: "LedgerAllocationTemplateSteps",
                newName: "IX_LedgerAllocationTemplateLines_FundId");

            migrationBuilder.Sql("""ALTER TABLE "LedgerAllocationTemplateSteps" RENAME CONSTRAINT "FK_LedgerAllocationTemplateSteps_LedgerAllocationTemplates_Led~" TO "FK_LedgerAllocationTemplateLines_LedgerAllocationTemplates_Led~";""");
            migrationBuilder.Sql("""ALTER TABLE "LedgerAllocationTemplateSteps" RENAME CONSTRAINT "FK_LedgerAllocationTemplateSteps_Funds_FundId" TO "FK_LedgerAllocationTemplateLines_Funds_FundId";""");
            migrationBuilder.Sql("""ALTER TABLE "LedgerAllocationTemplateSteps" RENAME CONSTRAINT "PK_LedgerAllocationTemplateSteps" TO "PK_LedgerAllocationTemplateLines";""");

            migrationBuilder.RenameTable(
                name: "LedgerAllocationTemplateSteps",
                newName: "LedgerAllocationTemplateLines");
        }
    }
}
