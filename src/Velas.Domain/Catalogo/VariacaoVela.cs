using Velas.Domain.Comum;

namespace Velas.Domain.Catalogo;

/// <summary>SKU vendável: combinação de aroma e tamanho de uma vela, com preço e estoque.</summary>
public sealed class VariacaoVela : Entidade
{
    private VariacaoVela() { Sku = null!; }

    internal VariacaoVela(
        Guid velaId, Guid? aromaId, Tamanho tamanho, string sku, int precoCentavos, int estoque,
        int pesoGramas, int tempoQueimaHoras, int estoqueMinimo)
    {
        VelaId = velaId;
        AromaId = aromaId;
        Tamanho = Enum.IsDefined(tamanho) ? tamanho : throw new ArgumentOutOfRangeException(nameof(tamanho));
        Sku = Garantir.TextoObrigatorio(sku, Limites.Sku, nameof(sku)).ToUpperInvariant();
        PrecoCentavos = Garantir.Positivo(precoCentavos, nameof(precoCentavos));
        Estoque = Garantir.NaoNegativo(estoque, nameof(estoque));
        PesoGramas = Garantir.Positivo(pesoGramas, nameof(pesoGramas));
        TempoQueimaHoras = Garantir.NaoNegativo(tempoQueimaHoras, nameof(tempoQueimaHoras));
        EstoqueMinimo = Garantir.NaoNegativo(estoqueMinimo, nameof(estoqueMinimo));
    }

    public Guid VelaId { get; private set; }
    public Guid? AromaId { get; private set; }
    public Tamanho Tamanho { get; private set; }
    public string Sku { get; private set; }

    /// <summary>Dinheiro sempre em centavos (inteiro), nunca em ponto flutuante.</summary>
    public int PrecoCentavos { get; private set; }

    public int Estoque { get; private set; }

    /// <summary>Reservado por pedidos aguardando pagamento.</summary>
    public int EstoqueReservado { get; private set; }

    public int EstoqueMinimo { get; private set; }
    public int PesoGramas { get; private set; }
    public int TempoQueimaHoras { get; private set; }

    public int EstoqueDisponivel => Estoque - EstoqueReservado;
    public bool EstoqueBaixo => EstoqueDisponivel <= EstoqueMinimo;

    public void AlterarDados(int pesoGramas, int tempoQueimaHoras, int estoqueMinimo)
    {
        PesoGramas = Garantir.Positivo(pesoGramas, nameof(pesoGramas));
        TempoQueimaHoras = Garantir.NaoNegativo(tempoQueimaHoras, nameof(tempoQueimaHoras));
        EstoqueMinimo = Garantir.NaoNegativo(estoqueMinimo, nameof(estoqueMinimo));
    }

    public void AlterarPreco(int precoCentavos) =>
        PrecoCentavos = Garantir.Positivo(precoCentavos, nameof(precoCentavos));

    public void AjustarEstoque(int estoque)
    {
        Garantir.NaoNegativo(estoque, nameof(estoque));
        if (estoque < EstoqueReservado)
        {
            throw new RegraDeNegocioException("O estoque não pode ficar abaixo da quantidade reservada.");
        }
        Estoque = estoque;
    }
}
