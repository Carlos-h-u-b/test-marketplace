using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Velas.Infrastructure.Dados.Migracoes
{
    /// <inheritdoc />
    public partial class PainelCatalogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auditoria",
                schema: "loja",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    acao = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    entidade = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    entidade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    detalhes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auditoria", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_criado_em",
                schema: "loja",
                table: "auditoria",
                column: "criado_em");

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_entidade_entidade_id",
                schema: "loja",
                table: "auditoria",
                columns: new[] { "entidade", "entidade_id" });

            // Auditoria é só de inclusão: a aplicação pode gravar e ler, nunca alterar ou apagar.
            // (Os papéis vêm de deploy/postgres/papeis.sql; o bloco ignora bancos sem eles.)
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'velas_app') THEN
                        REVOKE UPDATE, DELETE, TRUNCATE ON loja.auditoria FROM velas_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria",
                schema: "loja");
        }
    }
}
