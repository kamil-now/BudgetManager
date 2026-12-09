using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDashboardLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Dashboard",
                table: "Users",
                type: "jsonb",
                nullable: false,
                defaultValue: """{"Columns":[{"Width":25,"Panels":[{"Name":"accounts","Height":40},{"Name":"budgets","Height":60}]},{"Width":75,"Panels":[{"Name":"transactions","Height":100}]}]}""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Dashboard",
                table: "Users");
        }
    }
}
