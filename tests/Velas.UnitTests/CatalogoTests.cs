using Velas.Domain.Catalogo;

namespace Velas.UnitTests;

public class CatalogoTests
{
    private static Vela NovaVela() =>
        new(Guid.CreateVersion7(), "Vela de lavanda", "vela-de-lavanda", "Vela de soja.", TipoCera.Soja);

    [Theory]
    [InlineData("Vela Lavanda")]
    [InlineData("vela_lavanda")]
    [InlineData("vela-lavanda-")]
    [InlineData("-vela")]
    [InlineData("vela--lavanda")]
    [InlineData("velã")]
    [InlineData("../../etc")]
    [InlineData("<script>")]
    public void Slug_invalido_e_recusado(string slug) =>
        Assert.Throws<ArgumentException>(() => new Categoria("Aromáticas", slug));

    [Theory]
    [InlineData("https://cdn.exemplo.com/a.jpg")]
    [InlineData("javascript:alert(1)")]
    [InlineData("../../etc/passwd")]
    [InlineData("0193C3F0000070008000000000000001")]
    [InlineData("0193c3f000007000800000000000000")]
    public void Foto_so_aceita_id_do_servico_de_imagens(string id) =>
        Assert.Throws<ArgumentException>(() => NovaVela().AdicionarImagem(id, "Foto"));

    [Fact]
    public void Foto_com_id_valido_e_aceita() =>
        Assert.Equal("0193c3f0000070008000000000000001", NovaVela().AdicionarImagem("0193c3f0000070008000000000000001", "Foto").IdExterno);

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-100, 10)]
    [InlineData(1000, -1)]
    public void Variacao_recusa_preco_ou_estoque_invalido(int preco, int estoque) =>
        Assert.ThrowsAny<ArgumentException>(() =>
            NovaVela().AdicionarVariacao(null, Tamanho.P, "SKU-1", preco, estoque, 200, 30));

    [Fact]
    public void Nao_permite_duas_variacoes_com_mesmo_aroma_e_tamanho()
    {
        var vela = NovaVela();
        vela.AdicionarVariacao(null, Tamanho.M, "SKU-1", 5000, 1, 200, 30);

        Assert.Throws<Velas.Domain.Comum.RegraDeNegocioException>(() => vela.AdicionarVariacao(null, Tamanho.M, "SKU-2", 5000, 1, 200, 30));
    }

    [Fact]
    public void Vela_sem_variacao_nao_pode_ser_posta_a_venda()
    {
        var vela = NovaVela();
        Assert.Throws<Velas.Domain.Comum.RegraDeNegocioException>(vela.Ativar);

        vela.AdicionarVariacao(null, Tamanho.M, "SKU-1", 5000, 1, 200, 30);
        vela.Ativar();
        Assert.True(vela.Ativa);
    }

    [Fact]
    public void Texto_acima_do_limite_e_recusado() =>
        Assert.Throws<ArgumentException>(() => new Aroma(new string('a', 121), "floral"));

    [Fact]
    public void Enum_fora_do_intervalo_e_recusado() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Vela(Guid.CreateVersion7(), "Vela", "vela", "Desc.", (TipoCera)99));
}
