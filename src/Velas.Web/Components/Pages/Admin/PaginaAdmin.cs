using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Velas.Application.Comum;

namespace Velas.Web.Components.Pages.Admin;

/// <summary>Base das páginas do painel: identifica o administrador e padroniza mensagens.</summary>
public abstract class PaginaAdmin : ComponentBase
{
    [CascadingParameter]
    protected HttpContext HttpContext { get; set; } = default!;

    [Inject]
    protected NavigationManager Navegacao { get; set; } = default!;

    /// <summary>Código da mensagem de sucesso após redirecionar (nunca texto livre vindo da URL).</summary>
    [SupplyParameterFromQuery(Name = "ok")]
    protected int? CodigoOk { get; set; }

    protected string? Erro { get; set; }

    protected string? Sucesso => CodigoOk switch
    {
        1 => "Alterações salvas.",
        2 => "Excluído.",
        _ => null,
    };

    /// <summary>ID do administrador logado (a política de acesso já garantiu papel ADMIN + 2FA).</summary>
    protected Guid AdminId =>
        Guid.Parse(HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Usuário sem identificador."));

    /// <summary>Post-redirect-get: em caso de sucesso volta para <paramref name="destino"/> com uma mensagem fixa.</summary>
    protected void Tratar(Resultado resultado, string destino, int codigo = 1)
    {
        if (resultado.Sucesso)
        {
            Navegacao.NavigateTo($"{destino}?ok={codigo}");
        }
        else
        {
            Erro = resultado.Erro;
        }
    }
}
