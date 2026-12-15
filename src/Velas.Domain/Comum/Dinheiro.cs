using System.Globalization;

namespace Velas.Domain.Comum;

/// <summary>Conversão entre centavos (como guardamos) e texto em reais (como o admin digita e lê).</summary>
public static class Dinheiro
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Máximo aceito: R$ 100.000,00 por item (evita erro de digitação e estouro de inteiro).</summary>
    public const int MaximoCentavos = 10_000_000;

    /// <summary>"59,90", "59.90", "R$ 1.234,50" → centavos. Retorna null se inválido.</summary>
    public static int? ParaCentavos(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        var limpo = texto.Replace("R$", "", StringComparison.OrdinalIgnoreCase).Trim();
        // Aceita ponto como separador decimal se não houver vírgula ("59.90").
        if (!limpo.Contains(',', StringComparison.Ordinal) && limpo.Count(c => c == '.') == 1 && limpo.IndexOf('.', StringComparison.Ordinal) >= limpo.Length - 3)
        {
            limpo = limpo.Replace('.', ',');
        }

        if (!decimal.TryParse(limpo, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, PtBr, out var reais) ||
            decimal.Round(reais, 2) != reais)
        {
            return null;
        }

        var centavos = reais * 100;
        return centavos is > 0 and <= MaximoCentavos ? (int)centavos : null;
    }

    public static string Formatar(int centavos) => (centavos / 100m).ToString("C", PtBr);

    public static string ParaEdicao(int centavos) => (centavos / 100m).ToString("0.00", PtBr);
}
