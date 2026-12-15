using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Velas.Infrastructure.Dados.Migracoes
{
    /// <inheritdoc />
    public partial class FotosDasVelas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_imagens_url_https",
                schema: "loja",
                table: "imagens_vela");

            migrationBuilder.DropColumn(
                name: "url",
                schema: "loja",
                table: "imagens_vela");

            migrationBuilder.AddColumn<string>(
                name: "id_externo",
                schema: "loja",
                table: "imagens_vela",
                type: "character(32)",
                fixedLength: true,
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_imagens_vela_id_externo",
                schema: "loja",
                table: "imagens_vela",
                column: "id_externo",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_imagens_id_externo",
                schema: "loja",
                table: "imagens_vela",
                sql: "id_externo ~ '^[0-9a-f]{32}$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_imagens_vela_id_externo",
                schema: "loja",
                table: "imagens_vela");

            migrationBuilder.DropCheckConstraint(
                name: "ck_imagens_id_externo",
                schema: "loja",
                table: "imagens_vela");

            migrationBuilder.DropColumn(
                name: "id_externo",
                schema: "loja",
                table: "imagens_vela");

            migrationBuilder.AddColumn<string>(
                name: "url",
                schema: "loja",
                table: "imagens_vela",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddCheckConstraint(
                name: "ck_imagens_url_https",
                schema: "loja",
                table: "imagens_vela",
                sql: "url LIKE 'https://%'");
        }
    }
}
