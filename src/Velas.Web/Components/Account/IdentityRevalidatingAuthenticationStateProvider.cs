using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Velas.Infrastructure.Identidade;

namespace Velas.Web.Components.Account;

// Revalida a sessão das telas interativas (hoje, só o painel /admin) a cada minuto:
// se a senha/2FA mudou (security stamp), a conta sumiu ou perdeu o papel ADMIN, a tela perde o acesso
// sem esperar o cookie expirar.
internal sealed class IdentityRevalidatingAuthenticationStateProvider(
        ILoggerFactory loggerFactory,
        IServiceScopeFactory scopeFactory,
        IOptions<IdentityOptions> options)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState, CancellationToken cancellationToken)
    {
        // Get the user manager from a new scope to ensure it fetches fresh data
        await using var scope = scopeFactory.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var principal = authenticationState.User;
        if (!await ValidateSecurityStampAsync(userManager, principal))
        {
            return false;
        }

        // Quem entrou como admin precisa continuar sendo admin.
        if (principal.IsInRole(Papeis.Admin))
        {
            var user = await userManager.GetUserAsync(principal);
            return user is not null && await userManager.IsInRoleAsync(user, Papeis.Admin);
        }

        return true;
    }

    private async Task<bool> ValidateSecurityStampAsync(UserManager<Usuario> userManager, ClaimsPrincipal principal)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return false;
        }
        else if (!userManager.SupportsUserSecurityStamp)
        {
            return true;
        }
        else
        {
            var principalStamp = principal.FindFirstValue(options.Value.ClaimsIdentity.SecurityStampClaimType);
            var userStamp = await userManager.GetSecurityStampAsync(user);
            return principalStamp == userStamp;
        }
    }
}
