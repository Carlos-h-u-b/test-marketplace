using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Velas.Infrastructure.Identidade;
using Velas.Web.Seguranca;

namespace Velas.IntegrationTests;

[Collection(ColecaoDoBanco.Nome)]
public sealed class LoginTests : IDisposable
{
    private readonly FabricaDaLoja _fabrica;
    private readonly HttpClient _cliente;

    public LoginTests(BancoDeTeste banco)
    {
        _fabrica = new FabricaDaLoja(banco);
        _cliente = _fabrica.ClienteHttps();
    }

    [Fact]
    public async Task Login_correto_cria_cookie_de_sessao_host_only_seguro_e_httponly()
    {
        var usuario = await Navegador.CriarUsuario(_fabrica.Services);

        using var resposta = await Navegador.Entrar(_cliente, usuario.Email!, Navegador.SenhaValida);

        var cookie = Navegador.Cookie(resposta, "__Host-velas-sessao")?.ToLowerInvariant();
        Assert.NotNull(cookie);
        Assert.Contains("; secure", cookie, StringComparison.Ordinal);
        Assert.Contains("; httponly", cookie, StringComparison.Ordinal);
        Assert.Contains("; samesite=lax", cookie, StringComparison.Ordinal);
        Assert.Contains("; path=/", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain("domain=", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cinco_senhas_erradas_bloqueiam_a_conta_mesmo_para_a_senha_certa()
    {
        var usuario = await Navegador.CriarUsuario(_fabrica.Services);

        for (var i = 0; i < 5; i++)
        {
            using var erro = await Navegador.Entrar(_cliente, usuario.Email!, "Senha-Errada-123");
            Assert.Null(Navegador.Cookie(erro, "__Host-velas-sessao"));
        }

        using var certa = await Navegador.Entrar(_cliente, usuario.Email!, Navegador.SenhaValida);
        Assert.Null(Navegador.Cookie(certa, "__Host-velas-sessao"));
        Assert.Contains("Account/Lockout", certa.Headers.Location?.ToString() ?? "", StringComparison.Ordinal);

        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        Assert.True(await usuarios.IsLockedOutAsync((await usuarios.FindByIdAsync(usuario.Id.ToString()))!));
    }

    [Fact]
    public async Task Conta_sem_email_confirmado_nao_entra()
    {
        var usuario = await Navegador.CriarUsuario(_fabrica.Services, emailConfirmado: false);

        using var resposta = await Navegador.Entrar(_cliente, usuario.Email!, Navegador.SenhaValida);

        Assert.Null(Navegador.Cookie(resposta, "__Host-velas-sessao"));
    }

    [Fact]
    public async Task Email_inexistente_e_senha_errada_recebem_a_mesma_mensagem()
    {
        var usuario = await Navegador.CriarUsuario(_fabrica.Services);

        using var inexistente = await Navegador.Entrar(_cliente, "ninguem@exemplo.com", "Senha-Errada-123");
        using var senhaErrada = await Navegador.Entrar(_cliente, usuario.Email!, "Senha-Errada-123");

        Assert.Equal(inexistente.StatusCode, senhaErrada.StatusCode);
        Assert.Contains("Invalid login attempt", await inexistente.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Contains("Invalid login attempt", await senhaErrada.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Excesso_de_tentativas_de_login_do_mesmo_ip_recebe_429_mas_abrir_a_pagina_nao_conta()
    {
        for (var i = 0; i < 15; i++)
        {
            using var get = await _cliente.GetAsync(new Uri("/Account/Login", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        }

        var codigos = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
        {
            using var post = await Navegador.Entrar(_cliente, $"x{i}@exemplo.com", "Senha-Errada-123");
            codigos.Add(post.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, codigos[^1]);
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, codigos.Take(10));
    }

    [Fact]
    public async Task Logout_sem_token_antiforgery_e_recusado()
    {
        using var corpo = new FormUrlEncodedContent(new Dictionary<string, string> { ["ReturnUrl"] = "/" });

        using var resposta = await _cliente.PostAsync(new Uri("/Account/Logout", UriKind.Relative), corpo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Em_producao_a_confirmacao_de_cadastro_nunca_mostra_link()
    {
        var usuario = await Navegador.CriarUsuario(_fabrica.Services, emailConfirmado: false);

        using var resposta = await _cliente.GetAsync(new Uri($"/Account/RegisterConfirmation?email={Uri.EscapeDataString(usuario.Email!)}", UriKind.Relative));
        var html = await resposta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.DoesNotContain("ConfirmEmail", html, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _cliente.Dispose();
        _fabrica.Dispose();
    }
}
