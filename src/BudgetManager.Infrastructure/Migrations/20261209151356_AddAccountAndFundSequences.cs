using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountAndFundSequences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Sequence",
                table: "Funds",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Sequence",
                table: "Accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                UPDATE "Accounts" AS a SET "Sequence" = o."Sequence"
                FROM (SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "LedgerId" ORDER BY "IsArchived", "Name") - 1 AS "Sequence" FROM "Accounts") AS o
                WHERE a."Id" = o."Id";
                """);

            migrationBuilder.Sql("""
                UPDATE "Funds" AS f SET "Sequence" = o."Sequence"
                FROM (SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "BudgetId" ORDER BY "IsArchived", "Name") - 1 AS "Sequence" FROM "Funds") AS o
                WHERE f."Id" = o."Id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "Funds");

            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "Accounts");
        }
    }
}
