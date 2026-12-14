namespace Velas.IntegrationTests;

/// <summary>Cadastro roda em "Development" porque em produção o envio de e-mail ainda não existe (e falha de propósito).</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class CadastroTests : IDisposable
{
    private readonly FabricaDaLoja _fabrica;
    private readonly HttpClient _cliente;

    public CadastroTests(BancoDeTeste banco)
    {
        _fabrica = new FabricaDaLoja(banco) { Ambiente = "Development" };
        _cliente = _fabrica.ClienteHttps();
    }

    [Theory]
    [InlineData("Curta1A")]              // menos de 12 caracteres
    [InlineData("semmaiusculas123")]     // sem maiúscula
    [InlineData("SEMMINUSCULAS123")]     // sem minúscula
    [InlineData("SemNumerosAqui")]       // sem número
    [InlineData("Aaaaaaaaaaa1")]         // poucos caracteres diferentes
    public async Task Senha_fraca_e_recusada(string senha)
    {
        using var resposta = await Cadastrar($"novo-{Guid.NewGuid():N}@exemplo.com", senha);

        Assert.Null(resposta.Headers.Location);
    }

    [Fact]
    public async Task Email_ja_cadastrado_recebe_a_mesma_resposta_que_um_cadastro_novo()
    {
        var existente = await Navegador.CriarUsuario(_fabrica.Services);

        using var novo = await Cadastrar($"novo-{Guid.NewGuid():N}@exemplo.com", Navegador.SenhaValida);
        using var repetido = await Cadastrar(existente.Email!, Navegador.SenhaValida);

        Assert.Equal(novo.StatusCode, repetido.StatusCode);
        Assert.StartsWith("/Account/RegisterConfirmation", novo.Headers.Location?.PathAndQuery ?? "", StringComparison.Ordinal);
        Assert.StartsWith("/Account/RegisterConfirmation", repetido.Headers.Location?.PathAndQuery ?? "", StringComparison.Ordinal);
    }

    private Task<HttpResponseMessage> Cadastrar(string email, string senha) =>
        Navegador.EnviarFormulario(_cliente, "/Account/Register", "register", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = senha,
            ["Input.ConfirmPassword"] = senha,
        });

    public void Dispose()
    {
        _cliente.Dispose();
        _fabrica.Dispose();
    }
}
