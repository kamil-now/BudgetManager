using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DropCopiedAndUnusedColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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
        }
    }
}
