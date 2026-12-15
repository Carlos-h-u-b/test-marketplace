using System.Net;
using Velas.Web.Seguranca;

namespace Velas.IntegrationTests;

[Collection(ColecaoDoBanco.Nome)]
public sealed class PainelAdminTests : IDisposable
{
    private readonly FabricaDaLoja _fabrica;
    private readonly HttpClient _cliente;

    public PainelAdminTests(BancoDeTeste banco)
    {
        _fabrica = new FabricaDaLoja(banco);
        _cliente = _fabrica.ClienteHttps();
    }

    [Fact]
    public async Task Visitante_e_mandado_para_o_login()
    {
        using var resposta = await _cliente.GetAsync(new Uri("/admin", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
        Assert.Contains("/Account/Login", resposta.Headers.Location?.ToString() ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cliente_comum_nao_acessa()
    {
        var usuario = await Navegador.CriarUsuario(_fabrica.Services);
        using var login = await Navegador.Entrar(_cliente, usuario.Email!, Navegador.SenhaValida);

        using var resposta = await _cliente.GetAsync(new Uri("/admin", UriKind.Relative));

        Assert.Contains("/Account/AccessDenied", resposta.Headers.Location?.ToString() ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Admin_que_entrou_so_com_senha_nao_acessa()
    {
        var admin = await Navegador.CriarUsuario(_fabrica.Services, admin: true);
        using var login = await Navegador.Entrar(_cliente, admin.Email!, Navegador.SenhaValida);
        Assert.NotNull(Navegador.Cookie(login, "__Host-velas-sessao"));

        using var resposta = await _cliente.GetAsync(new Uri("/admin", UriKind.Relative));

        Assert.Contains("/Account/AccessDenied", resposta.Headers.Location?.ToString() ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Admin_com_codigo_do_autenticador_acessa()
    {
        var admin = await Navegador.CriarUsuario(_fabrica.Services, admin: true, doisFatores: true);

        using var login = await Navegador.Entrar(_cliente, admin.Email!, Navegador.SenhaValida);
        Assert.Null(Navegador.Cookie(login, "__Host-velas-sessao")); // ainda falta o segundo fator
        Assert.Contains("LoginWith2fa", login.Headers.Location?.ToString() ?? "", StringComparison.Ordinal);

        var codigo = await Navegador.CodigoDoAutenticador(_fabrica.Services, admin);
        using var segundoFator = await Navegador.EnviarFormulario(_cliente, login.Headers.Location!.PathAndQuery, "login-with-2fa", new()
        {
            ["Input.TwoFactorCode"] = codigo,
        });
        Assert.NotNull(Navegador.Cookie(segundoFator, "__Host-velas-sessao"));

        using var painel = await _cliente.GetAsync(new Uri("/admin", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, painel.StatusCode);
        Assert.Contains("Painel da loja", await painel.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Comando_promover_admin_exige_email_confirmado()
    {
        var naoConfirmado = await Navegador.CriarUsuario(_fabrica.Services, emailConfirmado: false);
        var confirmado = await Navegador.CriarUsuario(_fabrica.Services);

        Assert.Equal(1, await AdministradorInicial.PromoverAsync(_fabrica.Services, naoConfirmado.Email!, TextWriter.Null));
        Assert.Equal(1, await AdministradorInicial.PromoverAsync(_fabrica.Services, "ninguem@exemplo.com", TextWriter.Null));
        Assert.Equal(0, await AdministradorInicial.PromoverAsync(_fabrica.Services, confirmado.Email!, TextWriter.Null));
    }

    public void Dispose()
    {
        _cliente.Dispose();
        _fabrica.Dispose();
    }
}
