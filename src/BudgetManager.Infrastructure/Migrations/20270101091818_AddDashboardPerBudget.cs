using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDashboardPerBudget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Dashboards",
                table: "Users",
                type: "jsonb",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.Sql("""
                UPDATE "Users" u SET "Dashboards" = d.layouts
                FROM (
                    SELECT b."OwnerId", jsonb_object_agg(b."Id"::text, o."Dashboard") AS layouts
                    FROM "Budgets" b
                    JOIN "Users" o ON o."Id" = b."OwnerId"
                    GROUP BY b."OwnerId") d
                WHERE d."OwnerId" = u."Id";
                """);

            migrationBuilder.DropColumn(
                name: "Dashboard",
                table: "Users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Dashboard",
                table: "Users",
                type: "jsonb",
                nullable: false,
                defaultValue: """{"Columns":[{"Width":25,"Panels":[{"Name":"accounts","Height":40},{"Name":"funds","Height":60}]},{"Width":75,"Panels":[{"Name":"transactions","Height":100}]}]}""");

            migrationBuilder.Sql("""
                UPDATE "Users" u SET "Dashboard" = d.layout
                FROM (
                    SELECT DISTINCT ON (b."OwnerId") b."OwnerId", o."Dashboards" -> b."Id"::text AS layout
                    FROM "Budgets" b
                    JOIN "Users" o ON o."Id" = b."OwnerId"
                    WHERE o."Dashboards" -> b."Id"::text IS NOT NULL
                    ORDER BY b."OwnerId", b."CreatedAt", b."Id") d
                WHERE d."OwnerId" = u."Id";
                """);

            migrationBuilder.DropColumn(
                name: "Dashboards",
                table: "Users");
        }
    }
}
