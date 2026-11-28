using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CHIFA.Agent.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "contacts",
                columns: table => new
                {
                    num_assure = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    rang = table.Column<string>(type: "TEXT", maxLength: 4, nullable: false),
                    nom = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    telephone1 = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    telephone2 = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    note = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    favori = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contacts", x => new { x.num_assure, x.rang });
                });

            migrationBuilder.CreateTable(
                name: "settings",
                columns: table => new
                {
                    key = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    value = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_settings", x => x.key);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contacts");

            migrationBuilder.DropTable(
                name: "settings");
        }
    }
}
