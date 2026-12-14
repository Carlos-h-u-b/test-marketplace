using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Velas.Infrastructure.Identidade;

namespace Velas.IntegrationTests;

/// <summary>Ajuda os testes a preencher os formulários reais das telas de conta (com antiforgery).</summary>
internal static partial class Navegador
{
    public const string SenhaValida = "Vela-Lavanda-2026";

    public static async Task<HttpResponseMessage> EnviarFormulario(
        HttpClient cliente, string caminho, string formulario, Dictionary<string, string> campos)
    {
        using var pagina = await cliente.GetAsync(new Uri(caminho, UriKind.Relative));
        var html = await pagina.Content.ReadAsStringAsync();
        var token = TokenAntiforgery().Match(html);
        Assert.True(token.Success, $"Token antiforgery não encontrado em {caminho}.");

        var dados = new Dictionary<string, string>(campos)
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value),
            ["_handler"] = formulario,
        };
        using var corpo = new FormUrlEncodedContent(dados);
        return await cliente.PostAsync(new Uri(caminho, UriKind.Relative), corpo);
    }

    public static Task<HttpResponseMessage> Entrar(HttpClient cliente, string email, string senha) =>
        EnviarFormulario(cliente, "/Account/Login", "login", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = senha,
        });

    public static async Task<Usuario> CriarUsuario(
        IServiceProvider servicos, bool emailConfirmado = true, bool admin = false, bool doisFatores = false)
    {
        await using var escopo = servicos.CreateAsyncScope();
        var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var email = $"cliente-{Guid.NewGuid():N}@exemplo.com";
        var usuario = new Usuario { UserName = email, Email = email, EmailConfirmed = emailConfirmado };
        Garantir(await usuarios.CreateAsync(usuario, SenhaValida));

        if (admin)
        {
            var papeis = escopo.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            if (!await papeis.RoleExistsAsync(Papeis.Admin))
            {
                await papeis.CreateAsync(new IdentityRole<Guid>(Papeis.Admin));
            }
            Garantir(await usuarios.AddToRoleAsync(usuario, Papeis.Admin));
        }

        if (doisFatores)
        {
            Garantir(await usuarios.ResetAuthenticatorKeyAsync(usuario));
            Garantir(await usuarios.SetTwoFactorEnabledAsync(usuario, true));
        }

        return usuario;
    }

    public static async Task<string> CodigoDoAutenticador(IServiceProvider servicos, Usuario usuario)
    {
        await using var escopo = servicos.CreateAsyncScope();
        var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var chave = await usuarios.GetAuthenticatorKeyAsync(await usuarios.FindByIdAsync(usuario.Id.ToString()) ?? usuario);
        return Totp(Base32(chave!), DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
    }

    public static string? Cookie(HttpResponseMessage resposta, string nome) =>
        resposta.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.FirstOrDefault(c => c.StartsWith(nome + "=", StringComparison.Ordinal))
            : null;

    private static void Garantir(IdentityResult resultado) =>
        Assert.True(resultado.Succeeded, string.Join("; ", resultado.Errors.Select(e => e.Code)));

    // TOTP (RFC 6238) igual ao de um aplicativo autenticador.
    private static string Totp(byte[] chave, long contador)
    {
        var bytes = BitConverter.GetBytes(contador);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(bytes);
        }
#pragma warning disable CA5350 // HMAC-SHA1 é o algoritmo do padrão TOTP usado pelos autenticadores.
        var hash = HMACSHA1.HashData(chave, bytes);
#pragma warning restore CA5350
        var deslocamento = hash[^1] & 0x0F;
        var binario = ((hash[deslocamento] & 0x7F) << 24) | (hash[deslocamento + 1] << 16) | (hash[deslocamento + 2] << 8) | hash[deslocamento + 3];
        return (binario % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static byte[] Base32(string texto)
    {
        const string alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = 0;
        var valor = 0;
        var saida = new List<byte>();
        foreach (var c in texto.TrimEnd('=').ToUpperInvariant())
        {
            valor = (valor << 5) | alfabeto.IndexOf(c, StringComparison.Ordinal);
            bits += 5;
            if (bits >= 8)
            {
                saida.Add((byte)(valor >> (bits - 8)));
                bits -= 8;
            }
        }
        return [.. saida];
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenAntiforgery();
}
