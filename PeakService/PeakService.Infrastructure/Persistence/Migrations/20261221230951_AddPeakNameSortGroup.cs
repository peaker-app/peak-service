using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeakService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPeakNameSortGroup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "name_sort_group",
                table: "peaks",
                type: "smallint",
                nullable: false,
                computedColumnSql: "CASE WHEN name ~ '^Q[1-9][0-9]*$' THEN 2 WHEN immutable_unaccent(left(name, 1)) ~ '^[A-Za-z]' THEN 0 ELSE 1 END",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "ix_peaks_name_order",
                table: "peaks",
                columns: new[] { "name_sort_group", "name", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_peaks_name_order",
                table: "peaks");

            migrationBuilder.DropColumn(
                name: "name_sort_group",
                table: "peaks");
        }
    }
}
