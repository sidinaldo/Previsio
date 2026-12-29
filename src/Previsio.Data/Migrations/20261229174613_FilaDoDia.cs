using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class FilaDoDia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FilaDiasCertificado",
                table: "clientes",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<int>(
                name: "FilaDiasContas",
                table: "clientes",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "FilaTelaInicial",
                table: "clientes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "FilaTiposDesligados",
                table: "clientes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "adiamentos_fila",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    EmpresaId = table.Column<int>(type: "integer", nullable: true),
                    Chave = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Ate = table.Column<DateTime>(type: "date", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PorId = table.Column<int>(type: "integer", nullable: true),
                    Por = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_adiamentos_fila", x => x.Id);
                    table.ForeignKey(
                        name: "FK_adiamentos_fila_clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_adiamentos_fila_ClienteId_Chave",
                table: "adiamentos_fila",
                columns: new[] { "ClienteId", "Chave" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "adiamentos_fila");

            migrationBuilder.DropColumn(
                name: "FilaDiasCertificado",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "FilaDiasContas",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "FilaTelaInicial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "FilaTiposDesligados",
                table: "clientes");
        }
    }
}
