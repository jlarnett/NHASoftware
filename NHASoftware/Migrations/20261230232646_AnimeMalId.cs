using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NHA.Website.Software.Migrations
{
    /// <inheritdoc />
    public partial class AnimeMalId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MalId",
                table: "AnimePages",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnimePages_MalId",
                table: "AnimePages",
                column: "MalId",
                unique: true,
                filter: "[MalId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AnimePages_MalId",
                table: "AnimePages");

            migrationBuilder.DropColumn(
                name: "MalId",
                table: "AnimePages");
        }
    }
}
