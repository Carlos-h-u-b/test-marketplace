namespace Velas.Domain.Comum;

/// <summary>Tamanhos máximos de campos de texto, usados no domínio e nas colunas do banco.</summary>
public static class Limites
{
    public const int Nome = 120;
    public const int Slug = 140;
    public const int Descricao = 4000;
    public const int Sku = 40;
    public const int Url = 500;
    public const int TextoAlternativo = 200;
    public const int IdExterno = 200;
}
