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
            // SQL em vez de UpdateData/InsertData: num banco onde o admin já mexeu nos planos pela tela,
            // os planos dele ficam como estão (só troca o exemplo que ainda tem o nome original e só cria
            // o plano que ainda não existe, nem pelo Id nem pelo nome)
            Renomear(migrationBuilder, 1, "Até 3 CNPJs", "Essencial", "149", "3");
            Renomear(migrationBuilder, 2, "Até 10 CNPJs", "Rede", "349", "10");
            Renomear(migrationBuilder, 3, "CNPJs sem limite", "Rede Plus", "699", "NULL");
            Criar(migrationBuilder, 4, "BPO Start", "299", "15", "5", "5");
            Criar(migrationBuilder, 5, "BPO Pro", "790", "60", "20", "20");
            Criar(migrationBuilder, 6, "BPO Escala", "1490", "NULL", "NULL", "NULL");

            // Os planos semeados têm Id explícito e não avançam a sequência da coluna identity:
            // sem isto, o próximo plano criado na tela tentaria um Id já usado
            migrationBuilder.Sql(
                "SELECT setval(pg_get_serial_sequence('planos', 'Id'), (SELECT MAX(\"Id\") FROM planos));");
        }

        private static void Renomear(MigrationBuilder migrationBuilder, int id, string nomeAntigo, string nome, string preco, string usuarios)
        {
            migrationBuilder.Sql(
                $"UPDATE planos SET \"Nome\" = '{nome}', \"PrecoMensal\" = {preco}, \"LimiteUsuarios\" = {usuarios} " +
                $"WHERE \"Id\" = {id} AND \"Nome\" = '{nomeAntigo}' " +
                $"AND NOT EXISTS (SELECT 1 FROM planos WHERE \"Nome\" = '{nome}');");
        }

        private static void Criar(MigrationBuilder migrationBuilder, int id, string nome, string preco, string cnpjs, string usuarios, string clientesFinais)
        {
            migrationBuilder.Sql(
                "INSERT INTO planos (\"Id\", \"Nome\", \"PrecoMensal\", \"LimiteCnpjs\", \"LimiteUsuarios\", \"LimiteClientesFinais\", \"Ativo\", \"CriadoEm\") " +
                $"SELECT {id}, '{nome}', {preco}, {cnpjs}, {usuarios}, {clientesFinais}, TRUE, TIMESTAMPTZ '2026-12-09 00:00:00+00' " +
                $"WHERE NOT EXISTS (SELECT 1 FROM planos WHERE \"Id\" = {id} OR \"Nome\" = '{nome}');");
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
