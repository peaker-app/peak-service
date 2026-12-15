using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeakService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPeakAltitudeSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "altitude_source",
                table: "peaks",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Wikidata");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "altitude_source",
                table: "peaks");
        }
    }
}
