using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Previsio.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlanosCobranca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CobrancaBloqueadaEm",
                table: "clientes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CobrancaBloqueioMotivo",
                table: "clientes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PlanoId",
                table: "clientes",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "eventos_gateway",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GatewayEventoId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    RecebidoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AssinaturaId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_eventos_gateway", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "planos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PrecoMensal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LimiteCnpjs = table.Column<int>(type: "integer", nullable: true),
                    LimiteUsuarios = table.Column<int>(type: "integer", nullable: true),
                    LimiteClientesFinais = table.Column<int>(type: "integer", nullable: true),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_planos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "assinaturas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    PlanoId = table.Column<int>(type: "integer", nullable: false),
                    GatewayClienteId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    GatewayAssinaturaId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PagadorDocumento = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: false),
                    PagadorEmail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Situacao = table.Column<int>(type: "integer", nullable: false),
                    InadimplenteDesde = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PagaAte = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CriadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CanceladaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assinaturas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assinaturas_clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_assinaturas_planos_PlanoId",
                        column: x => x.PlanoId,
                        principalTable: "planos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "faturas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AssinaturaId = table.Column<int>(type: "integer", nullable: false),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    GatewayCobrancaId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Vencimento = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Situacao = table.Column<int>(type: "integer", nullable: false),
                    PagaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LinkPagamento = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AtualizadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_faturas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_faturas_assinaturas_AssinaturaId",
                        column: x => x.AssinaturaId,
                        principalTable: "assinaturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "planos",
                columns: new[] { "Id", "Ativo", "CriadoEm", "LimiteClientesFinais", "LimiteCnpjs", "LimiteUsuarios", "Nome", "PrecoMensal" },
                values: new object[,]
                {
                    { 1, true, new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Utc), null, 3, null, "Até 3 CNPJs", 0m },
                    { 2, true, new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Utc), null, 10, null, "Até 10 CNPJs", 0m },
                    { 3, true, new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, "CNPJs sem limite", 0m }
                });

            migrationBuilder.CreateIndex(
                name: "IX_clientes_PlanoId",
                table: "clientes",
                column: "PlanoId");

            migrationBuilder.CreateIndex(
                name: "IX_assinaturas_ClienteId",
                table: "assinaturas",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_assinaturas_GatewayAssinaturaId",
                table: "assinaturas",
                column: "GatewayAssinaturaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_assinaturas_PlanoId",
                table: "assinaturas",
                column: "PlanoId");

            migrationBuilder.CreateIndex(
                name: "IX_eventos_gateway_GatewayEventoId",
                table: "eventos_gateway",
                column: "GatewayEventoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_faturas_AssinaturaId",
                table: "faturas",
                column: "AssinaturaId");

            migrationBuilder.CreateIndex(
                name: "IX_faturas_ClienteId_Vencimento",
                table: "faturas",
                columns: new[] { "ClienteId", "Vencimento" });

            migrationBuilder.CreateIndex(
                name: "IX_faturas_GatewayCobrancaId",
                table: "faturas",
                column: "GatewayCobrancaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_planos_Nome",
                table: "planos",
                column: "Nome",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_clientes_planos_PlanoId",
                table: "clientes",
                column: "PlanoId",
                principalTable: "planos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_clientes_planos_PlanoId",
                table: "clientes");

            migrationBuilder.DropTable(
                name: "eventos_gateway");

            migrationBuilder.DropTable(
                name: "faturas");

            migrationBuilder.DropTable(
                name: "assinaturas");

            migrationBuilder.DropTable(
                name: "planos");

            migrationBuilder.DropIndex(
                name: "IX_clientes_PlanoId",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "CobrancaBloqueadaEm",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "CobrancaBloqueioMotivo",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "PlanoId",
                table: "clientes");
        }
    }
}
