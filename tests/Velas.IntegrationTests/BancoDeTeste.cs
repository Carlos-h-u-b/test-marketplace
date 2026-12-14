using Microsoft.Extensions.Configuration;
using DotNet.Testcontainers.Builders;
using Npgsql;
using Testcontainers.PostgreSql;
using Velas.Infrastructure.Dados;

namespace Velas.IntegrationTests;

/// <summary>
/// PostgreSQL real em contêiner, configurado exatamente como em produção:
/// papéis criados por deploy/postgres/papeis.sql e migrações aplicadas pelo usuário migrador.
/// </summary>
public sealed class BancoDeTeste : IAsyncLifetime
{
    private const string Banco = "velas";
    private const string SenhaMigrador = "senha-migrador-teste";
    private const string SenhaApp = "senha-app-teste";

    private readonly PostgreSqlContainer _contêiner = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase(Banco)
        .WithUsername("velas_admin")
        .WithPassword("senha-admin-teste")
        .WithResourceMapping(File.ReadAllBytes("papeis.sql"), FilePath.Of("/scripts/papeis.sql"))
        .Build();

    public string ConexaoAdmin => _contêiner.GetConnectionString();

    public string ConexaoApp => ComUsuario("velas_app", SenhaApp);

    public string ConexaoMigrador => ComUsuario("velas_migrador", SenhaMigrador);

    public async Task InitializeAsync()
    {
        await _contêiner.StartAsync();

        var resultado = await _contêiner.ExecAsync(
        [
            "psql", "-U", "velas_admin", "-d", Banco,
            "-v", $"banco={Banco}", "-v", $"senha_migrador={SenhaMigrador}", "-v", $"senha_app={SenhaApp}",
            "-f", "/scripts/papeis.sql",
        ]);
        if (resultado.ExitCode != 0)
        {
            throw new InvalidOperationException("Falha ao criar os papéis: " + resultado.Stderr);
        }

        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{Migrador.NomeDaConexao}"] = ConexaoMigrador,
            })
            .Build();
        await Migrador.ExecutarAsync(configuracao, exigirTls: true);
    }

    public Task DisposeAsync() => _contêiner.DisposeAsync().AsTask();

    private string ComUsuario(string usuario, string senha) =>
        new NpgsqlConnectionStringBuilder(ConexaoAdmin) { Username = usuario, Password = senha }.ConnectionString;
}

[CollectionDefinition(Nome)]
public sealed class ColecaoDoBanco : ICollectionFixture<BancoDeTeste>
{
    public const string Nome = "banco";
}
