using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceBudgetAllocationTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "LedgerAllocationTemplateLines";
                DELETE FROM "LedgerAllocationTemplates";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_LedgerAllocationTemplateLines_Budgets_BudgetId",
                table: "LedgerAllocationTemplateLines");

            migrationBuilder.RenameColumn(
                name: "BudgetId",
                table: "LedgerAllocationTemplateLines",
                newName: "FundId");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplateLines_BudgetId",
                table: "LedgerAllocationTemplateLines",
                newName: "IX_LedgerAllocationTemplateLines_FundId");

            migrationBuilder.AddForeignKey(
                name: "FK_LedgerAllocationTemplateLines_Funds_FundId",
                table: "LedgerAllocationTemplateLines",
                column: "FundId",
                principalTable: "Funds",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.Sql("""
                INSERT INTO "LedgerAllocationTemplates" ("Id", "LedgerId", "Name", "CreatedAt", "UpdatedAt")
                SELECT t."Id", b."LedgerId", LEFT(b."Name" || ' – ' || t."Name", 100), t."CreatedAt", t."UpdatedAt"
                FROM "AllocationTemplates" AS t
                JOIN "Budgets" AS b ON b."Id" = t."BudgetId";

                INSERT INTO "LedgerAllocationTemplateLines" ("Id", "LedgerAllocationTemplateId", "FundId", "Sequence", "Type", "Amount", "Percent", "CreatedAt", "UpdatedAt")
                SELECT l."Id", l."AllocationTemplateId", l."FundId", l."Sequence", l."Type", l."Amount", l."Percent", l."CreatedAt", l."UpdatedAt"
                FROM "AllocationTemplateLines" AS l;
                """);

            migrationBuilder.DropTable(
                name: "AllocationTemplateLines");

            migrationBuilder.DropTable(
                name: "AllocationTemplates");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "LedgerAllocationTemplateLines";
                DELETE FROM "LedgerAllocationTemplates";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_LedgerAllocationTemplateLines_Funds_FundId",
                table: "LedgerAllocationTemplateLines");

            migrationBuilder.RenameColumn(
                name: "FundId",
                table: "LedgerAllocationTemplateLines",
                newName: "BudgetId");

            migrationBuilder.RenameIndex(
                name: "IX_LedgerAllocationTemplateLines_FundId",
                table: "LedgerAllocationTemplateLines",
                newName: "IX_LedgerAllocationTemplateLines_BudgetId");

            migrationBuilder.CreateTable(
                name: "AllocationTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BudgetId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AllocationTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AllocationTemplates_Budgets_BudgetId",
                        column: x => x.BudgetId,
                        principalTable: "Budgets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AllocationTemplateLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AllocationTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    FundId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AllocationTemplateLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AllocationTemplateLines_AllocationTemplates_AllocationTempl~",
                        column: x => x.AllocationTemplateId,
                        principalTable: "AllocationTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AllocationTemplateLines_Funds_FundId",
                        column: x => x.FundId,
                        principalTable: "Funds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AllocationTemplateLines_AllocationTemplateId",
                table: "AllocationTemplateLines",
                column: "AllocationTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_AllocationTemplateLines_FundId",
                table: "AllocationTemplateLines",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_AllocationTemplates_BudgetId_Name",
                table: "AllocationTemplates",
                columns: new[] { "BudgetId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_LedgerAllocationTemplateLines_Budgets_BudgetId",
                table: "LedgerAllocationTemplateLines",
                column: "BudgetId",
                principalTable: "Budgets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
