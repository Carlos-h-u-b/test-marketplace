using Velas.Infrastructure.Dados;

namespace Velas.UnitTests;

public class ConexaoSeguraTests
{
    [Theory]
    [InlineData("Host=db.exemplo.com;Database=velas;Username=app;Password=segredo")]
    [InlineData("Host=db.exemplo.com;Database=velas;Username=app;Password=segredo;SSL Mode=Disable")]
    [InlineData("Host=db.exemplo.com;Database=velas;Username=app;Password=segredo;SSL Mode=Require")]
    public void Producao_recusa_servidor_remoto_sem_tls_verificado(string conexao)
    {
        var erro = Assert.Throws<InvalidOperationException>(() => ConexaoSegura.Preparar(conexao, exigirTls: true, "Velas"));

        Assert.DoesNotContain("segredo", erro.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Host=db.exemplo.com;Database=velas;Username=app;Password=x;SSL Mode=VerifyFull")]
    [InlineData("Host=db.exemplo.com;Database=velas;Username=app;Password=x;SSL Mode=VerifyCA")]
    [InlineData("Host=localhost;Database=velas;Username=app;Password=x")]
    [InlineData("Host=127.0.0.1;Database=velas;Username=app;Password=x")]
    public void Aceita_tls_verificado_ou_conexao_local(string conexao) =>
        ConexaoSegura.Preparar(conexao, exigirTls: true, "Velas");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Falha_se_a_conexao_nao_estiver_configurada(string? conexao) =>
        Assert.Throws<InvalidOperationException>(() => ConexaoSegura.Preparar(conexao, exigirTls: false, "Velas"));

    [Fact]
    public void Desliga_detalhes_de_erro_e_limita_timeout_e_pool()
    {
        var resultado = ConexaoSegura.Preparar(
            "Host=localhost;Database=velas;Include Error Detail=true;Log Parameters=true;Command Timeout=0;Maximum Pool Size=500",
            exigirTls: true, "Velas");

        var csb = new Npgsql.NpgsqlConnectionStringBuilder(resultado);
        Assert.False(csb.IncludeErrorDetail);
        Assert.False(csb.LogParameters);
        Assert.Equal(30, csb.CommandTimeout);
        Assert.Equal(50, csb.MaxPoolSize);
    }
}
