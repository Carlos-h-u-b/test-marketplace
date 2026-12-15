using System.ComponentModel.DataAnnotations;
using Velas.Domain.Catalogo;
using Velas.Domain.Comum;

namespace Velas.Web.Components.Pages.Admin;

public sealed class VelaForm
{
    [Required(ErrorMessage = "Escolha a categoria.")]
    public Guid? CategoriaId { get; set; }

    [Required(ErrorMessage = "Informe o nome."), StringLength(Limites.Nome)]
    public string Nome { get; set; } = "";

    [StringLength(Limites.Slug)]
    public string? Slug { get; set; }

    [Required(ErrorMessage = "Escreva uma descrição."), StringLength(Limites.Descricao)]
    public string Descricao { get; set; } = "";

    public TipoCera TipoCera { get; set; } = TipoCera.Soja;
}

public sealed class VariacaoForm
{
    public Guid? AromaId { get; set; }

    public Tamanho Tamanho { get; set; } = Tamanho.M;

    [Required(ErrorMessage = "Informe o SKU."), StringLength(Limites.Sku)]
    public string Sku { get; set; } = "";

    [Required(ErrorMessage = "Informe o preço."), StringLength(20)]
    public string Preco { get; set; } = "";

    [Range(0, 100_000)]
    public int Estoque { get; set; }

    [Range(1, 20_000, ErrorMessage = "Peso entre 1 g e 20 kg.")]
    public int PesoGramas { get; set; } = 200;

    [Range(1, 2_000, ErrorMessage = "Tempo de queima entre 1 e 2000 horas.")]
    public int TempoQueimaHoras { get; set; } = 40;

    [Range(0, 100_000)]
    public int EstoqueMinimo { get; set; } = 3;
}

public sealed class AlteracaoForm
{
    public Guid VariacaoId { get; set; }

    [Required(ErrorMessage = "Informe o preço."), StringLength(20)]
    public string Preco { get; set; } = "";

    [Range(0, 100_000)]
    public int Estoque { get; set; }

    [Range(1, 20_000)]
    public int PesoGramas { get; set; }

    [Range(1, 2_000)]
    public int TempoQueimaHoras { get; set; }

    [Range(0, 100_000)]
    public int EstoqueMinimo { get; set; }
}
