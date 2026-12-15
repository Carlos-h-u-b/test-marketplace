using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Velas.Application.Catalogo;
using Velas.Application.Imagens;
using Velas.Domain.Catalogo;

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
    public async Task Envia_foto_limpa_e_registra_na_auditoria()
    {
        var (admin, velaId) = await NovaVela();

        var r = await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto("com-gps.jpg"), "Vela acesa"));

        Assert.True(r.Sucesso, r.Erro);
        var enviada = Assert.Single(_armazenamento.Enviadas);
        Assert.Equal(FormatoDeImagem.Jpeg, enviada.Formato);
        Assert.True(enviada.Conteudo.AsSpan().IndexOf("CameraFalsa"u8) < 0, "metadados não podem sair do servidor");

        var vela = await Usar(s => s.VelaAsync(velaId));
        var foto = Assert.Single(vela!.Imagens);
        Assert.StartsWith("https://res.cloudinary.com/", foto.Url, StringComparison.Ordinal);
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
        var excluida = Assert.Single(_armazenamento.Excluidas);
        Assert.Contains(excluida, fotos[0].Url, StringComparison.Ordinal);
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
        _armazenamento.IdFixo = "velas/repetida";
        Assert.True((await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto("com-texto.png"), "1"))).Sucesso);

        // Simula uma falha na gravação: mesmo id externo de novo, o banco recusa (índice único)
        // e o serviço apaga o que acabou de enviar, para não sobrar foto órfã no Cloudinary.
        var r = await Usar(s => s.AdicionarImagemAsync(admin, velaId, Foto("com-texto.png"), "2"));

        Assert.False(r.Sucesso);
        Assert.Equal(["velas/repetida"], _armazenamento.Excluidas);
    }

    [Fact]
    public async Task Sem_credenciais_o_upload_fica_desligado()
    {
        using var semCloudinary = new FabricaDaLoja(_banco);
        await using var escopo = semCloudinary.Services.CreateAsyncScope();
        var armazenamento = escopo.ServiceProvider.GetRequiredService<IArmazenamentoDeImagens>();
        Assert.False(armazenamento.Configurado);
        var catalogo = escopo.ServiceProvider.GetRequiredService<IServicoDeCatalogoAdmin>();

        var r = await catalogo.AdicionarImagemAsync(Guid.NewGuid(), Guid.NewGuid(), Foto("com-gps.jpg"), "x");

        Assert.False(r.Sucesso);
        Assert.Contains("configurado", r.Erro!, StringComparison.Ordinal);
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
        public List<ImagemValidada> Enviadas { get; } = [];
        public List<string> Excluidas { get; } = [];
        public string? IdFixo { get; set; }

        public bool Configurado => true;
        public string? Origem => "https://res.cloudinary.com";

        public Task<ImagemArmazenada> EnviarAsync(ImagemValidada imagem, Guid id, CancellationToken ct = default)
        {
            Enviadas.Add(imagem);
            var idExterno = IdFixo ?? $"velas/{id:N}";
            return Task.FromResult(new ImagemArmazenada($"https://res.cloudinary.com/teste/image/upload/{idExterno}.{imagem.Extensao}", idExterno));
        }

        public Task ExcluirAsync(string idExterno, CancellationToken ct = default)
        {
            Excluidas.Add(idExterno);
            return Task.CompletedTask;
        }
    }
}
