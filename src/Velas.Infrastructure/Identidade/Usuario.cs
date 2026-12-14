using Microsoft.AspNetCore.Identity;

namespace Velas.Infrastructure.Identidade;

/// <summary>
/// Conta de cliente ou administrador. Senha (hash PBKDF2), e-mail, 2FA, bloqueio e passkeys
/// são gerenciados pelo ASP.NET Core Identity.
/// </summary>
public sealed class Usuario : IdentityUser<Guid>
{
    public Usuario()
    {
        Id = Guid.CreateVersion7();
        SecurityStamp = Guid.NewGuid().ToString();
    }

    /// <summary>Nome de exibição. Marcado como dado pessoal (entra no download/exclusão da LGPD).</summary>
    [PersonalData]
    public string? Nome { get; set; }
}
