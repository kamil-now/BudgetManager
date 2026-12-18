using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RefactorAllocationsAndTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "IncomeId",
                table: "Allocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FundId",
                table: "AccountTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsInitial",
                table: "AccountTransactions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AllocationSteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AllocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    FundId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AllocationSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AllocationSteps_Allocations_AllocationId",
                        column: x => x.AllocationId,
                        principalTable: "Allocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AllocationSteps_Funds_FundId",
                        column: x => x.FundId,
                        principalTable: "Funds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Allocations_IncomeId",
                table: "Allocations",
                column: "IncomeId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_FundId",
                table: "AccountTransactions",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_AllocationSteps_AllocationId",
                table: "AllocationSteps",
                column: "AllocationId");

            migrationBuilder.CreateIndex(
                name: "IX_AllocationSteps_FundId",
                table: "AllocationSteps",
                column: "FundId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountTransactions_Funds_FundId",
                table: "AccountTransactions",
                column: "FundId",
                principalTable: "Funds",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Allocations_AccountTransactions_IncomeId",
                table: "Allocations",
                column: "IncomeId",
                principalTable: "AccountTransactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.Sql("""
                UPDATE "AccountTransactions" AS t SET "FundId" = f."FundId", "UpdatedAt" = now()
                FROM "FundTransactions" AS f
                WHERE f."AccountTransactionId" = t."Id" AND t."Amount" < 0;
                """);

            migrationBuilder.Sql("""
                DELETE FROM "FundTransactions" AS f
                USING "AccountTransactions" AS t
                WHERE f."AccountTransactionId" = t."Id" AND t."Amount" < 0;
                """);

            migrationBuilder.Sql("""
                INSERT INTO "Allocations" ("Id", "LedgerId", "Currency", "Date", "Title", "IsInitial", "IncomeId", "CreatedAt")
                SELECT gen_random_uuid(), a."LedgerId", t."Currency", t."Date", NULL, FALSE, t."Id", t."CreatedAt"
                FROM "AccountTransactions" AS t
                JOIN "Accounts" AS a ON a."Id" = t."AccountId"
                WHERE EXISTS (SELECT 1 FROM "FundTransactions" AS f WHERE f."AccountTransactionId" = t."Id");
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_FundTransactions_Source",
                table: "FundTransactions");

            migrationBuilder.Sql("""
                UPDATE "FundTransactions" AS f SET "AllocationId" = al."Id", "UpdatedAt" = now()
                FROM "Allocations" AS al
                WHERE al."IncomeId" = f."AccountTransactionId";
                """);

            migrationBuilder.Sql("""
                INSERT INTO "AllocationSteps" ("Id", "AllocationId", "FundId", "Sequence", "Type", "Value", "CreatedAt")
                SELECT gen_random_uuid(), f."AllocationId", f."FundId",
                       ROW_NUMBER() OVER (PARTITION BY f."AllocationId" ORDER BY f."CreatedAt", f."Id") - 1,
                       0, f."Amount", now()
                FROM "FundTransactions" AS f;
                """);

            migrationBuilder.Sql("""
                UPDATE "AccountTransactions" SET "IsInitial" = TRUE, "UpdatedAt" = now()
                WHERE "Type" = 1;
                """);

            migrationBuilder.Sql("""
                UPDATE "AccountTransactions" AS t SET "Title" = NULL, "UpdatedAt" = now()
                FROM "AccountTransfers" AS tr
                WHERE tr."ExpenseId" = t."Id" AND t."Title" IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "Type",
                table: "AccountTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_FundTransactions_AccountTransactions_AccountTransactionId",
                table: "FundTransactions");

            migrationBuilder.DropIndex(
                name: "IX_FundTransactions_AccountTransactionId",
                table: "FundTransactions");

            migrationBuilder.DropColumn(
                name: "AccountTransactionId",
                table: "FundTransactions");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "FundTransactions");

            migrationBuilder.AlterColumn<Guid>(
                name: "AllocationId",
                table: "FundTransactions",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "AllocationId",
                table: "FundTransactions",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "AccountTransactionId",
                table: "FundTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "FundTransactions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "AccountTransactions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                UPDATE "AccountTransactions" SET "Type" = 1, "UpdatedAt" = now()
                WHERE "IsInitial";
                """);

            migrationBuilder.Sql("""
                UPDATE "AccountTransactions" AS t SET "Type" = 2, "UpdatedAt" = now()
                FROM "AccountTransfers" AS tr
                WHERE tr."ExpenseId" = t."Id";
                """);

            migrationBuilder.Sql("""
                UPDATE "AccountTransactions" AS t SET "Type" = 3, "UpdatedAt" = now()
                FROM "AccountTransfers" AS tr
                WHERE tr."IncomeId" = t."Id";
                """);

            migrationBuilder.Sql("""
                UPDATE "AccountTransactions" AS e SET "Title" = i."Title", "UpdatedAt" = now()
                FROM "AccountTransfers" AS tr
                JOIN "AccountTransactions" AS i ON i."Id" = tr."IncomeId"
                WHERE tr."ExpenseId" = e."Id";
                """);

            migrationBuilder.Sql("""
                UPDATE "FundTransactions" AS f SET "AccountTransactionId" = al."IncomeId", "AllocationId" = NULL, "Title" = t."Title", "UpdatedAt" = now()
                FROM "Allocations" AS al
                JOIN "AccountTransactions" AS t ON t."Id" = al."IncomeId"
                WHERE al."Id" = f."AllocationId";
                """);

            migrationBuilder.Sql("""
                DELETE FROM "Allocations" WHERE "IncomeId" IS NOT NULL;
                """);

            migrationBuilder.Sql("""
                INSERT INTO "FundTransactions" ("Id", "FundId", "Amount", "Currency", "Date", "Title", "AccountTransactionId", "CreatedAt")
                SELECT gen_random_uuid(), t."FundId", t."Amount", t."Currency", t."Date", t."Title", t."Id", t."CreatedAt"
                FROM "AccountTransactions" AS t
                WHERE t."FundId" IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_FundTransactions_AccountTransactionId",
                table: "FundTransactions",
                column: "AccountTransactionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FundTransactions_Source",
                table: "FundTransactions",
                sql: "num_nonnulls(\"AccountTransactionId\", \"AllocationId\") = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_FundTransactions_AccountTransactions_AccountTransactionId",
                table: "FundTransactions",
                column: "AccountTransactionId",
                principalTable: "AccountTransactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropForeignKey(
                name: "FK_AccountTransactions_Funds_FundId",
                table: "AccountTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Allocations_AccountTransactions_IncomeId",
                table: "Allocations");

            migrationBuilder.DropTable(
                name: "AllocationSteps");

            migrationBuilder.DropIndex(
                name: "IX_Allocations_IncomeId",
                table: "Allocations");

            migrationBuilder.DropIndex(
                name: "IX_AccountTransactions_FundId",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "IncomeId",
                table: "Allocations");

            migrationBuilder.DropColumn(
                name: "FundId",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "IsInitial",
                table: "AccountTransactions");
        }
    }
}
