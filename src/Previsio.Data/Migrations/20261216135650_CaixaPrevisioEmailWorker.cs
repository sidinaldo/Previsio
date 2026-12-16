using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class CaixaPrevisioEmailWorker : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TokenEntradaProtegido",
                table: "caixa_previsio",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "UltimaEntradaEm",
                table: "caixa_previsio",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TokenEntradaProtegido",
                table: "caixa_previsio");

            migrationBuilder.DropColumn(
                name: "UltimaEntradaEm",
                table: "caixa_previsio");
        }
    }
}
