using System.Text.RegularExpressions;
using Velas.Domain.Comum;

namespace Velas.Domain.Catalogo;

/// <summary>Foto de uma vela. O arquivo fica no serviço de imagens; aqui só o id e os dados da loja.</summary>
public sealed partial class ImagemVela : Entidade
{
    private ImagemVela() { IdExterno = null!; TextoAlternativo = null!; }

    internal ImagemVela(Guid velaId, string idExterno, string textoAlternativo, int ordem)
    {
        VelaId = velaId;
        IdExterno = IdValido(idExterno)
            ? idExterno
            : throw new ArgumentException("Identificador de foto inválido.", nameof(idExterno));
        TextoAlternativo = Garantir.TextoObrigatorio(textoAlternativo, Limites.TextoAlternativo, nameof(textoAlternativo));
        Ordem = Garantir.NaoNegativo(ordem, nameof(ordem));
    }

    public Guid VelaId { get; private set; }

    /// <summary>Id da foto no serviço de imagens: 32 hexadecimais. As URLs são montadas a partir dele.</summary>
    public string IdExterno { get; private set; }

    /// <summary>Descrição da foto para leitores de tela e buscadores.</summary>
    public string TextoAlternativo { get; private set; }
    public int Ordem { get; private set; }

    public void AlterarTextoAlternativo(string texto) =>
        TextoAlternativo = Garantir.TextoObrigatorio(texto, Limites.TextoAlternativo, "textoAlternativo");

    internal void DefinirOrdem(int ordem) => Ordem = Garantir.NaoNegativo(ordem, nameof(ordem));

    public static bool IdValido(string? id) => id is not null && FormatoDoId().IsMatch(id);

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex FormatoDoId();
}
