using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceLedgersWithBudgets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Funds_Budgets_BudgetId",
                table: "Funds");

            migrationBuilder.Sql("""
                UPDATE "Funds" f SET "Sequence" = numbered."Number"
                FROM (
                    SELECT f2."Id", ROW_NUMBER() OVER (PARTITION BY b."LedgerId" ORDER BY f2."IsArchived", b."Sequence", b."Name", f2."Sequence") - 1 AS "Number"
                    FROM "Funds" f2
                    JOIN "Budgets" b ON b."Id" = f2."BudgetId"
                ) numbered
                WHERE f."Id" = numbered."Id";
                """);
            migrationBuilder.Sql("""UPDATE "Funds" f SET "BudgetId" = b."LedgerId" FROM "Budgets" b WHERE b."Id" = f."BudgetId";""");
            migrationBuilder.Sql("""UPDATE "Users" SET "Dashboard" = REPLACE("Dashboard"::text, '"budgets"', '"funds"')::jsonb;""");

            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_Ledgers_LedgerId",
                table: "Accounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Allocations_Ledgers_LedgerId",
                table: "Allocations");

            migrationBuilder.DropForeignKey(
                name: "FK_AllocationTemplates_Ledgers_LedgerId",
                table: "AllocationTemplates");

            migrationBuilder.DropTable(
                name: "Budgets");

            migrationBuilder.RenameTable(
                name: "Ledgers",
                newName: "Budgets");

            migrationBuilder.Sql("""ALTER TABLE "Budgets" RENAME CONSTRAINT "PK_Ledgers" TO "PK_Budgets";""");
            migrationBuilder.Sql("""ALTER TABLE "Budgets" RENAME CONSTRAINT "FK_Ledgers_Users_OwnerId" TO "FK_Budgets_Users_OwnerId";""");

            migrationBuilder.RenameIndex(
                name: "IX_Ledgers_OwnerId",
                table: "Budgets",
                newName: "IX_Budgets_OwnerId");

            migrationBuilder.RenameColumn(
                name: "LedgerId",
                table: "AllocationTemplates",
                newName: "BudgetId");

            migrationBuilder.RenameIndex(
                name: "IX_AllocationTemplates_LedgerId_Name",
                table: "AllocationTemplates",
                newName: "IX_AllocationTemplates_BudgetId_Name");

            migrationBuilder.RenameColumn(
                name: "LedgerId",
                table: "Allocations",
                newName: "BudgetId");

            migrationBuilder.RenameIndex(
                name: "IX_Allocations_LedgerId_Date",
                table: "Allocations",
                newName: "IX_Allocations_BudgetId_Date");

            migrationBuilder.RenameColumn(
                name: "LedgerId",
                table: "Accounts",
                newName: "BudgetId");

            migrationBuilder.RenameIndex(
                name: "IX_Accounts_Name_LedgerId",
                table: "Accounts",
                newName: "IX_Accounts_Name_BudgetId");

            migrationBuilder.RenameIndex(
                name: "IX_Accounts_LedgerId",
                table: "Accounts",
                newName: "IX_Accounts_BudgetId");

            migrationBuilder.CreateIndex(
                name: "IX_Funds_Name_BudgetId",
                table: "Funds",
                columns: new[] { "Name", "BudgetId" },
                unique: true,
                filter: "NOT \"IsArchived\"");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Budgets_BudgetId",
                table: "Accounts",
                column: "BudgetId",
                principalTable: "Budgets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Allocations_Budgets_BudgetId",
                table: "Allocations",
                column: "BudgetId",
                principalTable: "Budgets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AllocationTemplates_Budgets_BudgetId",
                table: "AllocationTemplates",
                column: "BudgetId",
                principalTable: "Budgets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Funds_Budgets_BudgetId",
                table: "Funds",
                column: "BudgetId",
                principalTable: "Budgets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_Budgets_BudgetId",
                table: "Accounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Allocations_Budgets_BudgetId",
                table: "Allocations");

            migrationBuilder.DropForeignKey(
                name: "FK_AllocationTemplates_Budgets_BudgetId",
                table: "AllocationTemplates");

            migrationBuilder.DropForeignKey(
                name: "FK_Funds_Budgets_BudgetId",
                table: "Funds");

            migrationBuilder.DropIndex(
                name: "IX_Funds_Name_BudgetId",
                table: "Funds");

            migrationBuilder.RenameColumn(
                name: "BudgetId",
                table: "AllocationTemplates",
                newName: "LedgerId");

            migrationBuilder.RenameIndex(
                name: "IX_AllocationTemplates_BudgetId_Name",
                table: "AllocationTemplates",
                newName: "IX_AllocationTemplates_LedgerId_Name");

            migrationBuilder.RenameColumn(
                name: "BudgetId",
                table: "Allocations",
                newName: "LedgerId");

            migrationBuilder.RenameIndex(
                name: "IX_Allocations_BudgetId_Date",
                table: "Allocations",
                newName: "IX_Allocations_LedgerId_Date");

            migrationBuilder.RenameColumn(
                name: "BudgetId",
                table: "Accounts",
                newName: "LedgerId");

            migrationBuilder.RenameIndex(
                name: "IX_Accounts_Name_BudgetId",
                table: "Accounts",
                newName: "IX_Accounts_Name_LedgerId");

            migrationBuilder.RenameIndex(
                name: "IX_Accounts_BudgetId",
                table: "Accounts",
                newName: "IX_Accounts_LedgerId");

            migrationBuilder.RenameIndex(
                name: "IX_Budgets_OwnerId",
                table: "Budgets",
                newName: "IX_Ledgers_OwnerId");

            migrationBuilder.Sql("""ALTER TABLE "Budgets" RENAME CONSTRAINT "FK_Budgets_Users_OwnerId" TO "FK_Ledgers_Users_OwnerId";""");
            migrationBuilder.Sql("""ALTER TABLE "Budgets" RENAME CONSTRAINT "PK_Budgets" TO "PK_Ledgers";""");

            migrationBuilder.RenameTable(
                name: "Budgets",
                newName: "Ledgers");

            migrationBuilder.CreateTable(
                name: "Budgets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LedgerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Budgets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Budgets_Ledgers_LedgerId",
                        column: x => x.LedgerId,
                        principalTable: "Ledgers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                INSERT INTO "Budgets" ("Id", "LedgerId", "Name", "Sequence", "CreatedAt")
                SELECT gen_random_uuid(), l."Id", l."Name", 0, now()
                FROM "Ledgers" l
                WHERE EXISTS (SELECT 1 FROM "Funds" f WHERE f."BudgetId" = l."Id");
                """);
            migrationBuilder.Sql("""UPDATE "Funds" f SET "BudgetId" = b."Id" FROM "Budgets" b WHERE b."LedgerId" = f."BudgetId";""");
            migrationBuilder.Sql("""UPDATE "Users" SET "Dashboard" = REPLACE("Dashboard"::text, '"funds"', '"budgets"')::jsonb;""");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_LedgerId",
                table: "Budgets",
                column: "LedgerId");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_Name_LedgerId",
                table: "Budgets",
                columns: new[] { "Name", "LedgerId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Ledgers_LedgerId",
                table: "Accounts",
                column: "LedgerId",
                principalTable: "Ledgers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Allocations_Ledgers_LedgerId",
                table: "Allocations",
                column: "LedgerId",
                principalTable: "Ledgers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AllocationTemplates_Ledgers_LedgerId",
                table: "AllocationTemplates",
                column: "LedgerId",
                principalTable: "Ledgers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Funds_Budgets_BudgetId",
                table: "Funds",
                column: "BudgetId",
                principalTable: "Budgets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
