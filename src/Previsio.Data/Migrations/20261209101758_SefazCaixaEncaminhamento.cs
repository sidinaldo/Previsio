using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class SefazCaixaEncaminhamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SefazProblema",
                table: "empresas",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CodigoEncaminhamento",
                table: "clientes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "caixa_previsio",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    UidValidity = table.Column<long>(type: "bigint", nullable: true),
                    UltimoUid = table.Column<long>(type: "bigint", nullable: true),
                    UltimaConexaoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UltimaFalhaConexaoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UltimoErroConexao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UidComFalha = table.Column<long>(type: "bigint", nullable: true),
                    TentativasUidComFalha = table.Column<int>(type: "integer", nullable: false),
                    EmailsSemCodigo = table.Column<int>(type: "integer", nullable: false),
                    UltimoSemCodigoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EmailsRedeParada = table.Column<int>(type: "integer", nullable: false),
                    UltimoRedeParadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_caixa_previsio", x => x.Id);
                });

            // Redes que já existem ganham o código do endereço de encaminhamento (10 caracteres, sem 0/o/1/l)
            migrationBuilder.Sql(@"UPDATE clientes SET ""CodigoEncaminhamento"" = (
    SELECT string_agg(substr('abcdefghijkmnpqrstuvwxyz23456789', (floor(random() * 32) + 1)::int, 1), '')
    FROM generate_series(1, 10) WHERE clientes.""Id"" IS NOT NULL)
WHERE ""CodigoEncaminhamento"" IS NULL;");

            migrationBuilder.CreateIndex(
                name: "IX_clientes_CodigoEncaminhamento",
                table: "clientes",
                column: "CodigoEncaminhamento",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "caixa_previsio");

            migrationBuilder.DropIndex(
                name: "IX_clientes_CodigoEncaminhamento",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "SefazProblema",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "CodigoEncaminhamento",
                table: "clientes");
        }
    }
}
