namespace Velas.Domain.Comum;

/// <summary>Validações de invariantes do domínio. Falham cedo com <see cref="ArgumentException"/>.</summary>
public static class Garantir
{
    public static string TextoObrigatorio(string? valor, int tamanhoMaximo, string nome)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new ArgumentException($"{nome} é obrigatório.", nome);
        }

        var limpo = valor.Trim();
        if (limpo.Length > tamanhoMaximo)
        {
            throw new ArgumentException($"{nome} deve ter no máximo {tamanhoMaximo} caracteres.", nome);
        }
        return limpo;
    }

    public static string? TextoOpcional(string? valor, int tamanhoMaximo, string nome) =>
        string.IsNullOrWhiteSpace(valor) ? null : TextoObrigatorio(valor, tamanhoMaximo, nome);

    public static int NaoNegativo(int valor, string nome) =>
        valor >= 0 ? valor : throw new ArgumentOutOfRangeException(nome, $"{nome} não pode ser negativo.");

    public static int Positivo(int valor, string nome) =>
        valor > 0 ? valor : throw new ArgumentOutOfRangeException(nome, $"{nome} deve ser maior que zero.");

    /// <summary>Slug de URL: só letras minúsculas sem acento, números e hífens.</summary>
    public static string Slug(string? valor, string nome)
    {
        var slug = TextoObrigatorio(valor, Limites.Slug, nome);
        foreach (var c in slug)
        {
            if (!(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            {
                throw new ArgumentException($"{nome} só pode ter letras minúsculas, números e hífens.", nome);
            }
        }
        if (slug.StartsWith('-') || slug.EndsWith('-') || slug.Contains("--", StringComparison.Ordinal))
        {
            throw new ArgumentException($"{nome} inválido.", nome);
        }
        return slug;
    }
}
