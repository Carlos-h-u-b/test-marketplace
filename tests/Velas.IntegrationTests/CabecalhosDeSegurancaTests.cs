using System.Net;

namespace Velas.IntegrationTests;

[Collection(ColecaoDoBanco.Nome)]
public sealed class CabecalhosDeSegurancaTests : IDisposable
{
    private readonly HttpClient _cliente;

    private readonly FabricaDaLoja _fabricaPropria;

    public CabecalhosDeSegurancaTests(BancoDeTeste banco)
    {
        _fabricaPropria = new FabricaDaLoja(banco);
        _cliente = _fabricaPropria.ClienteHttps();
    }

    public void Dispose() => _fabricaPropria.Dispose();

    [Theory]
    [InlineData("/")]               // página Blazor
    [InlineData("/app.css")]        // arquivo estático
    [InlineData("/nao-existe")]     // 404
    [InlineData("/Account/Login")]  // tela de login
    public async Task Toda_resposta_tem_os_cabecalhos_de_seguranca(string caminho)
    {
        using var resposta = await _cliente.GetAsync(new Uri(caminho, UriKind.Relative));

        var h = resposta.Headers;
        Assert.Contains("frame-ancestors 'none'", Valor(h, "Content-Security-Policy"), StringComparison.Ordinal);
        Assert.Equal("nosniff", Valor(h, "X-Content-Type-Options"));
        Assert.Equal("DENY", Valor(h, "X-Frame-Options"));
        Assert.Equal("strict-origin-when-cross-origin", Valor(h, "Referrer-Policy"));
        Assert.Equal("same-origin", Valor(h, "Cross-Origin-Opener-Policy"));
        Assert.Contains("camera=()", Valor(h, "Permissions-Policy"), StringComparison.Ordinal);
        Assert.StartsWith("max-age=31536000", Valor(h, "Strict-Transport-Security"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nao_revela_o_servidor_nem_a_tecnologia()
    {
        using var resposta = await _cliente.GetAsync(new Uri("/", UriKind.Relative));

        Assert.False(resposta.Headers.Contains("Server"));
        Assert.False(resposta.Headers.Contains("X-Powered-By"));
        Assert.False(resposta.Headers.Contains("X-AspNet-Version"));
    }

    [Fact]
    public async Task Pagina_de_erro_404_nao_expoe_detalhes_internos()
    {
        using var resposta = await _cliente.GetAsync(new Uri("/nao-existe", UriKind.Relative));
        var html = await resposta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.DoesNotContain("Exception", html, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", html, StringComparison.Ordinal);
    }

    private static string Valor(System.Net.Http.Headers.HttpResponseHeaders h, string nome) =>
        h.TryGetValues(nome, out var valores) ? string.Join(",", valores) : "";
}
