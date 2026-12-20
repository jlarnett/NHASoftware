using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NHA.Website.Software.Migrations
{
    /// <inheritdoc />
    public partial class UniqueMyListEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MyGameLists_OwnerId",
                table: "MyGameLists");

            migrationBuilder.DropIndex(
                name: "IX_MyAnimeLists_OwnerId",
                table: "MyAnimeLists");

            migrationBuilder.CreateIndex(
                name: "IX_MyGameLists_OwnerId_GameId",
                table: "MyGameLists",
                columns: new[] { "OwnerId", "GameId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MyAnimeLists_OwnerId_AnimeId",
                table: "MyAnimeLists",
                columns: new[] { "OwnerId", "AnimeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MyGameLists_OwnerId_GameId",
                table: "MyGameLists");

            migrationBuilder.DropIndex(
                name: "IX_MyAnimeLists_OwnerId_AnimeId",
                table: "MyAnimeLists");

            migrationBuilder.CreateIndex(
                name: "IX_MyGameLists_OwnerId",
                table: "MyGameLists",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_MyAnimeLists_OwnerId",
                table: "MyAnimeLists",
                column: "OwnerId");
        }
    }
}
