using System.Text.RegularExpressions;

namespace Velas.Infrastructure.Imagens;

/// <summary>
/// Credenciais do Cloudinary (seção "Cloudinary"). Nunca no appsettings.json: user-secrets em
/// desenvolvimento, variáveis de ambiente em produção (Cloudinary__CloudName, Cloudinary__ApiKey, Cloudinary__ApiSecret).
/// </summary>
public sealed partial class OpcoesDoCloudinary
{
    public string? CloudName { get; set; }
    public string? ApiKey { get; set; }
    public string? ApiSecret { get; set; }

    /// <summary>Pasta onde as fotos ficam na conta.</summary>
    public string Pasta { get; set; } = "velas";

    public bool Completo =>
        !string.IsNullOrWhiteSpace(CloudName) && !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(ApiSecret);

    /// <summary>Recusa valores que poderiam desviar as requisições para outro endereço.</summary>
    public void Validar()
    {
        if (!NomeValido().IsMatch(CloudName ?? "") || !NomeValido().IsMatch(Pasta) || !ChaveValida().IsMatch(ApiKey ?? ""))
        {
            throw new InvalidOperationException("Configuração do Cloudinary inválida (CloudName, ApiKey ou Pasta).");
        }
    }

    [GeneratedRegex("^[a-z0-9_-]{1,64}$")]
    private static partial Regex NomeValido();

    [GeneratedRegex("^[0-9]{6,32}$")]
    private static partial Regex ChaveValida();
}
