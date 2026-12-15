using Npgsql;

namespace Velas.IntegrationTests;

/// <summary>
/// Garante que o usuário da aplicação tem o mínimo de privilégios: lê e grava dados,
/// mas não consegue alterar a estrutura do banco, apagar tabelas inteiras nem ver o que não é dele.
/// Se alguém invadir a aplicação, o estrago possível no banco fica limitado a isso.
/// </summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class PrivilegiosDoBancoTests
{
    private readonly BancoDeTeste _banco;

    public PrivilegiosDoBancoTests(BancoDeTeste banco) => _banco = banco;

    [Theory]
    [InlineData("CREATE TABLE loja.invasor (id int)")]
    [InlineData("CREATE TABLE public.invasor (id int)")]
    [InlineData("DROP TABLE loja.velas")]
    [InlineData("TRUNCATE loja.categorias")]
    [InlineData("ALTER TABLE loja.velas ADD COLUMN x int")]
    [InlineData("ALTER TABLE loja.variacoes_vela DROP CONSTRAINT ck_variacoes_estoque")]
    [InlineData("CREATE SCHEMA invasor")]
    [InlineData("CREATE ROLE invasor")]
    [InlineData("SELECT * FROM loja.__ef_migracoes")]
    [InlineData("DELETE FROM loja.__ef_migracoes")]
    [InlineData("CREATE FUNCTION loja.f() RETURNS int AS 'SELECT 1' LANGUAGE sql")]
    [InlineData("COPY loja.velas TO '/tmp/vazamento.csv'")]
    [InlineData("SELECT pg_read_file('/etc/passwd')")]
    [InlineData("UPDATE loja.auditoria SET acao = 'apagado'")]
    [InlineData("DELETE FROM loja.auditoria")]
    [InlineData("TRUNCATE loja.auditoria")]
    public async Task Usuario_da_aplicacao_nao_pode(string sql)
    {
        var erro = await Assert.ThrowsAsync<PostgresException>(() => Executar(_banco.ConexaoApp, sql));

        // 42501 = insufficient_privilege; 42P01 também aceito se a tabela não é nem visível.
        Assert.Contains(erro.SqlState, new[] { PostgresErrorCodes.InsufficientPrivilege, PostgresErrorCodes.UndefinedTable });
    }

    [Theory]
    [InlineData("SELECT count(*) FROM loja.velas")]
    [InlineData("SELECT count(*) FROM loja.chaves_data_protection")]
    public async Task Usuario_da_aplicacao_le_os_dados_da_loja(string sql) =>
        await Executar(_banco.ConexaoApp, sql);

    [Fact]
    public async Task Usuario_da_aplicacao_nao_e_superusuario_e_tem_timeout()
    {
        await using var conexao = new NpgsqlConnection(_banco.ConexaoApp);
        await conexao.OpenAsync();

        await using var cmd = new NpgsqlCommand(
            "SELECT rolsuper, rolcreaterole, rolcreatedb, current_setting('statement_timeout') FROM pg_roles WHERE rolname = current_user",
            conexao);
        await using var leitor = await cmd.ExecuteReaderAsync();
        Assert.True(await leitor.ReadAsync());
        Assert.False(leitor.GetBoolean(0));
        Assert.False(leitor.GetBoolean(1));
        Assert.False(leitor.GetBoolean(2));
        Assert.Equal("30s", leitor.GetString(3));
    }

    [Fact]
    public async Task Usuario_da_aplicacao_nao_consegue_repassar_acesso_a_terceiros()
    {
        // Sem "grant option", o PostgreSQL ignora o GRANT (só emite um aviso). Conferimos o efeito.
        await Executar(_banco.ConexaoApp, "GRANT SELECT ON loja.velas TO PUBLIC");

        await using var conexao = new NpgsqlConnection(_banco.ConexaoAdmin);
        await conexao.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT count(*) FROM information_schema.role_table_grants WHERE grantee = 'PUBLIC' AND table_schema = 'loja'",
            conexao);
        Assert.Equal(0L, await cmd.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Conexao_sem_senha_correta_e_recusada()
    {
        var conexao = new NpgsqlConnectionStringBuilder(_banco.ConexaoApp) { Password = "senha-errada" }.ConnectionString;

        var erro = await Assert.ThrowsAsync<PostgresException>(() => Executar(conexao, "SELECT 1"));

        Assert.Equal(PostgresErrorCodes.InvalidPassword, erro.SqlState);
    }

    private static async Task Executar(string stringDeConexao, string sql)
    {
        await using var conexao = new NpgsqlConnection(stringDeConexao);
        await conexao.OpenAsync();
#pragma warning disable CA2100 // SQL fixo dos próprios testes, sem entrada externa.
        await using var cmd = new NpgsqlCommand(sql, conexao);
#pragma warning restore CA2100
        await cmd.ExecuteNonQueryAsync();
    }
}
