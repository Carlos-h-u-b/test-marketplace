using Velas.Web.Seguranca;

namespace Velas.UnitTests;

public class PoliticaDeConteudoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nunca_permite_script_inline_nem_eval(bool desenvolvimento)
    {
        var csp = PoliticaDeConteudo.Montar(desenvolvimento);

        Assert.DoesNotContain("unsafe-inline", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("*", csp.Replace("localhost:*", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void Servico_de_imagens_so_e_liberado_para_imagens()
    {
        var diretivas = PoliticaDeConteudo.Montar(false, origensDeImagem: ["https://img.minhaloja.com.br"]).Split("; ");

        Assert.Contains("img-src 'self' data: https://img.minhaloja.com.br", diretivas);
        Assert.Single(diretivas, d => d.Contains("img.minhaloja", StringComparison.Ordinal));
    }

    [Fact]
    public void Painel_libera_so_estilo_inline_e_nunca_script()
    {
        var diretivas = PoliticaDeConteudo.Montar(desenvolvimento: false, estilosInline: true).Split("; ");

        Assert.Contains("style-src 'self' 'unsafe-inline'", diretivas);
        Assert.Contains("script-src 'self'", diretivas);
        Assert.Single(diretivas, d => d.Contains("unsafe-inline", StringComparison.Ordinal));
        Assert.DoesNotContain(diretivas, d => d.Contains("unsafe-eval", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("default-src 'self'")]
    [InlineData("script-src 'self'")]
    [InlineData("object-src 'none'")]
    [InlineData("frame-ancestors 'none'")]
    [InlineData("base-uri 'self'")]
    [InlineData("form-action 'self'")]
    [InlineData("connect-src 'self'")]
    [InlineData("upgrade-insecure-requests")]
    public void Producao_tem_as_diretivas_essenciais(string diretiva)
    {
        var diretivas = PoliticaDeConteudo.Montar(desenvolvimento: false).Split("; ");

        Assert.Contains(diretiva, diretivas);
    }

    [Fact]
    public void Desenvolvimento_libera_websocket_local_apenas_para_hot_reload()
    {
        var csp = PoliticaDeConteudo.Montar(desenvolvimento: true);

        Assert.Contains("connect-src 'self' ws://localhost:* wss://localhost:*", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("upgrade-insecure-requests", csp, StringComparison.Ordinal);
    }

    [Fact]
    public void Login_externo_libera_somente_o_provedor_no_form_action()
    {
        var diretivas = PoliticaDeConteudo.Montar(false, ["https://accounts.google.com"]).Split("; ");

        Assert.Contains("form-action 'self' https://accounts.google.com", diretivas);
        Assert.Contains("script-src 'self'", diretivas);
    }
}
