using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlanosLancamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "LimiteUsuarios", "Nome", "PrecoMensal" },
                values: new object[] { 3, "Essencial", 149m });

            migrationBuilder.UpdateData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "LimiteUsuarios", "Nome", "PrecoMensal" },
                values: new object[] { 10, "Rede", 349m });

            migrationBuilder.UpdateData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Nome", "PrecoMensal" },
                values: new object[] { "Rede Plus", 699m });

            migrationBuilder.InsertData(
                table: "planos",
                columns: new[] { "Id", "Ativo", "CriadoEm", "LimiteClientesFinais", "LimiteCnpjs", "LimiteUsuarios", "Nome", "PrecoMensal" },
                values: new object[,]
                {
                    { 4, true, new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Utc), 5, 15, 5, "BPO Start", 299m },
                    { 5, true, new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Utc), 20, 60, 20, "BPO Pro", 790m },
                    { 6, true, new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, "BPO Escala", 1490m }
                });

            // Os planos semeados têm Id explícito e não avançam a sequência da coluna identity:
            // sem isto, o próximo plano criado na tela tentaria um Id já usado
            migrationBuilder.Sql(
                "SELECT setval(pg_get_serial_sequence('planos', 'Id'), (SELECT MAX(\"Id\") FROM planos));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.UpdateData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "LimiteUsuarios", "Nome", "PrecoMensal" },
                values: new object[] { null, "Até 3 CNPJs", 0m });

            migrationBuilder.UpdateData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "LimiteUsuarios", "Nome", "PrecoMensal" },
                values: new object[] { null, "Até 10 CNPJs", 0m });

            migrationBuilder.UpdateData(
                table: "planos",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Nome", "PrecoMensal" },
                values: new object[] { "CNPJs sem limite", 0m });
        }
    }
}
