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
            migrationBuilder.AddColumn<string>(
                name: "id_externo",
                schema: "loja",
                table: "imagens_vela",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_imagens_vela_id_externo",
                schema: "loja",
                table: "imagens_vela",
                column: "id_externo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_imagens_vela_id_externo",
                schema: "loja",
                table: "imagens_vela");

            migrationBuilder.DropColumn(
                name: "id_externo",
                schema: "loja",
                table: "imagens_vela");
        }
    }
}
