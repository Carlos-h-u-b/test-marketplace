using System.Globalization;
using System.Text;

namespace Velas.Domain.Comum;

public static class Texto
{
    /// <summary>"Vela Aromática de Lavanda" → "vela-aromatica-de-lavanda".</summary>
    public static string Slugificar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return "";
        }

        var semAcento = new StringBuilder();
        foreach (var c in texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }
            semAcento.Append(c is >= 'a' and <= 'z' or >= '0' and <= '9' ? c : '-');
        }

        var slug = string.Join('-', semAcento.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length <= Limites.Slug ? slug : slug[..Limites.Slug].TrimEnd('-');
    }
}
