using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class RegrasPorClienteFinal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_regras_forma_pagamento_ClienteId_CnpjFornecedor",
                table: "regras_forma_pagamento");

            migrationBuilder.DropIndex(
                name: "IX_regras_categoria_ClienteId_CnpjFornecedor",
                table: "regras_categoria");

            migrationBuilder.AddColumn<int>(
                name: "ClienteFinalId",
                table: "regras_forma_pagamento",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClienteFinalId",
                table: "regras_categoria",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CategoriaPadrao",
                table: "clientes_finais",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FormaPagamentoPadrao",
                table: "clientes_finais",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_regras_forma_pagamento_ClienteFinalId_CnpjFornecedor",
                table: "regras_forma_pagamento",
                columns: new[] { "ClienteFinalId", "CnpjFornecedor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_regras_forma_pagamento_ClienteId_CnpjFornecedor",
                table: "regras_forma_pagamento",
                columns: new[] { "ClienteId", "CnpjFornecedor" },
                unique: true,
                filter: "\"ClienteFinalId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_regras_categoria_ClienteFinalId_CnpjFornecedor",
                table: "regras_categoria",
                columns: new[] { "ClienteFinalId", "CnpjFornecedor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_regras_categoria_ClienteId_CnpjFornecedor",
                table: "regras_categoria",
                columns: new[] { "ClienteId", "CnpjFornecedor" },
                unique: true,
                filter: "\"ClienteFinalId\" IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_regras_categoria_clientes_finais_ClienteFinalId",
                table: "regras_categoria",
                column: "ClienteFinalId",
                principalTable: "clientes_finais",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_regras_forma_pagamento_clientes_finais_ClienteFinalId",
                table: "regras_forma_pagamento",
                column: "ClienteFinalId",
                principalTable: "clientes_finais",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_regras_categoria_clientes_finais_ClienteFinalId",
                table: "regras_categoria");

            migrationBuilder.DropForeignKey(
                name: "FK_regras_forma_pagamento_clientes_finais_ClienteFinalId",
                table: "regras_forma_pagamento");

            migrationBuilder.DropIndex(
                name: "IX_regras_forma_pagamento_ClienteFinalId_CnpjFornecedor",
                table: "regras_forma_pagamento");

            migrationBuilder.DropIndex(
                name: "IX_regras_forma_pagamento_ClienteId_CnpjFornecedor",
                table: "regras_forma_pagamento");

            migrationBuilder.DropIndex(
                name: "IX_regras_categoria_ClienteFinalId_CnpjFornecedor",
                table: "regras_categoria");

            migrationBuilder.DropIndex(
                name: "IX_regras_categoria_ClienteId_CnpjFornecedor",
                table: "regras_categoria");

            migrationBuilder.DropColumn(
                name: "ClienteFinalId",
                table: "regras_forma_pagamento");

            migrationBuilder.DropColumn(
                name: "ClienteFinalId",
                table: "regras_categoria");

            migrationBuilder.DropColumn(
                name: "CategoriaPadrao",
                table: "clientes_finais");

            migrationBuilder.DropColumn(
                name: "FormaPagamentoPadrao",
                table: "clientes_finais");

            migrationBuilder.CreateIndex(
                name: "IX_regras_forma_pagamento_ClienteId_CnpjFornecedor",
                table: "regras_forma_pagamento",
                columns: new[] { "ClienteId", "CnpjFornecedor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_regras_categoria_ClienteId_CnpjFornecedor",
                table: "regras_categoria",
                columns: new[] { "ClienteId", "CnpjFornecedor" },
                unique: true);
        }
    }
}
