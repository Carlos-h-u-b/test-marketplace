using Velas.Domain.Catalogo;
using Velas.Domain.Comum;

namespace Velas.UnitTests;

public class FotosDaVelaTests
{
    private static Vela NovaVela() => new(Guid.NewGuid(), "Vela", "vela", "Descrição", TipoCera.Soja);

    [Fact]
    public void Limita_a_quantidade_de_fotos()
    {
        var vela = NovaVela();
        for (var i = 0; i < Vela.MaximoDeImagens; i++)
        {
            vela.AdicionarImagem($"https://res.cloudinary.com/x/{i}.jpg", $"velas/{i}", "Foto");
        }

        Assert.Throws<RegraDeNegocioException>(() => vela.AdicionarImagem("https://res.cloudinary.com/x/a.jpg", "velas/a", "Foto"));
    }

    [Fact]
    public void Move_e_remove_mantendo_a_ordem_continua()
    {
        var vela = NovaVela();
        var a = vela.AdicionarImagem("https://res.cloudinary.com/x/a.jpg", "velas/a", "A");
        var b = vela.AdicionarImagem("https://res.cloudinary.com/x/b.jpg", "velas/b", "B");
        var c = vela.AdicionarImagem("https://res.cloudinary.com/x/c.jpg", "velas/c", "C");

        vela.MoverImagem(c.Id, -1);
        vela.MoverImagem(a.Id, -1); // já é a primeira: nada muda
        Assert.Equal(["A", "C", "B"], vela.Imagens.OrderBy(i => i.Ordem).Select(i => i.TextoAlternativo));

        vela.RemoverImagem(a.Id);
        Assert.Equal([(0, "C"), (1, "B")], vela.Imagens.OrderBy(i => i.Ordem).Select(i => (i.Ordem, i.TextoAlternativo)));
        Assert.Throws<RegraDeNegocioException>(() => vela.RemoverImagem(a.Id));
        _ = b;
    }

    [Fact]
    public void Vela_nova_comeca_fora_da_vitrine() => Assert.False(NovaVela().Ativa);
}
