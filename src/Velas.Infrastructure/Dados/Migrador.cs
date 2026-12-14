using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Velas.Infrastructure.Dados;

/// <summary>
/// Aplica as migrações com o usuário <b>migrador</b> (dono do esquema). A aplicação web nunca roda
/// migrações: o usuário dela não tem permissão de criar ou alterar tabelas.
/// Uso: <c>dotnet Velas.Web.dll migrar</c> com <c>ConnectionStrings__VelasMigracoes</c> definida.
/// </summary>
public static class Migrador
{
    public const string NomeDaConexao = "VelasMigracoes";

    public static async Task ExecutarAsync(IConfiguration configuracao, bool exigirTls, CancellationToken ct = default)
    {
        var conexao = ConexaoSegura.Preparar(configuracao.GetConnectionString(NomeDaConexao), exigirTls, NomeDaConexao);
        var opcoes = new DbContextOptionsBuilder<VelasDbContext>();
        ConfiguracaoDoBanco.ConfigurarAvulso(opcoes, conexao);

        await using var contexto = new VelasDbContext(opcoes.Options);
        await contexto.Database.MigrateAsync(ct);
    }
}
