using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RefactorDomainModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "LedgerAllocationTemplates",
                newName: "AllocationTemplates");

            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplates" RENAME CONSTRAINT "PK_LedgerAllocationTemplates" TO "PK_AllocationTemplates";""");
            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplates" RENAME CONSTRAINT "FK_LedgerAllocationTemplates_Ledgers_LedgerId" TO "FK_AllocationTemplates_Ledgers_LedgerId";""");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplates_LedgerId_Name",
                table: "AllocationTemplates",
                newName: "IX_AllocationTemplates_LedgerId_Name");

            migrationBuilder.RenameTable(
                name: "LedgerAllocationTemplateLines",
                newName: "AllocationTemplateSteps");

            migrationBuilder.RenameColumn(
                name: "LedgerAllocationTemplateId",
                table: "AllocationTemplateSteps",
                newName: "AllocationTemplateId");

            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplateSteps" RENAME CONSTRAINT "PK_LedgerAllocationTemplateLines" TO "PK_AllocationTemplateSteps";""");
            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplateSteps" RENAME CONSTRAINT "FK_LedgerAllocationTemplateLines_Funds_FundId" TO "FK_AllocationTemplateSteps_Funds_FundId";""");
            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplateSteps" RENAME CONSTRAINT "FK_LedgerAllocationTemplateLines_LedgerAllocationTemplates_Led~" TO "FK_AllocationTemplateSteps_AllocationTemplates_AllocationTempl~";""");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplateLines_FundId",
                table: "AllocationTemplateSteps",
                newName: "IX_AllocationTemplateSteps_FundId");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplateLines_LedgerAllocationTemplateId",
                table: "AllocationTemplateSteps",
                newName: "IX_AllocationTemplateSteps_AllocationTemplateId");

            migrationBuilder.AddColumn<decimal>(
                name: "Value",
                table: "AllocationTemplateSteps",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.Sql("""UPDATE "AllocationTemplateSteps" SET "Value" = COALESCE("Amount", "Percent");""");

            migrationBuilder.DropColumn(
                name: "Amount",
                table: "AllocationTemplateSteps");

            migrationBuilder.DropColumn(
                name: "Percent",
                table: "AllocationTemplateSteps");

            migrationBuilder.DropIndex(
                name: "IX_FundTransactions_FundId_Date",
                table: "FundTransactions");

            migrationBuilder.DropColumn(
                name: "Persistent",
                table: "Sessions");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "FundTransactions");

            migrationBuilder.DropColumn(
                name: "Date",
                table: "FundTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_FundTransactions_FundId",
                table: "FundTransactions",
                column: "FundId");

            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_Ledgers_LedgerId",
                table: "Accounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Budgets_Ledgers_LedgerId",
                table: "Budgets");

            migrationBuilder.DropForeignKey(
                name: "FK_Ledgers_Users_OwnerId",
                table: "Ledgers");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Ledgers_LedgerId",
                table: "Accounts",
                column: "LedgerId",
                principalTable: "Ledgers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Budgets_Ledgers_LedgerId",
                table: "Budgets",
                column: "LedgerId",
                principalTable: "Ledgers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Ledgers_Users_OwnerId",
                table: "Ledgers",
                column: "OwnerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_Ledgers_LedgerId",
                table: "Accounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Budgets_Ledgers_LedgerId",
                table: "Budgets");

            migrationBuilder.DropForeignKey(
                name: "FK_Ledgers_Users_OwnerId",
                table: "Ledgers");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Ledgers_LedgerId",
                table: "Accounts",
                column: "LedgerId",
                principalTable: "Ledgers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Budgets_Ledgers_LedgerId",
                table: "Budgets",
                column: "LedgerId",
                principalTable: "Ledgers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Ledgers_Users_OwnerId",
                table: "Ledgers",
                column: "OwnerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropIndex(
                name: "IX_FundTransactions_FundId",
                table: "FundTransactions");

            migrationBuilder.AddColumn<bool>(
                name: "Persistent",
                table: "Sessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "FundTransactions",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "Date",
                table: "FundTransactions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.Sql("""
                UPDATE "FundTransactions" f SET "Date" = a."Date", "Currency" = a."Currency"
                FROM "Allocations" a WHERE a."Id" = f."AllocationId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_FundTransactions_FundId_Date",
                table: "FundTransactions",
                columns: new[] { "FundId", "Date" });

            migrationBuilder.AddColumn<decimal>(
                name: "Amount",
                table: "AllocationTemplateSteps",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Percent",
                table: "AllocationTemplateSteps",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.Sql("""UPDATE "AllocationTemplateSteps" SET "Amount" = "Value" WHERE "Type" = 0;""");
            migrationBuilder.Sql("""UPDATE "AllocationTemplateSteps" SET "Percent" = "Value" WHERE "Type" = 1;""");

            migrationBuilder.DropColumn(
                name: "Value",
                table: "AllocationTemplateSteps");

            migrationBuilder.RenameIndex(
                name: "IX_AllocationTemplateSteps_AllocationTemplateId",
                table: "AllocationTemplateSteps",
                newName: "IX_LedgerAllocationTemplateLines_LedgerAllocationTemplateId");

            migrationBuilder.RenameIndex(
                name: "IX_AllocationTemplateSteps_FundId",
                table: "AllocationTemplateSteps",
                newName: "IX_LedgerAllocationTemplateLines_FundId");

            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplateSteps" RENAME CONSTRAINT "FK_AllocationTemplateSteps_AllocationTemplates_AllocationTempl~" TO "FK_LedgerAllocationTemplateLines_LedgerAllocationTemplates_Led~";""");
            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplateSteps" RENAME CONSTRAINT "FK_AllocationTemplateSteps_Funds_FundId" TO "FK_LedgerAllocationTemplateLines_Funds_FundId";""");
            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplateSteps" RENAME CONSTRAINT "PK_AllocationTemplateSteps" TO "PK_LedgerAllocationTemplateLines";""");

            migrationBuilder.RenameColumn(
                name: "AllocationTemplateId",
                table: "AllocationTemplateSteps",
                newName: "LedgerAllocationTemplateId");

            migrationBuilder.RenameTable(
                name: "AllocationTemplateSteps",
                newName: "LedgerAllocationTemplateLines");

            migrationBuilder.RenameIndex(
                name: "IX_AllocationTemplates_LedgerId_Name",
                table: "AllocationTemplates",
                newName: "IX_LedgerAllocationTemplates_LedgerId_Name");

            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplates" RENAME CONSTRAINT "FK_AllocationTemplates_Ledgers_LedgerId" TO "FK_LedgerAllocationTemplates_Ledgers_LedgerId";""");
            migrationBuilder.Sql("""ALTER TABLE "AllocationTemplates" RENAME CONSTRAINT "PK_AllocationTemplates" TO "PK_LedgerAllocationTemplates";""");

            migrationBuilder.RenameTable(
                name: "AllocationTemplates",
                newName: "LedgerAllocationTemplates");
        }
    }
}
