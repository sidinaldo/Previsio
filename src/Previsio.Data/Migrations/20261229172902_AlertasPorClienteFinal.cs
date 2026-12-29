using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class AlertasPorClienteFinal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AlertaVencimentosEnviadoEm",
                table: "clientes_finais",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AlertaVencimentosHora",
                table: "clientes_finais",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "MostrarFluxoCaixa",
                table: "clientes_finais",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResumoSemanalDia",
                table: "clientes_finais",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResumoSemanalEnviadoEm",
                table: "clientes_finais",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResumoSemanalHora",
                table: "clientes_finais",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppAlertaAtivo",
                table: "clientes_finais",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "WhatsAppAntecedenciaDias",
                table: "clientes_finais",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppResumoAtivo",
                table: "clientes_finais",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // O último envio passa a ser também por cliente final: começa com o da rede, para ninguém receber
            // de novo no dia da atualização
            migrationBuilder.Sql(@"UPDATE clientes_finais f
                SET ""AlertaVencimentosEnviadoEm"" = c.""AlertaVencimentosEnviadoEm"", ""ResumoSemanalEnviadoEm"" = c.""ResumoSemanalEnviadoEm""
                FROM clientes c WHERE c.""Id"" = f.""ClienteId"" AND f.""DestinoAlertas"" <> 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AlertaVencimentosEnviadoEm",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "AlertaVencimentosHora",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "MostrarFluxoCaixa",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "ResumoSemanalDia",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "ResumoSemanalEnviadoEm",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "ResumoSemanalHora",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "WhatsAppAlertaAtivo",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "WhatsAppAntecedenciaDias",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "WhatsAppResumoAtivo",
                table: "clientes_finais");
        }
    }
}
