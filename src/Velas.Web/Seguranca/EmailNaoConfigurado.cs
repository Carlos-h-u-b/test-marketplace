using Microsoft.AspNetCore.Identity;
using Velas.Infrastructure.Identidade;

namespace Velas.Web.Seguranca;

/// <summary>
/// Usado fora do desenvolvimento enquanto o provedor de e-mail (Resend/SendGrid) não é integrado.
/// Falha de propósito: sem e-mail real, não há como confirmar contas nem redefinir senhas com
/// segurança, então essas operações ficam indisponíveis em vez de exibir links na tela.
/// </summary>
internal sealed class EmailNaoConfigurado : IEmailSender<Usuario>
{
    private static Task Falhar() =>
        throw new InvalidOperationException("O envio de e-mails ainda não foi configurado neste ambiente.");

    public Task SendConfirmationLinkAsync(Usuario user, string email, string confirmationLink) => Falhar();

    public Task SendPasswordResetLinkAsync(Usuario user, string email, string resetLink) => Falhar();

    public Task SendPasswordResetCodeAsync(Usuario user, string email, string resetCode) => Falhar();
}
