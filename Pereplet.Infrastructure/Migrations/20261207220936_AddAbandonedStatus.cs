using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pereplet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAbandonedStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Status",
                table: "Books");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Status",
                table: "Books",
                sql: "Status IN (0, 1, 2, 3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Status",
                table: "Books");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Status",
                table: "Books",
                sql: "Status IN (0, 1, 2)");
        }
    }
}
