using System.Text.RegularExpressions;

namespace Velas.Imagens.Contratos;

/// <summary>Resposta do envio de uma foto.</summary>
public sealed record FotoArmazenada(string Id, int Largura, int Altura, long Bytes, string Sha256, IReadOnlyList<string> Versoes);

/// <summary>Item da listagem interna.</summary>
public sealed record FotoListada(string Id, DateTimeOffset CriadaEm, long Bytes, string Sha256);

public sealed record PaginaDeFotos(IReadOnlyList<FotoListada> Fotos, int Pagina, bool TemMais);

public sealed record UsoDoDisco(int Fotos, long BytesUsados, long BytesLivres, long BytesTotais)
{
    public double PercentualUsado => BytesTotais == 0 ? 0 : 100.0 * (BytesTotais - BytesLivres) / BytesTotais;
}

/// <summary>Versões fixas publicadas. O original nunca é publicado.</summary>
public static partial class Versoes
{
    public const string Mini = "mini";
    public const string Pequena = "p";
    public const string Media = "m";
    public const string Grande = "g";

    public static readonly IReadOnlyList<string> Publicas = [Mini, Pequena, Media, Grande];

    /// <summary>Id gerado pelo serviço: 32 caracteres hexadecimais minúsculos.</summary>
    public static bool IdValido(string? id) => id is not null && FormatoDoId().IsMatch(id);

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex FormatoDoId();
}
