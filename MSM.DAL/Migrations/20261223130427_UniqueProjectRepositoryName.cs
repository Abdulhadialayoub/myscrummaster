using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MSM.DAL.Migrations
{
    /// <inheritdoc />
    public partial class UniqueProjectRepositoryName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Raw SQL because EF cannot model expression indexes. Fails on purpose if duplicates exist: they expose data across projects.
            migrationBuilder.Sql("""CREATE UNIQUE INDEX "UX_projects_RepositoryName_upper" ON projects (upper("RepositoryName"));""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP INDEX "UX_projects_RepositoryName_upper";""");
        }
    }
}
