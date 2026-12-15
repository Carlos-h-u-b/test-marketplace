using Velas.Imagens.Contratos;

namespace Velas.Infrastructure.Imagens;

/// <summary>
/// Seção "Imagens" da loja. Nunca no appsettings.json: user-secrets em desenvolvimento,
/// variáveis de ambiente em produção (Imagens__EnderecoInterno, Imagens__EnderecoPublico, Imagens__Segredo).
/// </summary>
public sealed class OpcoesDoServicoDeImagens
{
    /// <summary>API interna, só na rede Docker. Ex.: http://imagens:8081.</summary>
    public string? EnderecoInterno { get; set; }

    /// <summary>Endereço público das fotos. Ex.: https://img.minhaloja.com.br (enquanto não há domínio, o da VPS).</summary>
    public string? EnderecoPublico { get; set; }

    /// <summary>Mesmo segredo configurado no serviço de imagens (Base64, 32 bytes ou mais).</summary>
    public string? Segredo { get; set; }

    public bool Completo =>
        !string.IsNullOrWhiteSpace(EnderecoInterno) && !string.IsNullOrWhiteSpace(EnderecoPublico) && !string.IsNullOrWhiteSpace(Segredo);

    /// <summary>Valida tudo na inicialização: configuração errada derruba a loja em vez de falhar no primeiro envio.</summary>
    public (Uri Interno, Uri Publico, byte[] Segredo) Validar()
    {
        if (!Uri.TryCreate(EnderecoInterno, UriKind.Absolute, out var interno) || interno.Scheme is not ("http" or "https") ||
            !string.IsNullOrEmpty(interno.UserInfo) || interno.AbsolutePath != "/" || !string.IsNullOrEmpty(interno.Query))
        {
            throw new InvalidOperationException("Imagens:EnderecoInterno inválido (ex.: http://imagens:8081).");
        }
        if (!Uri.TryCreate(EnderecoPublico, UriKind.Absolute, out var publico) || publico.Scheme is not ("http" or "https") ||
            !string.IsNullOrEmpty(publico.UserInfo) || !string.IsNullOrEmpty(publico.Query))
        {
            throw new InvalidOperationException("Imagens:EnderecoPublico inválido (ex.: https://img.minhaloja.com.br).");
        }
        return (interno, publico, AssinaturaInterna.LerSegredo(Segredo, "Imagens:Segredo"));
    }

    /// <summary>Origem (esquema + host + porta) do endereço público, para a CSP; null se não configurado.</summary>
    public string? OrigemPublica() =>
        Completo && Uri.TryCreate(EnderecoPublico, UriKind.Absolute, out var u) ? u.GetLeftPart(UriPartial.Authority) : null;
}
