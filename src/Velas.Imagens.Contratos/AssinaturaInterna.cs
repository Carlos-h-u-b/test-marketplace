using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Velas.Imagens.Contratos;

/// <summary>
/// Assinatura das chamadas da loja à API interna do serviço de imagens (HMAC-SHA256).
/// </summary>
/// <remarks>
/// Texto assinado: <c>MÉTODO\ncaminho?consulta\ndata-unix\nsha256-do-corpo</c>.
/// A data limita o reaproveitamento de uma requisição capturada a <see cref="Validade"/>;
/// o hash do corpo impede trocar a foto mantendo a assinatura.
/// </remarks>
public static class AssinaturaInterna
{
    public const string CabecalhoData = "X-Velas-Data";
    public const string CabecalhoAssinatura = "X-Velas-Assinatura";
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(5);

    /// <summary>Segredo mínimo: 32 bytes (256 bits) em Base64.</summary>
    public const int TamanhoMinimoDoSegredo = 32;

    public static byte[] LerSegredo(string? base64, string nome)
    {
        byte[] segredo;
        try
        {
            segredo = Convert.FromBase64String(base64 ?? "");
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"{nome} precisa estar em Base64.");
        }
        return segredo.Length >= TamanhoMinimoDoSegredo
            ? segredo
            : throw new InvalidOperationException($"{nome} precisa ter pelo menos {TamanhoMinimoDoSegredo} bytes (gere com: openssl rand -base64 32).");
    }

    public static string Calcular(byte[] segredo, string metodo, string caminhoEConsulta, long dataUnix, ReadOnlySpan<byte> corpo)
    {
        var texto = string.Join('\n',
            metodo.ToUpperInvariant(),
            caminhoEConsulta,
            dataUnix.ToString(CultureInfo.InvariantCulture),
            Convert.ToHexStringLower(SHA256.HashData(corpo)));
        return Convert.ToHexStringLower(HMACSHA256.HashData(segredo, Encoding.UTF8.GetBytes(texto)));
    }

    /// <summary>Confere a assinatura em tempo constante contra um ou mais segredos válidos (troca sem parar o serviço).</summary>
    public static bool Conferir(
        IEnumerable<byte[]> segredos, string metodo, string caminhoEConsulta, string? data, string? assinatura,
        ReadOnlySpan<byte> corpo, DateTimeOffset agora)
    {
        if (!long.TryParse(data, NumberStyles.None, CultureInfo.InvariantCulture, out var dataUnix) ||
            string.IsNullOrEmpty(assinatura) || assinatura.Length != 64)
        {
            return false;
        }

        var diferenca = Math.Abs(agora.ToUnixTimeSeconds() - dataUnix);
        if (diferenca > Validade.TotalSeconds)
        {
            return false;
        }

        var recebida = Encoding.ASCII.GetBytes(assinatura);
        var valida = false;
        foreach (var segredo in segredos)
        {
            var esperada = Encoding.ASCII.GetBytes(Calcular(segredo, metodo, caminhoEConsulta, dataUnix, corpo));
            valida |= CryptographicOperations.FixedTimeEquals(esperada, recebida);
        }
        return valida;
    }
}
