using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NHA.Website.Software.Migrations
{
    /// <inheritdoc />
    public partial class gameanimelistdb2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MyAnimeLists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    AnimeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MyAnimeLists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MyAnimeLists_AnimePages_AnimeId",
                        column: x => x.AnimeId,
                        principalTable: "AnimePages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MyAnimeLists_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MyGameLists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MyGameLists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MyGameLists_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MyGameLists_GamePages_GameId",
                        column: x => x.GameId,
                        principalTable: "GamePages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MyAnimeLists_AnimeId",
                table: "MyAnimeLists",
                column: "AnimeId");

            migrationBuilder.CreateIndex(
                name: "IX_MyAnimeLists_OwnerId",
                table: "MyAnimeLists",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_MyGameLists_GameId",
                table: "MyGameLists",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_MyGameLists_OwnerId",
                table: "MyGameLists",
                column: "OwnerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MyAnimeLists");

            migrationBuilder.DropTable(
                name: "MyGameLists");
        }
    }
}
