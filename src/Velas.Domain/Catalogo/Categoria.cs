using Velas.Domain.Comum;

namespace Velas.Domain.Catalogo;

public sealed class Categoria : Entidade
{
    private Categoria() { Nome = null!; Slug = null!; }

    public Categoria(string nome, string slug, int ordem = 0)
    {
        Nome = Garantir.TextoObrigatorio(nome, Limites.Nome, nameof(nome));
        Slug = Garantir.Slug(slug, nameof(slug));
        Ordem = ordem;
    }

    public string Nome { get; private set; }
    public string Slug { get; private set; }
    public int Ordem { get; private set; }

    public void Alterar(string nome, string slug, int ordem)
    {
        Nome = Garantir.TextoObrigatorio(nome, Limites.Nome, nameof(nome));
        Slug = Garantir.Slug(slug, nameof(slug));
        Ordem = ordem;
    }
}
