using Velas.Domain.Comum;

namespace Velas.UnitTests;

/// <summary>Os testes rodam sem ICU, como o contêiner de produção (InvariantGlobalization).</summary>
public class DinheiroTests
{
    [Theory]
    [InlineData(5990, "R$ 59,90")]
    [InlineData(123450, "R$ 1.234,50")]
    public void Formata_em_reais_sem_depender_da_cultura_do_sistema(int centavos, string esperado) =>
        Assert.Equal(esperado, Dinheiro.Formatar(centavos));

    [Theory]
    [InlineData("59,90", 5990)]
    [InlineData("59.90", 5990)]
    [InlineData("R$ 1.234,50", 123450)]
    public void Le_o_que_o_admin_digita(string texto, int centavos) =>
        Assert.Equal(centavos, Dinheiro.ParaCentavos(texto));

    [Fact]
    public void Edicao_usa_virgula() => Assert.Equal("1234,50", Dinheiro.ParaEdicao(123450));
}
