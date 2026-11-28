using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CHIFA.Agent.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "annulations_factures",
                columns: table => new
                {
                    num_fact = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    num_bord = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    annulee = table.Column<bool>(type: "INTEGER", nullable: false),
                    motif = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    par = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    le = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_annulations_factures", x => x.num_fact);
                });

            migrationBuilder.CreateTable(
                name: "annulations_historique",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    num_fact = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    annulee = table.Column<bool>(type: "INTEGER", nullable: false),
                    motif = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    par = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    le = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_annulations_historique", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "journal_fetch_logs",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    num_bord = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    source = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    endpoint = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    fetched_at = table.Column<DateTime>(type: "TEXT", nullable: false),
                    http_status = table.Column<int>(type: "INTEGER", nullable: true),
                    row_count = table.Column<int>(type: "INTEGER", nullable: true),
                    error = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_journal_fetch_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lignes_journal",
                columns: table => new
                {
                    num_bord = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    num_fact = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    num_assure = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    date_fact = table.Column<DateTime>(type: "TEXT", nullable: true),
                    mont_ps = table.Column<decimal>(type: "TEXT", nullable: false),
                    mont_maj = table.Column<decimal>(type: "TEXT", nullable: false),
                    mont_as = table.Column<decimal>(type: "TEXT", nullable: false),
                    mont_mut = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lignes_journal", x => new { x.num_bord, x.num_fact });
                });

            migrationBuilder.CreateTable(
                name: "paiements_bordereaux",
                columns: table => new
                {
                    num_bord = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    source = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    centre = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    etat_journal = table.Column<string>(type: "TEXT", maxLength: 2, nullable: true),
                    date_chargement = table.Column<DateTime>(type: "TEXT", nullable: true),
                    date_reception = table.Column<DateTime>(type: "TEXT", nullable: true),
                    date_paiement = table.Column<DateTime>(type: "TEXT", nullable: true),
                    date_virement = table.Column<DateTime>(type: "TEXT", nullable: true),
                    montant_vire = table.Column<decimal>(type: "TEXT", nullable: false),
                    journal_charge = table.Column<bool>(type: "INTEGER", nullable: false),
                    definitif = table.Column<bool>(type: "INTEGER", nullable: false),
                    fetched_at = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_paiements_bordereaux", x => x.num_bord);
                });

            migrationBuilder.CreateIndex(
                name: "ix_annulations_factures_num_bord",
                table: "annulations_factures",
                column: "num_bord");

            migrationBuilder.CreateIndex(
                name: "ix_annulations_historique_num_fact",
                table: "annulations_historique",
                column: "num_fact");

            migrationBuilder.CreateIndex(
                name: "ix_journal_fetch_logs_fetched_at",
                table: "journal_fetch_logs",
                column: "fetched_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "annulations_factures");

            migrationBuilder.DropTable(
                name: "annulations_historique");

            migrationBuilder.DropTable(
                name: "journal_fetch_logs");

            migrationBuilder.DropTable(
                name: "lignes_journal");

            migrationBuilder.DropTable(
                name: "paiements_bordereaux");
        }
    }
}
