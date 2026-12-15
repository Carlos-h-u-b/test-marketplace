using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Velas.Application.Catalogo;
using Velas.Application.Imagens;
using Velas.Domain.Catalogo;
using Velas.Imagens.Contratos;

namespace Velas.IntegrationTests;

/// <summary>Fotos das velas: só imagem válida e limpa sai do servidor, e nada fica órfão.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class FotosTests : IDisposable
{
    private readonly ArmazenamentoFalso _armazenamento = new();
    private readonly FabricaDaLoja _fabrica;

    private readonly BancoDeTeste _banco;

    public FotosTests(BancoDeTeste banco)
    {
        _banco = banco;
        _fabrica = new FabricaDaLoja(banco)
        {
            Servicos = s => s.Replace(ServiceDescriptor.Singleton<IArmazenamentoDeImagens>(_armazenamento)),
        };
    }

    [Fact]
    public async Task Envia_foto_ao_servico_e_registra_na_auditoria()
    {
        var (admin, velaId) = await NovaVela();

        var r = await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto("com-gps.jpg"), "Vela acesa"));

        Assert.True(r.Sucesso, r.Erro);
        Assert.Single(_armazenamento.Enviadas);

        var vela = await Usar(s => s.VelaAsync(velaId));
        var foto = Assert.Single(vela!.Imagens);
        Assert.Equal(_armazenamento.NoServico.Single().Id, foto.IdExterno);
        Assert.Contains(await Usar(s => s.AuditoriaAsync(50)), a => a.Entidade == "imagem" && a.UsuarioId == admin);
    }

    [Theory]
    [InlineData("vetor.svg")]
    [InlineData("falsa.jpg")]
    [InlineData("bomba.png")]
    public async Task Arquivo_perigoso_nem_chega_ao_servico_de_imagens(string nome)
    {
        var (admin, velaId) = await NovaVela();

        var r = await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto(nome), "x"));

        Assert.False(r.Sucesso);
        Assert.Empty(_armazenamento.Enviadas);
    }

    [Fact]
    public async Task Exclusao_apaga_do_banco_e_do_servico_e_reordena()
    {
        var (admin, velaId) = await NovaVela();
        for (var i = 0; i < 3; i++)
        {
            Assert.True((await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto("com-texto.png"), $"Foto {i}"))).Sucesso);
        }
        var fotos = (await Usar(s => s.VelaAsync(velaId)))!.Imagens;

        Assert.True((await Usar(s => s.MoverImagemAsync(admin, velaId, fotos[2].Id, -1))).Sucesso);
        Assert.True((await Usar(s => s.ExcluirImagemAsync(admin, velaId, fotos[0].Id))).Sucesso);

        var depois = (await Usar(s => s.VelaAsync(velaId)))!.Imagens;
        Assert.Equal(["Foto 2", "Foto 1"], depois.Select(f => f.TextoAlternativo));
        Assert.Equal([0, 1], depois.Select(f => f.Ordem));
        Assert.Equal([fotos[0].IdExterno], _armazenamento.Excluidas);
    }

    [Fact]
    public async Task Foto_de_outra_vela_nao_pode_ser_mexida()
    {
        var (admin, velaA) = await NovaVela();
        var (_, velaB) = await NovaVela();
        Assert.True((await Usar(s => s.AdicionarImagemAsync(admin, velaA, Foto("com-texto.png"), "A"))).Sucesso);
        var fotoA = (await Usar(s => s.VelaAsync(velaA)))!.Imagens[0];

        Assert.False((await Usar(s => s.ExcluirImagemAsync(admin, velaB, fotoA.Id))).Sucesso);
        Assert.False((await Usar(s => s.AlterarTextoDaImagemAsync(admin, velaB, fotoA.Id, "invasão"))).Sucesso);
        Assert.Empty(_armazenamento.Excluidas);
    }

    [Fact]
    public async Task Falha_no_banco_apaga_a_foto_ja_enviada()
    {
        var (admin, velaId) = await NovaVela();
        _armazenamento.IdFixo = "0193c3f0000070008000000000000abc";
        Assert.True((await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto("com-texto.png"), "1"))).Sucesso);

        // Simula uma falha na gravação: mesmo id externo de novo, o banco recusa (índice único)
        // e a loja apaga o que acabou de enviar, para não sobrar foto órfã no serviço de imagens.
        var r = await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto("com-texto.png"), "2"));

        Assert.False(r.Sucesso);
        Assert.Equal(["0193c3f0000070008000000000000abc"], _armazenamento.Excluidas);
    }

    [Fact]
    public async Task Sem_credenciais_o_upload_fica_desligado()
    {
        using var semServico = new FabricaDaLoja(_banco);
        await using var escopo = semServico.Services.CreateAsyncScope();
        var armazenamento = escopo.ServiceProvider.GetRequiredService<IArmazenamentoDeImagens>();
        Assert.False(armazenamento.Configurado);
        var catalogo = escopo.ServiceProvider.GetRequiredService<IServicoDeCatalogoAdmin>();

        var r = await catalogo.AdicionarImagemAsync(Guid.NewGuid(), Guid.NewGuid(), Foto("com-gps.jpg"), "x");

        Assert.False(r.Sucesso);
        Assert.Contains("configurado", r.Erro!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Biblioteca_aponta_orfas_e_so_deixa_apagar_as_antigas()
    {
        var (admin, velaId) = await NovaVela();
        Assert.True((await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto("com-gps.jpg"), "Em uso"))).Sucesso);
        var emUso = _armazenamento.NoServico[0].Id;
        var antiga = Guid.CreateVersion7().ToString("N");
        var recente = Guid.CreateVersion7().ToString("N");
        _armazenamento.NoServico.Add(new FotoListada(antiga, DateTimeOffset.UtcNow.AddDays(-2), 10, "x"));
        _armazenamento.NoServico.Add(new FotoListada(recente, DateTimeOffset.UtcNow.AddMinutes(-5), 10, "x"));

        var biblioteca = await Usar(s => s.BibliotecaAsync());

        Assert.False(biblioteca.Fotos.Single(f => f.IdExterno == emUso).Orfa);
        Assert.Equal(velaId, biblioteca.Fotos.Single(f => f.IdExterno == emUso).VelaId);
        Assert.True(biblioteca.Fotos.Single(f => f.IdExterno == antiga).Orfa);
        Assert.False(biblioteca.Fotos.Single(f => f.IdExterno == recente).Orfa); // pode estar sendo gravada agora

        Assert.False((await Usar(s => s.ExcluirFotoOrfaAsync(admin, emUso))).Sucesso);
        Assert.False((await Usar(s => s.ExcluirFotoOrfaAsync(admin, recente))).Sucesso);
        Assert.False((await Usar(s => s.ExcluirFotoOrfaAsync(admin, "../../etc"))).Sucesso);
        Assert.True((await Usar(s => s.ExcluirFotoOrfaAsync(admin, antiga))).Sucesso);
        Assert.Equal([antiga], _armazenamento.Excluidas);
    }

    private async Task<(Guid Admin, Guid VelaId)> NovaVela()
    {
        var admin = (await Navegador.CriarUsuario(_fabrica.Services, admin: true)).Id;
        var sufixo = Guid.NewGuid().ToString("N")[..8];
        var categoria = await Usar(s => s.SalvarCategoriaAsync(admin, null, $"Fotos {sufixo}", null, 0));
        var vela = await Usar(s => s.SalvarVelaAsync(admin, null,
            new DadosDaVela(categoria.Id!.Value, $"Vela {sufixo}", null, "Descrição.", TipoCera.Soja)));
        return (admin, vela.Id!.Value);
    }

    private async Task<T> Usar<T>(Func<IServicoDeCatalogoAdmin, Task<T>> acao)
    {
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        return await acao(escopo.ServiceProvider.GetRequiredService<IServicoDeCatalogoAdmin>());
    }

    private static byte[] Foto(string nome) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Imagens", nome));

    public void Dispose() => _fabrica.Dispose();

    private sealed class ArmazenamentoFalso : IArmazenamentoDeImagens
    {
        public List<byte[]> Enviadas { get; } = [];
        public List<string> Excluidas { get; } = [];
        public List<FotoListada> NoServico { get; } = [];
        public string? IdFixo { get; set; }

        public bool Configurado => true;
        public string? Origem => "https://img.minhaloja.test";

        public Task<FotoArmazenada> EnviarAsync(byte[] arquivo, CancellationToken ct = default)
        {
            Enviadas.Add(arquivo);
            var id = IdFixo ?? Guid.CreateVersion7().ToString("N");
            NoServico.Add(new FotoListada(id, DateTimeOffset.UtcNow, arquivo.Length, "x"));
            return Task.FromResult(new FotoArmazenada(id, 320, 240, arquivo.Length, "x", Versoes.Publicas));
        }

        public Task ExcluirAsync(string id, CancellationToken ct = default)
        {
            Excluidas.Add(id);
            NoServico.RemoveAll(f => f.Id == id);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<FotoListada>> ListarTodasAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<FotoListada>>(NoServico.ToList());

        public Task<UsoDoDisco> UsoAsync(CancellationToken ct = default) =>
            Task.FromResult(new UsoDoDisco(NoServico.Count, 1000, 9000, 10000));

        public string Url(string id, string versao) => $"{Origem}/v/{id}/{versao}.webp";
    }
}
