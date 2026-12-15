using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using Velas.Application.Catalogo;
using Velas.Application.Comum;
using Velas.Web.Seguranca;

namespace Velas.Web.Components.Pages.Admin;

/// <summary>
/// Base das páginas do painel. Antes de cada alteração confere de novo se o usuário ainda
/// atende à política de admin (a tela é interativa e pode ficar aberta por muito tempo).
/// </summary>
public abstract class PaginaAdmin : ComponentBase
{
    [Inject] protected IServicoDeCatalogoAdmin Catalogo { get; set; } = default!;
    [Inject] protected NavigationManager Navegacao { get; set; } = default!;
    [Inject] protected ISnackbar Avisos { get; set; } = default!;
    [Inject] protected IDialogService Dialogos { get; set; } = default!;
    [Inject] private AuthenticationStateProvider Autenticacao { get; set; } = default!;
    [Inject] private IAuthorizationService Autorizacao { get; set; } = default!;

    protected bool Ocupado { get; private set; }

    /// <summary>Executa uma alteração: confere a permissão, mostra o resultado e devolve se deu certo.</summary>
    protected async Task<Resultado> Alterar(Func<Guid, Task<Resultado>> acao, string mensagemDeSucesso = "Alterações salvas.")
    {
        if (Ocupado)
        {
            return Resultado.Falha("Aguarde a operação anterior terminar.");
        }

        Ocupado = true;
        try
        {
            var usuario = (await Autenticacao.GetAuthenticationStateAsync()).User;
            var permitido = await Autorizacao.AuthorizeAsync(usuario, PoliticasDeAcesso.Admin);
            if (!permitido.Succeeded || !Guid.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId))
            {
                Navegacao.NavigateTo("Account/AccessDenied", forceLoad: true);
                return Resultado.Falha("Acesso negado.");
            }

            var resultado = await acao(adminId);
            if (resultado.Sucesso)
            {
                Avisos.Add(mensagemDeSucesso, Severity.Success);
            }
            else
            {
                Avisos.Add(resultado.Erro ?? "Não foi possível salvar.", Severity.Error);
            }
            return resultado;
        }
        finally
        {
            Ocupado = false;
        }
    }

    protected Task<bool?> Confirmar(string titulo, string mensagem, string botao = "Excluir") =>
        Dialogos.ShowMessageBoxAsync(titulo, mensagem, yesText: botao, cancelText: "Cancelar");
}
