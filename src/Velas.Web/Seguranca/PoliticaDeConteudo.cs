namespace Velas.Web.Seguranca;

/// <summary>
/// Monta o cabeçalho Content-Security-Policy (CSP).
/// </summary>
/// <remarks>
/// A política é restritiva por padrão: só recursos servidos pela própria loja, nenhum script
/// inline, nenhum <c>eval</c>, nenhuma incorporação da loja em iframes de terceiros.
/// Quando entrarem Mercado Pago, o serviço de imagens ou login com Google, cada origem nova deve ser
/// adicionada aqui de forma explícita e justificada em docs/seguranca.md.
/// </remarks>
internal static class PoliticaDeConteudo
{
    /// <param name="estilosInline">
    /// Só para o painel (/admin): o MudBlazor posiciona menus e popovers com atributos <c>style</c>.
    /// Scripts inline continuam proibidos; estilo inline não executa código.
    /// </param>
    /// <param name="origensDeImagem">Serviço de imagens próprio (Velas.Imagens), liberado só em <c>img-src</c>.</param>
    public static string Montar(
        bool desenvolvimento, IReadOnlyCollection<string>? destinosDeFormulario = null, bool estilosInline = false,
        IReadOnlyCollection<string>? origensDeImagem = null)
    {
        var diretivas = new List<string>
        {
            "default-src 'self'",
            "script-src 'self'",
            estilosInline ? "style-src 'self' 'unsafe-inline'" : "style-src 'self'",
            origensDeImagem is { Count: > 0 }
                ? "img-src 'self' data: " + string.Join(' ', origensDeImagem)
                : "img-src 'self' data:",
            "font-src 'self'",
            // Blazor Server usa WebSocket na mesma origem; 'self' cobre wss:// do próprio host.
            desenvolvimento
                ? "connect-src 'self' ws://localhost:* wss://localhost:*"
                : "connect-src 'self'",
            "object-src 'none'",
            "base-uri 'self'",
            // Formulários só enviam para a própria loja; o login externo precisa redirecionar ao provedor
            // (navegadores aplicam form-action também aos redirecionamentos depois do POST).
            destinosDeFormulario is { Count: > 0 }
                ? "form-action 'self' " + string.Join(' ', destinosDeFormulario)
                : "form-action 'self'",
            "frame-ancestors 'none'",
            "frame-src 'none'",
            "manifest-src 'self'",
            "worker-src 'self'",
        };

        if (!desenvolvimento)
        {
            diretivas.Add("upgrade-insecure-requests");
        }

        return string.Join("; ", diretivas);
    }
}
