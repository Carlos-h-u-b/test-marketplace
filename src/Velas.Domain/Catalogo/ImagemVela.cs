using Velas.Domain.Comum;

namespace Velas.Domain.Catalogo;

public sealed class ImagemVela : Entidade
{
    private ImagemVela() { Url = null!; IdExterno = null!; TextoAlternativo = null!; }

    internal ImagemVela(Guid velaId, string url, string idExterno, string textoAlternativo, int ordem)
    {
        VelaId = velaId;
        Url = UrlHttps(url);
        IdExterno = Garantir.TextoObrigatorio(idExterno, Limites.IdExterno, nameof(idExterno));
        TextoAlternativo = Garantir.TextoObrigatorio(textoAlternativo, Limites.TextoAlternativo, nameof(textoAlternativo));
        Ordem = Garantir.NaoNegativo(ordem, nameof(ordem));
    }

    public Guid VelaId { get; private set; }

    /// <summary>Sempre uma URL absoluta HTTPS (CDN de imagens); nunca caminho local nem javascript:.</summary>
    public string Url { get; private set; }

    /// <summary>Identificador da foto no serviço de imagens (para poder apagá-la de lá).</summary>
    public string IdExterno { get; private set; }

    /// <summary>Descrição da foto para leitores de tela e buscadores.</summary>
    public string TextoAlternativo { get; private set; }
    public int Ordem { get; private set; }

    public void AlterarTextoAlternativo(string texto) =>
        TextoAlternativo = Garantir.TextoObrigatorio(texto, Limites.TextoAlternativo, "textoAlternativo");

    internal void DefinirOrdem(int ordem) => Ordem = Garantir.NaoNegativo(ordem, nameof(ordem));

    private static string UrlHttps(string url)
    {
        var texto = Garantir.TextoObrigatorio(url, Limites.Url, nameof(url));
        if (!Uri.TryCreate(texto, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("A imagem precisa de uma URL HTTPS absoluta.", nameof(url));
        }
        return uri.AbsoluteUri;
    }
}
