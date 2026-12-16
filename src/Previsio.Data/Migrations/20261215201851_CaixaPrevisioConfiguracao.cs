using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class CaixaPrevisioConfiguracao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ConfiguracaoAlteradaEm",
                table: "caixa_previsio",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Endereco",
                table: "caixa_previsio",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Host",
                table: "caixa_previsio",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Porta",
                table: "caixa_previsio",
                type: "integer",
                nullable: false,
                // A linha que já existe fica com o padrão da tela (IMAP com SSL); só vale depois que o admin salvar
                defaultValue: 993);

            migrationBuilder.AddColumn<string>(
                name: "SenhaProtegida",
                table: "caixa_previsio",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "Ssl",
                table: "caixa_previsio",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Usuario",
                table: "caixa_previsio",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfiguracaoAlteradaEm",
                table: "caixa_previsio");

            migrationBuilder.DropColumn(
                name: "Endereco",
                table: "caixa_previsio");

            migrationBuilder.DropColumn(
                name: "Host",
                table: "caixa_previsio");

            migrationBuilder.DropColumn(
                name: "Porta",
                table: "caixa_previsio");

            migrationBuilder.DropColumn(
                name: "SenhaProtegida",
                table: "caixa_previsio");

            migrationBuilder.DropColumn(
                name: "Ssl",
                table: "caixa_previsio");

            migrationBuilder.DropColumn(
                name: "Usuario",
                table: "caixa_previsio");
        }
    }
}
