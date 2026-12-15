using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Velas.Application.Catalogo;
using Velas.Infrastructure.Identidade;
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

    [Fact]
    public async Task Comando_promover_admin_pode_confirmar_o_email_quando_pedido()
    {
        var conta = await Navegador.CriarUsuario(_fabrica.Services, emailConfirmado: false);

        Assert.Equal(1, await AdministradorInicial.PromoverAsync(_fabrica.Services, "ninguem@exemplo.com", TextWriter.Null, confirmarEmail: true));
        Assert.Equal(0, await AdministradorInicial.PromoverAsync(_fabrica.Services, conta.Email!, TextWriter.Null, confirmarEmail: true));

        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var atualizado = await usuarios.FindByEmailAsync(conta.Email!);
        Assert.True(atualizado!.EmailConfirmed);
        Assert.True(await usuarios.IsInRoleAsync(atualizado, Papeis.Admin));
    }

    [Fact]
    public async Task Paginas_do_painel_mostram_o_catalogo_sem_cache_e_com_csp_propria()
    {
        var adminId = await EntrarComoAdmin();
        var nome = "Florais " + Guid.NewGuid().ToString("N")[..8];
        await using (var escopo = _fabrica.Services.CreateAsyncScope())
        {
            var catalogo = escopo.ServiceProvider.GetRequiredService<IServicoDeCatalogoAdmin>();
            Assert.True((await catalogo.SalvarCategoriaAsync(adminId, null, nome, null, 2)).Sucesso);
        }

        using var lista = await _cliente.GetAsync(new Uri("/admin/categorias", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Contains(nome, await lista.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.True(lista.Headers.CacheControl?.NoStore);
        Assert.Contains("noindex", string.Join(",", lista.Headers.GetValues("X-Robots-Tag")), StringComparison.Ordinal);

        // Só o painel libera estilos inline (MudBlazor); scripts inline continuam proibidos em todo lugar.
        var cspDoPainel = string.Join(";", lista.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("style-src 'self' 'unsafe-inline'", cspDoPainel, StringComparison.Ordinal);
        Assert.Contains("script-src 'self';", cspDoPainel, StringComparison.Ordinal);

        using var home = await _cliente.GetAsync(new Uri("/", UriKind.Relative));
        var cspDaLoja = string.Join(";", home.Headers.GetValues("Content-Security-Policy"));
        Assert.DoesNotContain("unsafe-inline", cspDaLoja, StringComparison.Ordinal);
        Assert.DoesNotContain("MudBlazor", await home.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var auditoria = await _cliente.GetAsync(new Uri("/admin/auditoria", UriKind.Relative));
        Assert.Contains($"nome: {nome}", await auditoria.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var fotos = await _cliente.GetAsync(new Uri("/admin/fotos", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, fotos.StatusCode);
        Assert.Contains("<title>Fotos</title>", await fotos.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/admin/velas")]
    [InlineData("/admin/aromas")]
    [InlineData("/admin/auditoria")]
    [InlineData("/admin/velas/nova")]
    [InlineData("/admin/fotos")]
    public async Task Paginas_do_painel_exigem_admin(string caminho)
    {
        var usuario = await Navegador.CriarUsuario(_fabrica.Services);
        using var login = await Navegador.Entrar(_cliente, usuario.Email!, Navegador.SenhaValida);

        using var resposta = await _cliente.GetAsync(new Uri(caminho, UriKind.Relative));

        Assert.Contains("/Account/AccessDenied", resposta.Headers.Location?.ToString() ?? "", StringComparison.Ordinal);
    }

    private async Task<Guid> EntrarComoAdmin()
    {
        var admin = await Navegador.CriarUsuario(_fabrica.Services, admin: true, doisFatores: true);
        using var login = await Navegador.Entrar(_cliente, admin.Email!, Navegador.SenhaValida);
        var codigo = await Navegador.CodigoDoAutenticador(_fabrica.Services, admin);
        using var segundoFator = await Navegador.EnviarFormulario(_cliente, login.Headers.Location!.PathAndQuery, "login-with-2fa", new()
        {
            ["Input.TwoFactorCode"] = codigo,
        });
        Assert.NotNull(Navegador.Cookie(segundoFator, "__Host-velas-sessao"));
        return admin.Id;
    }

    public void Dispose()
    {
        _cliente.Dispose();
        _fabrica.Dispose();
    }
}
