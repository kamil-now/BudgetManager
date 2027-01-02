using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPayouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EarlierPayouts",
                table: "Positions",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<Guid>(
                name: "PositionId",
                table: "AccountTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_PositionId",
                table: "AccountTransactions",
                column: "PositionId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountTransactions_Positions_PositionId",
                table: "AccountTransactions",
                column: "PositionId",
                principalTable: "Positions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AccountTransactions_Positions_PositionId",
                table: "AccountTransactions");

            migrationBuilder.DropIndex(
                name: "IX_AccountTransactions_PositionId",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "EarlierPayouts",
                table: "Positions");

            migrationBuilder.DropColumn(
                name: "PositionId",
                table: "AccountTransactions");
        }
    }
}
