using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class AlertasWhatsApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppOptIn",
                table: "usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "WhatsAppOptInEm",
                table: "usuarios",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppTelefone",
                table: "usuarios",
                type: "character varying(13)",
                maxLength: 13,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppAlertaAtivo",
                table: "clientes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "WhatsAppAntecedenciaDias",
                table: "clientes",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppResumoAtivo",
                table: "clientes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "envios_whatsapp",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<int>(type: "integer", nullable: false),
                    Dia = table.Column<DateTime>(type: "date", nullable: false),
                    Situacao = table.Column<int>(type: "integer", nullable: false),
                    Tentativas = table.Column<int>(type: "integer", nullable: false),
                    UltimaTentativaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Erro = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_envios_whatsapp", x => x.Id);
                    table.ForeignKey(
                        name: "FK_envios_whatsapp_clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_envios_whatsapp_usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_envios_whatsapp_ClienteId_Dia",
                table: "envios_whatsapp",
                columns: new[] { "ClienteId", "Dia" });

            migrationBuilder.CreateIndex(
                name: "IX_envios_whatsapp_UsuarioId_Tipo_Dia",
                table: "envios_whatsapp",
                columns: new[] { "UsuarioId", "Tipo", "Dia" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "envios_whatsapp");

            migrationBuilder.DropColumn(
                name: "WhatsAppOptIn",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "WhatsAppOptInEm",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "WhatsAppTelefone",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "WhatsAppAlertaAtivo",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "WhatsAppAntecedenciaDias",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "WhatsAppResumoAtivo",
                table: "clientes");
        }
    }
}
