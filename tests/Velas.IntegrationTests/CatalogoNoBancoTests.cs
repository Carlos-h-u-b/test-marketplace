using Microsoft.EntityFrameworkCore;
using Npgsql;
using Velas.Domain.Catalogo;
using Velas.Infrastructure.Dados;

namespace Velas.IntegrationTests;

/// <summary>As regras do catálogo valem também dentro do banco, não só no código C#.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class CatalogoNoBancoTests
{
    private readonly BancoDeTeste _banco;

    public CatalogoNoBancoTests(BancoDeTeste banco) => _banco = banco;

    [Fact]
    public async Task Grava_e_le_uma_vela_com_variacoes_usando_o_usuario_da_aplicacao()
    {
        var (velaId, _) = await CriarVela();

        await using var db = NovoContexto();
        var vela = await db.Velas.Include(v => v.Variacoes).SingleAsync(v => v.Id == velaId);

        Assert.Single(vela.Variacoes);
        Assert.NotEqual(default, vela.CriadoEm);
    }

    [Fact]
    public async Task Banco_recusa_estoque_negativo_mesmo_burlando_o_dominio()
    {
        var (_, variacaoId) = await CriarVela();
        await using var db = NovoContexto();

        var erro = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlAsync($"UPDATE loja.variacoes_vela SET estoque = -1 WHERE id = {variacaoId}"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, erro.SqlState);
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("0193C3F0000070008000000000000001")]
    [InlineData("0193c3f000007000800000000000000")]
    public async Task Banco_recusa_id_de_foto_fora_do_formato(string idExterno)
    {
        var (velaId, _) = await CriarVela();
        await using var db = NovoContexto();

        var erro = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"INSERT INTO loja.imagens_vela (id, vela_id, id_externo, texto_alternativo, ordem, criado_em, atualizado_em) VALUES ({Guid.CreateVersion7()}, {velaId}, {idExterno}, {"x"}, 0, now(), now())"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, erro.SqlState);
    }

    [Fact]
    public async Task Edicao_simultanea_do_estoque_e_detectada()
    {
        var (_, variacaoId) = await CriarVela();
        await using var db1 = NovoContexto();
        await using var db2 = NovoContexto();
        var v1 = await db1.Variacoes.SingleAsync(v => v.Id == variacaoId);
        var v2 = await db2.Variacoes.SingleAsync(v => v.Id == variacaoId);

        v1.AjustarEstoque(5);
        await db1.SaveChangesAsync();
        v2.AjustarEstoque(7);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());
    }

    [Fact]
    public async Task Texto_malicioso_e_gravado_como_dado_e_nao_executado()
    {
        const string injecao = "'; DROP TABLE loja.velas; --";
        await using var db = NovoContexto();
        db.Aromas.Add(new Aroma(injecao, "floral"));
        await db.SaveChangesAsync();

        await using var db2 = NovoContexto();
        Assert.True(await db2.Aromas.AnyAsync(a => a.Nome == injecao));
        Assert.True(await db2.Velas.CountAsync() >= 0); // a tabela continua existindo
    }

    private VelasDbContext NovoContexto()
    {
        var opcoes = new DbContextOptionsBuilder<VelasDbContext>();
        ConfiguracaoDoBanco.ConfigurarAvulso(opcoes, _banco.ConexaoApp);
        return new VelasDbContext(opcoes.Options);
    }

    private async Task<(Guid VelaId, Guid VariacaoId)> CriarVela()
    {
        var sufixo = Guid.NewGuid().ToString("N")[..8];
        await using var db = NovoContexto();
        var categoria = new Categoria("Aromáticas", $"aromaticas-{sufixo}");
        var aroma = new Aroma($"Lavanda {sufixo}", "floral");
        var vela = new Vela(categoria.Id, "Vela de lavanda", $"vela-lavanda-{sufixo}", "Vela de soja.", TipoCera.Soja);
        var variacao = vela.AdicionarVariacao(aroma.Id, Tamanho.M, $"LAV-M-{sufixo}", 5990, 10, 250, 40);
        db.AddRange(categoria, aroma, vela);
        await db.SaveChangesAsync();
        return (vela.Id, variacao.Id);
    }
}
