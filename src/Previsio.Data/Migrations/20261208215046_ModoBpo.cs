using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class ModoBpo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ClienteFinalId",
                table: "usuarios",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClienteFinalId",
                table: "empresas",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EhBpo",
                table: "clientes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "clientes_finais",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DestinoAlertas = table.Column<int>(type: "integer", nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_clientes_finais", x => x.Id);
                    table.ForeignKey(
                        name: "FK_clientes_finais_clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_usuarios_ClienteFinalId",
                table: "usuarios",
                column: "ClienteFinalId");

            migrationBuilder.CreateIndex(
                name: "IX_empresas_ClienteFinalId",
                table: "empresas",
                column: "ClienteFinalId");

            migrationBuilder.CreateIndex(
                name: "IX_clientes_finais_ClienteId_Nome",
                table: "clientes_finais",
                columns: new[] { "ClienteId", "Nome" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_empresas_clientes_finais_ClienteFinalId",
                table: "empresas",
                column: "ClienteFinalId",
                principalTable: "clientes_finais",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_usuarios_clientes_finais_ClienteFinalId",
                table: "usuarios",
                column: "ClienteFinalId",
                principalTable: "clientes_finais",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_empresas_clientes_finais_ClienteFinalId",
                table: "empresas");

            migrationBuilder.DropForeignKey(
                name: "FK_usuarios_clientes_finais_ClienteFinalId",
                table: "usuarios");

            migrationBuilder.DropTable(
                name: "clientes_finais");

            migrationBuilder.DropIndex(
                name: "IX_usuarios_ClienteFinalId",
                table: "usuarios");

            migrationBuilder.DropIndex(
                name: "IX_empresas_ClienteFinalId",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "ClienteFinalId",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "ClienteFinalId",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "EhBpo",
                table: "clientes");
        }
    }
}
