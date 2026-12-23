using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MSM.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddTotpReplayAndTokenRevocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "LastTotpStepUsed",
                table: "developers",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TokensValidAfterUtc",
                table: "developers",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastTotpStepUsed",
                table: "developers");

            migrationBuilder.DropColumn(
                name: "TokensValidAfterUtc",
                table: "developers");
        }
    }
}
