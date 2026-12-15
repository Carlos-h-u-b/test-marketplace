using Velas.Domain.Comum;

namespace Velas.Domain.Catalogo;

public sealed class Aroma : Entidade
{
    private Aroma() { Nome = null!; Familia = null!; }

    public Aroma(string nome, string familia)
    {
        Nome = Garantir.TextoObrigatorio(nome, Limites.Nome, nameof(nome));
        Familia = Garantir.TextoObrigatorio(familia, Limites.Nome, nameof(familia));
    }

    /// <summary>Ex.: "Lavanda".</summary>
    public string Nome { get; private set; }

    /// <summary>Família olfativa: floral, cítrico, amadeirado, doce...</summary>
    public string Familia { get; private set; }

    public void Alterar(string nome, string familia)
    {
        Nome = Garantir.TextoObrigatorio(nome, Limites.Nome, nameof(nome));
        Familia = Garantir.TextoObrigatorio(familia, Limites.Nome, nameof(familia));
    }
}
