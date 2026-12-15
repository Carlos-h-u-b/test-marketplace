using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Velas.Application.Catalogo;
using Velas.Domain.Catalogo;
using Velas.Infrastructure.Dados;

namespace Velas.IntegrationTests;

/// <summary>Regras do cadastro feito pelo painel, contra o banco real e com o usuário da aplicação.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class ServicoDeCatalogoAdminTests : IDisposable
{
    private readonly FabricaDaLoja _fabrica;

    public ServicoDeCatalogoAdminTests(BancoDeTeste banco) => _fabrica = new FabricaDaLoja(banco);

    [Fact]
    public async Task Cadastro_completo_grava_auditoria_com_o_admin()
    {
        var admin = (await Navegador.CriarUsuario(_fabrica.Services, admin: true)).Id;
        var sufixo = Sufixo();

        var categoria = await Usar(s => s.SalvarCategoriaAsync(admin, null, $"Aromáticas {sufixo}", null, 1));
        Assert.True(categoria.Sucesso, categoria.Erro);
        var aroma = await Usar(s => s.SalvarAromaAsync(admin, null, $"Lavanda {sufixo}", "floral"));
        var vela = await Usar(s => s.SalvarVelaAsync(admin, null,
            new DadosDaVela(categoria.Id!.Value, $"Vela Lavanda {sufixo}", null, "Vela de soja.", TipoCera.Soja)));
        Assert.True(vela.Sucesso, vela.Erro);

        // Sem variação não dá para pôr à venda.
        Assert.False((await Usar(s => s.DefinirVelaAtivaAsync(admin, vela.Id!.Value, true))).Sucesso);

        var variacao = await Usar(s => s.AdicionarVariacaoAsync(admin, vela.Id!.Value,
            new NovaVariacao(aroma.Id, Tamanho.M, $"LAV-{sufixo}", 5990, 10, 250, 40, 3)));
        Assert.True(variacao.Sucesso, variacao.Erro);
        Assert.True((await Usar(s => s.DefinirVelaAtivaAsync(admin, vela.Id!.Value, true))).Sucesso);
        Assert.True((await Usar(s => s.AlterarVariacaoAsync(admin, variacao.Id!.Value,
            new AlteracaoDeVariacao(6490, 2, 250, 40, 3)))).Sucesso);

        var detalhe = await Usar(s => s.VelaAsync(vela.Id!.Value));
        Assert.NotNull(detalhe);
        Assert.True(detalhe.Ativa);
        Assert.Equal($"vela-lavanda-{sufixo}", detalhe.Slug);
        var unica = Assert.Single(detalhe.Variacoes);
        Assert.Equal(6490, unica.PrecoCentavos);

        var resumo = await Usar(s => s.ResumoAsync());
        Assert.Contains(resumo.EstoqueBaixo, e => e.Sku == unica.Sku);

        var auditoria = await Usar(s => s.AuditoriaAsync(200));
        var meus = auditoria.Where(r => r.UsuarioId == admin).ToList();
        Assert.Equal(6, meus.Count);
        Assert.All(meus, r => Assert.NotNull(r.EmailDoUsuario));
        Assert.Contains(meus, r => r.Entidade == "variacao" && r.Acao == "alterar" &&
            r.Detalhes!.Contains("64,90", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Erros_viram_mensagens_amigaveis_sem_detalhes_internos()
    {
        var admin = (await Navegador.CriarUsuario(_fabrica.Services, admin: true)).Id;
        var nome = $"Cítricas {Sufixo()}";

        Assert.True((await Usar(s => s.SalvarCategoriaAsync(admin, null, nome, null, 0))).Sucesso);
        var duplicada = await Usar(s => s.SalvarCategoriaAsync(admin, null, nome, null, 0));

        Assert.False(duplicada.Sucesso);
        Assert.DoesNotContain("23505", duplicada.Erro!, StringComparison.Ordinal);
        Assert.DoesNotContain("loja.", duplicada.Erro!, StringComparison.Ordinal);

        var vazia = await Usar(s => s.SalvarCategoriaAsync(admin, null, "   ", null, 0));
        Assert.False(vazia.Sucesso);
        Assert.DoesNotContain("Parameter", vazia.Erro!, StringComparison.Ordinal);

        var inexistente = await Usar(s => s.ExcluirCategoriaAsync(admin, Guid.NewGuid()));
        Assert.False(inexistente.Sucesso);
    }

    [Fact]
    public async Task Categoria_com_velas_nao_pode_ser_excluida()
    {
        var admin = (await Navegador.CriarUsuario(_fabrica.Services, admin: true)).Id;
        var sufixo = Sufixo();
        var categoria = await Usar(s => s.SalvarCategoriaAsync(admin, null, $"Decorativas {sufixo}", null, 0));
        await Usar(s => s.SalvarVelaAsync(admin, null,
            new DadosDaVela(categoria.Id!.Value, $"Pilar {sufixo}", null, "Vela pilar.", TipoCera.Parafina)));

        var exclusao = await Usar(s => s.ExcluirCategoriaAsync(admin, categoria.Id!.Value));

        Assert.False(exclusao.Sucesso);
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<VelasDbContext>();
        Assert.True(await db.Categorias.AnyAsync(c => c.Id == categoria.Id));
    }

    private async Task<T> Usar<T>(Func<IServicoDeCatalogoAdmin, Task<T>> acao)
    {
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        return await acao(escopo.ServiceProvider.GetRequiredService<IServicoDeCatalogoAdmin>());
    }

    private static string Sufixo() => Guid.NewGuid().ToString("N")[..8];

    public void Dispose() => _fabrica.Dispose();
}
