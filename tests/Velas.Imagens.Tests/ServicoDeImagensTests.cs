using System.Net;
using System.Net.Http.Json;
using SkiaSharp;
using Velas.Imagens.Contratos;

namespace Velas.Imagens.Tests;

public sealed class ServicoDeImagensTests : IDisposable
{
    private readonly FabricaDoServico _fabrica = new();
    private readonly HttpClient _cliente;

    public ServicoDeImagensTests() => _cliente = _fabrica.Cliente();

    [Theory]
    [InlineData("com-gps.jpg")]
    [InlineData("com-texto.png")]
    [InlineData("com-gps.webp")]
    public async Task Envia_foto_e_entrega_as_versoes_regravadas(string nome)
    {
        var foto = await Enviar(FabricaDoServico.Arquivo(nome));

        Assert.True(Versoes.IdValido(foto.Id));
        Assert.Equal(Versoes.Publicas, foto.Versoes);

        foreach (var versao in Versoes.Publicas)
        {
            _fabrica.PortaInterna = false;
            using var resposta = await _cliente.GetAsync(new Uri($"/v/{foto.Id}/{versao}.webp", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Equal("image/webp", resposta.Content.Headers.ContentType?.MediaType);
            Assert.Equal("nosniff", resposta.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Contains("sandbox", resposta.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
            Assert.True(resposta.Headers.CacheControl?.Public);
            var bytes = await resposta.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.AsSpan().IndexOf("CameraFalsa"u8) < 0, "metadados não podem sobreviver à regravação");
            Assert.True(bytes.AsSpan().IndexOf("EXIF"u8) < 0 && bytes.AsSpan().IndexOf("Exif"u8) < 0);
            using var imagem = SKBitmap.Decode(bytes);
            Assert.NotNull(imagem);
        }
    }

    [Fact]
    public async Task Gera_tamanhos_sem_aumentar_e_miniatura_quadrada()
    {
        var foto = await Enviar(FabricaDoServico.Arquivo("grande.jpg"));
        Assert.Equal((2400, 1600), (foto.Largura, foto.Altura));

        Assert.Equal((200, 200), await Dimensoes(foto.Id, "mini"));
        Assert.Equal((480, 320), await Dimensoes(foto.Id, "p"));
        Assert.Equal((960, 640), await Dimensoes(foto.Id, "m"));
        Assert.Equal((1600, 1067), await Dimensoes(foto.Id, "g"));

        var pequena = await Enviar(FabricaDoServico.Arquivo("com-gps.jpg")); // 320×240
        Assert.Equal((320, 240), await Dimensoes(pequena.Id, "g"));
    }

    [Fact]
    public async Task Corrige_a_orientacao_da_camera()
    {
        var foto = await Enviar(FabricaDoServico.Arquivo("deitada.jpg")); // 400×300 com orientação 6

        Assert.Equal((300, 400), (foto.Largura, foto.Altura));
        _fabrica.PortaInterna = false;
        var bytes = await _cliente.GetByteArrayAsync(new Uri($"/v/{foto.Id}/g.webp", UriKind.Relative));
        using var imagem = SKBitmap.Decode(bytes);
        // O canto vermelho (superior esquerdo no arquivo) vai para o canto superior direito depois de girar 90°.
        var cor = imagem.GetPixel(imagem.Width - 10, 10);
        Assert.True(cor.Red > 200 && cor.Blue < 60, $"cor inesperada: {cor}");
    }

    [Fact]
    public async Task Poliglota_e_regravado_sem_o_script()
    {
        var foto = await Enviar(FabricaDoServico.Arquivo("poliglota.jpg"));

        _fabrica.PortaInterna = false;
        var bytes = await _cliente.GetByteArrayAsync(new Uri($"/v/{foto.Id}/g.webp", UriKind.Relative));
        Assert.True(bytes.AsSpan().IndexOf("<script>"u8) < 0);
    }

    [Theory]
    [InlineData("vetor.svg")]
    [InlineData("falsa.jpg")]
    [InlineData("cortada.jpg")]
    [InlineData("pequena.png")]
    [InlineData("bomba.png")]
    public async Task Recusa_arquivo_perigoso_ou_invalido(string nome)
    {
        using var resposta = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Post, "/interno/fotos", FabricaDoServico.Arquivo(nome)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Empty(Directory.EnumerateFiles(_fabrica.Pasta, "*.webp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Api_interna_nao_existe_pela_porta_publica()
    {
        _fabrica.PortaInterna = false;

        using var resposta = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Post, "/interno/fotos", FabricaDoServico.Arquivo("com-gps.jpg")));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Assinatura_errada_vencida_ou_de_outro_corpo_e_recusada()
    {
        var foto = FabricaDoServico.Arquivo("com-gps.jpg");

        using var semAssinatura = await _cliente.PostAsync(new Uri("/interno/fotos", UriKind.Relative), new ByteArrayContent(foto));
        using var outroSegredo = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Post, "/interno/fotos", foto, segredo: new byte[32]));
        using var vencida = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Post, "/interno/fotos", foto, DateTimeOffset.UtcNow.AddMinutes(-6)));

        var trocada = FabricaDoServico.Assinada(HttpMethod.Post, "/interno/fotos", foto);
        trocada.Content = new ByteArrayContent(FabricaDoServico.Arquivo("com-texto.png"));
        using var corpoTrocado = await _cliente.SendAsync(trocada);

        var outroCaminho = FabricaDoServico.Assinada(HttpMethod.Get, "/interno/uso");
        outroCaminho.RequestUri = new Uri("/interno/fotos", UriKind.Relative);
        using var caminhoTrocado = await _cliente.SendAsync(outroCaminho);

        Assert.All(new[] { semAssinatura, outroSegredo, vencida, corpoTrocado, caminhoTrocado },
            r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
    }

    [Fact]
    public async Task Exclusao_apaga_tudo_e_e_idempotente()
    {
        var foto = await Enviar(FabricaDoServico.Arquivo("com-gps.jpg"));

        using var apagar = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Delete, $"/interno/fotos/{foto.Id}"));
        using var deNovo = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Delete, $"/interno/fotos/{foto.Id}"));

        Assert.Equal(HttpStatusCode.NoContent, apagar.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deNovo.StatusCode);
        Assert.Empty(Directory.EnumerateFiles(_fabrica.Pasta, "*", SearchOption.AllDirectories));
        _fabrica.PortaInterna = false;
        using var publica = await _cliente.GetAsync(new Uri($"/v/{foto.Id}/g.webp", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, publica.StatusCode);
    }

    [Fact]
    public async Task Lista_e_informa_o_uso_do_disco()
    {
        var a = await Enviar(FabricaDoServico.Arquivo("com-gps.jpg"));
        var b = await Enviar(FabricaDoServico.Arquivo("com-texto.png"));

        using var lista = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Get, "/interno/fotos?pagina=1"));
        var pagina = await lista.Content.ReadFromJsonAsync<PaginaDeFotos>();
        using var uso = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Get, "/interno/uso"));
        var disco = await uso.Content.ReadFromJsonAsync<UsoDoDisco>();

        Assert.Equal([a.Id, b.Id], pagina!.Fotos.Select(f => f.Id));
        Assert.Equal(2, disco!.Fotos);
        Assert.True(disco.BytesUsados > 0);
    }

    [Theory]
    [InlineData("/v/../../etc/passwd")]
    [InlineData("/v/0193c3f00000700080000000000000/g.webp")]
    [InlineData("/v/0193c3f0000070008000000000000001/original.webp")]
    [InlineData("/v/0193c3f0000070008000000000000001/g.svg")]
    [InlineData("/v/0193C3F0000070008000000000000001/g.webp")]
    [InlineData("/originais/01/93/x.webp")]
    [InlineData("/")]
    public async Task Caminhos_invalidos_ou_o_original_nunca_sao_entregues(string caminho)
    {
        _fabrica.PortaInterna = false;

        using var resposta = await _cliente.GetAsync(new Uri(caminho, UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Original_fica_guardado_e_permite_regerar_as_versoes()
    {
        var foto = await Enviar(FabricaDoServico.Arquivo("grande.jpg"));
        var versao = Directory.EnumerateFiles(Path.Combine(_fabrica.Pasta, "versoes", "m"), "*.webp", SearchOption.AllDirectories).Single();
        File.Delete(versao);
        var acervo = new Acervo(_fabrica.Pasta, TimeProvider.System);

        Assert.Equal(0, await Comandos.RegerarVersoesAsync(acervo, TextWriter.Null));
        Assert.Equal((960, 640), await Dimensoes(foto.Id, "m"));
    }

    [Fact]
    public async Task Saude_responde_sem_assinatura()
    {
        using var resposta = await _cliente.GetAsync(new Uri("/saude", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private async Task<FotoArmazenada> Enviar(byte[] arquivo)
    {
        _fabrica.PortaInterna = true;
        using var resposta = await _cliente.SendAsync(FabricaDoServico.Assinada(HttpMethod.Post, "/interno/fotos", arquivo));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<FotoArmazenada>())!;
    }

    private async Task<(int, int)> Dimensoes(string id, string versao)
    {
        _fabrica.PortaInterna = false;
        var bytes = await _cliente.GetByteArrayAsync(new Uri($"/v/{id}/{versao}.webp", UriKind.Relative));
        _fabrica.PortaInterna = true;
        using var imagem = SKBitmap.Decode(bytes);
        return (imagem.Width, imagem.Height);
    }

    public void Dispose()
    {
        _cliente.Dispose();
        _fabrica.Dispose();
    }
}
