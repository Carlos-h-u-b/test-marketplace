using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Velas.Infrastructure.Dados.Migracoes
{
    /// <inheritdoc />
    public partial class CatalogoInicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "loja");

            migrationBuilder.CreateTable(
                name: "aromas",
                schema: "loja",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    familia = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_aromas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "categorias",
                schema: "loja",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    slug = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categorias", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "chaves_data_protection",
                schema: "loja",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    friendly_name = table.Column<string>(type: "text", nullable: true),
                    xml = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chaves_data_protection", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "velas",
                schema: "loja",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    slug = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    descricao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    tipo_cera = table.Column<int>(type: "integer", nullable: false),
                    destaque = table.Column<bool>(type: "boolean", nullable: false),
                    ativa = table.Column<bool>(type: "boolean", nullable: false),
                    nota_media_centesimos = table.Column<int>(type: "integer", nullable: false),
                    total_avaliacoes = table.Column<int>(type: "integer", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_velas", x => x.id);
                    table.CheckConstraint("ck_velas_nota", "nota_media_centesimos BETWEEN 0 AND 500");
                    table.CheckConstraint("ck_velas_total_avaliacoes", "total_avaliacoes >= 0");
                    table.ForeignKey(
                        name: "fk_velas_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalSchema: "loja",
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "imagens_vela",
                schema: "loja",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vela_id = table.Column<Guid>(type: "uuid", nullable: false),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    texto_alternativo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_imagens_vela", x => x.id);
                    table.CheckConstraint("ck_imagens_ordem", "ordem >= 0");
                    table.CheckConstraint("ck_imagens_url_https", "url LIKE 'https://%'");
                    table.ForeignKey(
                        name: "fk_imagens_vela_velas_vela_id",
                        column: x => x.vela_id,
                        principalSchema: "loja",
                        principalTable: "velas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "variacoes_vela",
                schema: "loja",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vela_id = table.Column<Guid>(type: "uuid", nullable: false),
                    aroma_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tamanho = table.Column<int>(type: "integer", nullable: false),
                    sku = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    preco_centavos = table.Column<int>(type: "integer", nullable: false),
                    estoque = table.Column<int>(type: "integer", nullable: false),
                    estoque_reservado = table.Column<int>(type: "integer", nullable: false),
                    estoque_minimo = table.Column<int>(type: "integer", nullable: false),
                    peso_gramas = table.Column<int>(type: "integer", nullable: false),
                    tempo_queima_horas = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_variacoes_vela", x => x.id);
                    table.CheckConstraint("ck_variacoes_estoque", "estoque >= 0 AND estoque_reservado >= 0 AND estoque_reservado <= estoque");
                    table.CheckConstraint("ck_variacoes_estoque_minimo", "estoque_minimo >= 0");
                    table.CheckConstraint("ck_variacoes_peso", "peso_gramas > 0");
                    table.CheckConstraint("ck_variacoes_preco", "preco_centavos > 0");
                    table.CheckConstraint("ck_variacoes_queima", "tempo_queima_horas >= 0");
                    table.CheckConstraint("ck_variacoes_tamanho", "tamanho BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "fk_variacoes_vela_aromas_aroma_id",
                        column: x => x.aroma_id,
                        principalSchema: "loja",
                        principalTable: "aromas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_variacoes_vela_velas_vela_id",
                        column: x => x.vela_id,
                        principalSchema: "loja",
                        principalTable: "velas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_aromas_nome",
                schema: "loja",
                table: "aromas",
                column: "nome",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_categorias_slug",
                schema: "loja",
                table: "categorias",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_imagens_vela_vela_id_ordem",
                schema: "loja",
                table: "imagens_vela",
                columns: new[] { "vela_id", "ordem" });

            migrationBuilder.CreateIndex(
                name: "ix_variacoes_vela_aroma_id",
                schema: "loja",
                table: "variacoes_vela",
                column: "aroma_id");

            migrationBuilder.CreateIndex(
                name: "ix_variacoes_vela_sku",
                schema: "loja",
                table: "variacoes_vela",
                column: "sku",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_variacoes_vela_vela_id_aroma_id_tamanho",
                schema: "loja",
                table: "variacoes_vela",
                columns: new[] { "vela_id", "aroma_id", "tamanho" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_velas_ativa_destaque",
                schema: "loja",
                table: "velas",
                columns: new[] { "ativa", "destaque" });

            migrationBuilder.CreateIndex(
                name: "ix_velas_categoria_id",
                schema: "loja",
                table: "velas",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_velas_slug",
                schema: "loja",
                table: "velas",
                column: "slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "chaves_data_protection",
                schema: "loja");

            migrationBuilder.DropTable(
                name: "imagens_vela",
                schema: "loja");

            migrationBuilder.DropTable(
                name: "variacoes_vela",
                schema: "loja");

            migrationBuilder.DropTable(
                name: "aromas",
                schema: "loja");

            migrationBuilder.DropTable(
                name: "velas",
                schema: "loja");

            migrationBuilder.DropTable(
                name: "categorias",
                schema: "loja");
        }
    }
}
