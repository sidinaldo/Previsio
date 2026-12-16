using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class CaixaPrevisioNasConfiguracoesSaas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A caixa salva pela tela passa para configuracoes_saas (chaves CaixaPrevisio:*), como as outras
            // seções. Senha e token já estão protegidos com o mesmo protetor: são copiados como estão.
            migrationBuilder.Sql(@"
INSERT INTO configuracoes_saas (""Chave"", ""Valor"", ""Protegido"", ""AlteradaEm"")
SELECT v.chave, v.valor, v.protegido, c.""ConfiguracaoAlteradaEm""
FROM caixa_previsio c
CROSS JOIN LATERAL (VALUES
    ('CaixaPrevisio:Endereco', c.""Endereco"", FALSE),
    ('CaixaPrevisio:Host', c.""Host"", FALSE),
    ('CaixaPrevisio:Porta', c.""Porta""::text, FALSE),
    ('CaixaPrevisio:Ssl', CASE WHEN c.""Ssl"" THEN 'true' ELSE 'false' END, FALSE),
    ('CaixaPrevisio:Usuario', c.""Usuario"", FALSE),
    ('CaixaPrevisio:Senha', c.""SenhaProtegida"", TRUE),
    ('CaixaPrevisio:TokenEntrada', c.""TokenEntradaProtegido"", TRUE)
) AS v(chave, valor, protegido)
WHERE c.""ConfiguracaoAlteradaEm"" IS NOT NULL
ON CONFLICT (""Chave"") DO NOTHING;");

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
                name: "TokenEntradaProtegido",
                table: "caixa_previsio");

            migrationBuilder.DropColumn(
                name: "Usuario",
                table: "caixa_previsio");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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
                defaultValue: 0);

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
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TokenEntradaProtegido",
                table: "caixa_previsio",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Usuario",
                table: "caixa_previsio",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(@"
UPDATE caixa_previsio c SET
    ""Endereco"" = COALESCE((SELECT ""Valor"" FROM configuracoes_saas WHERE ""Chave"" = 'CaixaPrevisio:Endereco'), ''),
    ""Host"" = COALESCE((SELECT ""Valor"" FROM configuracoes_saas WHERE ""Chave"" = 'CaixaPrevisio:Host'), ''),
    ""Porta"" = COALESCE((SELECT ""Valor"" FROM configuracoes_saas WHERE ""Chave"" = 'CaixaPrevisio:Porta')::integer, 993),
    ""Ssl"" = COALESCE((SELECT ""Valor"" FROM configuracoes_saas WHERE ""Chave"" = 'CaixaPrevisio:Ssl') <> 'false', TRUE),
    ""Usuario"" = COALESCE((SELECT ""Valor"" FROM configuracoes_saas WHERE ""Chave"" = 'CaixaPrevisio:Usuario'), ''),
    ""SenhaProtegida"" = COALESCE((SELECT ""Valor"" FROM configuracoes_saas WHERE ""Chave"" = 'CaixaPrevisio:Senha'), ''),
    ""TokenEntradaProtegido"" = COALESCE((SELECT ""Valor"" FROM configuracoes_saas WHERE ""Chave"" = 'CaixaPrevisio:TokenEntrada'), ''),
    ""ConfiguracaoAlteradaEm"" = (SELECT MAX(""AlteradaEm"") FROM configuracoes_saas WHERE ""Chave"" LIKE 'CaixaPrevisio:%');
DELETE FROM configuracoes_saas WHERE ""Chave"" LIKE 'CaixaPrevisio:%';");
        }
    }
}
