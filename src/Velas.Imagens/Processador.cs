using SkiaSharp;
using Velas.Imagens.Contratos;

namespace Velas.Imagens;

/// <summary>Uma versão pronta para gravar.</summary>
internal sealed record VersaoGerada(string Nome, byte[] Webp, int Largura, int Altura);

internal sealed record FotoProcessada(VersaoGerada Original, IReadOnlyList<VersaoGerada> Versoes);

/// <summary>
/// Decodifica, corrige a orientação, converte para sRGB e <b>regrava do zero</b> em WebP.
/// Regravar descarta tudo o que não for pixel: metadados, dados escondidos depois da imagem, arquivos "poliglotas".
/// </summary>
internal static class Processador
{
    public const int LadoDoOriginal = 2400;
    private const int QualidadeDoOriginal = 90;
    private const int QualidadeDasVersoes = 80;

    /// <summary>Lado maior de cada versão pública. A <c>mini</c> é um recorte quadrado.</summary>
    public static readonly IReadOnlyDictionary<string, int> Tamanhos = new Dictionary<string, int>
    {
        [Versoes.Mini] = 200,
        [Versoes.Pequena] = 480,
        [Versoes.Media] = 960,
        [Versoes.Grande] = 1600,
    };

    private static readonly SKSamplingOptions Amostragem = new(SKCubicResampler.Mitchell);

    /// <summary>Processa bytes que já passaram pelo <see cref="ValidadorDeImagem"/>.</summary>
    public static FotoProcessada Processar(byte[] arquivo)
    {
        using var dados = SKData.CreateCopy(arquivo);
        using var codec = SKCodec.Create(dados) ?? throw new ImagemInvalidaException();

        // Confere de novo, pelo decodificador, antes de alocar a memória da imagem.
        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > ValidadorDeImagem.PixelsMaximos ||
            codec.FrameCount > 1)
        {
            throw new ImagemInvalidaException();
        }

        var destino = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        using var decodificada = new SKBitmap(destino);
        var resultado = codec.GetPixels(destino, decodificada.GetPixels());
        if (resultado is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            throw new ImagemInvalidaException();
        }

        using var orientada = Orientar(decodificada, codec.EncodedOrigin);
        using var original = Reduzir(orientada, LadoDoOriginal);
        var versaoOriginal = Codificar("original", original, QualidadeDoOriginal);

        var versoes = new List<VersaoGerada>();
        foreach (var (nome, lado) in Tamanhos)
        {
            using var bitmap = nome == Versoes.Mini ? Quadrado(original, lado) : Reduzir(original, lado);
            versoes.Add(Codificar(nome, bitmap, QualidadeDasVersoes));
        }
        return new FotoProcessada(versaoOriginal, versoes);
    }

    /// <summary>Gera de novo as versões públicas a partir de um original já gravado.</summary>
    public static IReadOnlyList<VersaoGerada> Regerar(byte[] originalWebp)
    {
        using var bitmap = SKBitmap.Decode(originalWebp) ?? throw new ImagemInvalidaException();
        return Tamanhos.Select(t =>
        {
            using var b = t.Key == Versoes.Mini ? Quadrado(bitmap, t.Value) : Reduzir(bitmap, t.Value);
            return Codificar(t.Key, b, QualidadeDasVersoes);
        }).ToList();
    }

    private static VersaoGerada Codificar(string nome, SKBitmap bitmap, int qualidade)
    {
        using var imagem = SKImage.FromBitmap(bitmap);
        using var webp = imagem.Encode(SKEncodedImageFormat.Webp, qualidade) ?? throw new ImagemInvalidaException();
        return new VersaoGerada(nome, webp.ToArray(), bitmap.Width, bitmap.Height);
    }

    /// <summary>Reduz para caber em <paramref name="lado"/>; nunca aumenta.</summary>
    private static SKBitmap Reduzir(SKBitmap origem, int lado)
    {
        var escala = Math.Min(1.0, (double)lado / Math.Max(origem.Width, origem.Height));
        var largura = Math.Max(1, (int)Math.Round(origem.Width * escala));
        var altura = Math.Max(1, (int)Math.Round(origem.Height * escala));
        return origem.Resize(origem.Info.WithSize(largura, altura), Amostragem) ?? throw new ImagemInvalidaException();
    }

    private static SKBitmap Quadrado(SKBitmap origem, int lado)
    {
        var menor = Math.Min(origem.Width, origem.Height);
        var final = Math.Min(lado, menor);
        var corte = SKRectI.Create((origem.Width - menor) / 2, (origem.Height - menor) / 2, menor, menor);
        var resultado = new SKBitmap(origem.Info.WithSize(final, final));
        using var canvas = new SKCanvas(resultado);
        using var imagem = SKImage.FromBitmap(origem);
        canvas.DrawImage(imagem, corte, SKRect.Create(final, final), Amostragem);
        return resultado;
    }

    /// <summary>Aplica a orientação gravada pela câmera (fotos de celular "deitadas").</summary>
    private static SKBitmap Orientar(SKBitmap origem, SKEncodedOrigin orientacao)
    {
        if (orientacao == SKEncodedOrigin.TopLeft)
        {
            return origem.Copy();
        }

        var troca = orientacao is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (w, h) = troca ? (origem.Height, origem.Width) : (origem.Width, origem.Height);
        var resultado = new SKBitmap(origem.Info.WithSize(w, h));
        using var canvas = new SKCanvas(resultado);
        canvas.SetMatrix(Matriz(orientacao, origem.Width, origem.Height));
        using var imagem = SKImage.FromBitmap(origem);
        canvas.DrawImage(imagem, 0, 0, Amostragem);
        return resultado;
    }

    private static SKMatrix Matriz(SKEncodedOrigin o, int w, int h) => o switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}

internal sealed class ImagemInvalidaException : Exception;
