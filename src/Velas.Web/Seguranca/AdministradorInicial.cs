using Microsoft.AspNetCore.Identity;
using Velas.Infrastructure.Identidade;

namespace Velas.Web.Seguranca;

/// <summary>
/// Promove uma conta existente (e-mail já confirmado) a administradora. Não existe nenhuma tela
/// para isso: só quem tem acesso ao servidor/deploy consegue criar administradores.
/// Com <c>confirmarEmail</c>, quem opera o servidor atesta que o e-mail é seu: serve para o primeiro
/// administrador enquanto o envio de e-mails não está configurado em produção.
/// </summary>
internal static class AdministradorInicial
{
    public static async Task<int> PromoverAsync(IServiceProvider servicos, string email, TextWriter saida, bool confirmarEmail = false)
    {
        await using var escopo = servicos.CreateAsyncScope();
        var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var papeis = escopo.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        var usuario = await usuarios.FindByEmailAsync(email);
        if (usuario is not null && !usuario.EmailConfirmed && confirmarEmail)
        {
            usuario.EmailConfirmed = true;
            Verificar(await usuarios.UpdateAsync(usuario));
        }
        if (usuario is null || !usuario.EmailConfirmed)
        {
            await saida.WriteLineAsync("Conta não encontrada ou e-mail ainda não confirmado. Cadastre-se e confirme o e-mail antes.");
            return 1;
        }

        if (!await papeis.RoleExistsAsync(Papeis.Admin))
        {
            Verificar(await papeis.CreateAsync(new IdentityRole<Guid>(Papeis.Admin) { Id = Guid.CreateVersion7() }));
        }

        if (!await usuarios.IsInRoleAsync(usuario, Papeis.Admin))
        {
            Verificar(await usuarios.AddToRoleAsync(usuario, Papeis.Admin));
        }

        // Derruba sessões abertas para que o novo papel só valha num login novo, com 2FA.
        Verificar(await usuarios.UpdateSecurityStampAsync(usuario));

        await saida.WriteLineAsync(usuario.TwoFactorEnabled
            ? "Conta promovida a administradora."
            : "Conta promovida a administradora. Ative a autenticação em dois fatores em /Account/Manage/TwoFactorAuthentication: sem ela o painel /admin fica bloqueado.");
        return 0;
    }

    private static void Verificar(IdentityResult resultado)
    {
        if (!resultado.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", resultado.Errors.Select(e => e.Code)));
        }
    }
}
