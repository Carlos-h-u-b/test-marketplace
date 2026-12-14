using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Velas.Infrastructure.Dados;

public static class ConfiguracaoDoBanco
{
    /// <summary>Conexão usada pela aplicação: usuário com privilégio mínimo (só leitura/escrita de dados).</summary>
    public const string NomeDaConexao = "Velas";

    public static IServiceCollection AdicionarBanco(this IServiceCollection servicos, IConfiguration configuracao, bool exigirTls)
    {
        var conexao = ConexaoSegura.Preparar(configuracao.GetConnectionString(NomeDaConexao), exigirTls, NomeDaConexao);

        servicos.AddDbContext<VelasDbContext>(opcoes => Configurar(opcoes, conexao));

        // Chaves de criptografia de cookies/tokens persistidas no banco: sobrevivem a reinícios
        // e são compartilhadas entre instâncias. Em produção, proteja-as também em repouso
        // (Azure Key Vault ou certificado) — veja docs/seguranca.md.
        servicos.AddDataProtection()
            .SetApplicationName("Velas")
            .PersistKeysToDbContext<VelasDbContext>();

        return servicos;
    }

    internal static void Configurar(DbContextOptionsBuilder opcoes, string conexao) =>
        opcoes
            .UseNpgsql(conexao, npgsql =>
            {
                npgsql.MigrationsHistoryTable(VelasDbContext.TabelaDeMigracoes, VelasDbContext.Esquema);
                npgsql.MigrationsAssembly(typeof(VelasDbContext).Assembly.FullName);
            })
            .UseSnakeCaseNamingConvention()
            // Nunca registrar valores de parâmetros (podem conter dados pessoais).
            .EnableSensitiveDataLogging(false);
}
