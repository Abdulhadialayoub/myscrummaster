using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MSM.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanMilestoneAndSection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Milestone",
                table: "project_plan_items",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Section",
                table: "project_plan_items",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Milestone",
                table: "project_plan_items");

            migrationBuilder.DropColumn(
                name: "Section",
                table: "project_plan_items");
        }
    }
}
