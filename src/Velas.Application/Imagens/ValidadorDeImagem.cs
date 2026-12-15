using System.Buffers.Binary;

namespace Velas.Application.Imagens;

public enum FormatoDeImagem
{
    Jpeg = 1,
    Png = 2,
    WebP = 3,
}

/// <summary>Imagem aprovada: bytes já sem metadados (EXIF/GPS, XMP, IPTC, comentários).</summary>
public sealed record ImagemValidada(byte[] Conteudo, FormatoDeImagem Formato, int Largura, int Altura)
{
    public string Extensao => Formato switch
    {
        FormatoDeImagem.Jpeg => "jpg",
        FormatoDeImagem.Png => "png",
        _ => "webp",
    };

    public string TipoMime => Formato switch
    {
        FormatoDeImagem.Jpeg => "image/jpeg",
        FormatoDeImagem.Png => "image/png",
        _ => "image/webp",
    };
}

/// <summary>
/// Confere uma foto enviada pelo painel antes de ela sair do servidor.
/// </summary>
/// <remarks>
/// O tipo é decidido pelos <b>bytes do arquivo</b>, nunca pelo nome ou pelo tipo que o navegador informa.
/// Só JPEG, PNG e WebP passam (nada de SVG, que pode carregar script). As dimensões são lidas do cabeçalho
/// para recusar "bombas" de descompressão. Os metadados são removidos aqui mesmo: fotos de celular trazem
/// a localização GPS de onde foram tiradas, e isso não pode ir para a internet.
/// </remarks>
public static class ValidadorDeImagem
{
    public const int TamanhoMaximoBytes = 8 * 1024 * 1024;
    public const int LadoMaximo = 8000;
    public const long PixelsMaximos = 40_000_000;
    public const int LadoMinimo = 200;

    public static (ImagemValidada? Imagem, string? Erro) Validar(ReadOnlySpan<byte> dados)
    {
        if (dados.Length == 0)
        {
            return (null, "O arquivo está vazio.");
        }
        if (dados.Length > TamanhoMaximoBytes)
        {
            return (null, $"A foto pode ter no máximo {TamanhoMaximoBytes / 1024 / 1024} MB.");
        }

        try
        {
            if (Formato(dados) is not { } formato)
            {
                return (null, "Formato não aceito. Envie uma foto JPG, PNG ou WebP.");
            }

            var (limpo, largura, altura) = formato switch
            {
                FormatoDeImagem.Jpeg => Jpeg(dados),
                FormatoDeImagem.Png => Png(dados),
                _ => WebP(dados),
            };
            if (largura < LadoMinimo || altura < LadoMinimo)
            {
                return (null, $"A foto é pequena demais (mínimo {LadoMinimo}×{LadoMinimo} pixels).");
            }
            if (largura > LadoMaximo || altura > LadoMaximo || (long)largura * altura > PixelsMaximos)
            {
                return (null, "A foto é grande demais. Reduza para no máximo 8000 pixels de lado.");
            }

            return (new ImagemValidada(limpo, formato, largura, altura), null);
        }
        catch (FormatoInvalidoException)
        {
            return (null, "O arquivo está corrompido ou não é uma imagem válida.");
        }
    }

    private static FormatoDeImagem? Formato(ReadOnlySpan<byte> d)
    {
        if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF)
        {
            return FormatoDeImagem.Jpeg;
        }
        if (d.Length >= 8 && d[..8].SequenceEqual(AssinaturaPng))
        {
            return FormatoDeImagem.Png;
        }
        if (d.Length >= 12 && d[..4].SequenceEqual("RIFF"u8) && d.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return FormatoDeImagem.WebP;
        }
        return null;
    }

    private static ReadOnlySpan<byte> AssinaturaPng => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // ---------- JPEG: copia os segmentos, descartando APP1..APP15 (EXIF, XMP, IPTC...) e COM ----------
    private static (byte[], int, int) Jpeg(ReadOnlySpan<byte> d)
    {
        var saida = new MemoryStream(d.Length);
        saida.Write(d[..2]); // SOI
        var pos = 2;
        int largura = 0, altura = 0;

        while (true)
        {
            Exigir(pos + 4 <= d.Length && d[pos] == 0xFF);
            var marcador = d[pos + 1];
            if (marcador == 0xFF) { pos++; continue; } // preenchimento
            Exigir(marcador is not (0xD8 or 0xD9 or 0x01) && marcador is < 0xD0 or > 0xD7);

            var tamanho = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(pos + 2, 2));
            Exigir(tamanho >= 2 && pos + 2 + tamanho <= d.Length);
            var segmento = d.Slice(pos, 2 + tamanho);

            // SOF0..SOF15 (exceto DHT C4, JPG C8, DAC CC) trazem as dimensões.
            if (marcador is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                Exigir(tamanho >= 7);
                altura = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(pos + 5, 2));
                largura = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(pos + 7, 2));
            }

            var metadado = (marcador is >= 0xE1 and <= 0xEF && !NecessarioParaCores(marcador, segmento)) || marcador == 0xFE;
            if (!metadado)
            {
                saida.Write(segmento);
            }
            pos += 2 + tamanho;

            if (marcador == 0xDA)
            {
                // Início dos dados comprimidos: o resto do arquivo vai como está.
                Exigir(largura > 0 && altura > 0);
                saida.Write(d[pos..]);
                return (saida.ToArray(), largura, altura);
            }
        }
    }

    // Mantém o perfil de cor (APP2 ICC_PROFILE) e o APP14 "Adobe", que o decodificador usa para as cores.
    // Nenhum dos dois traz dados pessoais.
    private static bool NecessarioParaCores(byte marcador, ReadOnlySpan<byte> segmento) =>
        (marcador == 0xE2 && segmento.Length >= 16 && segmento.Slice(4, 12).SequenceEqual("ICC_PROFILE\0"u8)) ||
        (marcador == 0xEE && segmento.Length >= 9 && segmento.Slice(4, 5).SequenceEqual("Adobe"u8));

    // ---------- PNG: mantém só os chunks necessários para desenhar a imagem ----------
    private static readonly HashSet<string> ChunksPngPermitidos =
        ["IHDR", "PLTE", "IDAT", "IEND", "tRNS", "gAMA", "cHRM", "sRGB", "iCCP", "sBIT", "bKGD", "pHYs"];

    private static (byte[], int, int) Png(ReadOnlySpan<byte> d)
    {
        var saida = new MemoryStream(d.Length);
        saida.Write(d[..8]);
        var pos = 8;
        int largura = 0, altura = 0;
        var terminou = false;

        while (!terminou)
        {
            Exigir(pos + 12 <= d.Length);
            var tamanho = BinaryPrimitives.ReadUInt32BigEndian(d.Slice(pos, 4));
            Exigir(tamanho <= int.MaxValue && pos + 12 + (long)tamanho <= d.Length);
            var tipo = System.Text.Encoding.ASCII.GetString(d.Slice(pos + 4, 4));
            var chunk = d.Slice(pos, 12 + (int)tamanho);

            if (tipo == "IHDR")
            {
                Exigir(pos == 8 && tamanho == 13);
                largura = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(d.Slice(pos + 8, 4)), int.MaxValue);
                altura = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(d.Slice(pos + 12, 4)), int.MaxValue);
            }
            if (tipo is "acTL" or "fcTL" or "fdAT")
            {
                throw new FormatoInvalidoException(); // PNG animado não é aceito
            }

            if (ChunksPngPermitidos.Contains(tipo))
            {
                saida.Write(chunk);
            }
            terminou = tipo == "IEND";
            pos += chunk.Length;
        }

        Exigir(largura > 0 && altura > 0);
        return (saida.ToArray(), largura, altura);
    }

    // ---------- WebP: remove os chunks EXIF e XMP e ajusta os cabeçalhos ----------
    private static (byte[], int, int) WebP(ReadOnlySpan<byte> d)
    {
        var tamanhoRiff = BinaryPrimitives.ReadUInt32LittleEndian(d.Slice(4, 4));
        Exigir(tamanhoRiff + 8L <= d.Length && tamanhoRiff >= 4);
        var fim = (int)tamanhoRiff + 8;

        var corpo = new MemoryStream(d.Length);
        var pos = 12;
        int largura = 0, altura = 0;
        long posicaoVp8x = -1;

        while (pos < fim)
        {
            Exigir(pos + 8 <= fim);
            var tipo = System.Text.Encoding.ASCII.GetString(d.Slice(pos, 4));
            var tamanho = BinaryPrimitives.ReadUInt32LittleEndian(d.Slice(pos + 4, 4));
            var total = 8L + tamanho + (tamanho % 2);
            Exigir(pos + total <= fim || (pos + 8L + tamanho == fim));
            total = Math.Min(total, fim - pos);
            var chunk = d.Slice(pos, (int)total);

            switch (tipo)
            {
                case "VP8X":
                    Exigir(tamanho >= 10);
                    Exigir((chunk[8] & 0x02) == 0); // animação não é aceita
                    largura = 1 + Ler24(chunk.Slice(12, 3));
                    altura = 1 + Ler24(chunk.Slice(15, 3));
                    posicaoVp8x = corpo.Position;
                    break;
                case "VP8 " when largura == 0:
                    Exigir(tamanho >= 10);
                    largura = BinaryPrimitives.ReadUInt16LittleEndian(chunk.Slice(14, 2)) & 0x3FFF;
                    altura = BinaryPrimitives.ReadUInt16LittleEndian(chunk.Slice(16, 2)) & 0x3FFF;
                    break;
                case "VP8L" when largura == 0:
                    Exigir(tamanho >= 5 && chunk[8] == 0x2F);
                    var bits = BinaryPrimitives.ReadUInt32LittleEndian(chunk.Slice(9, 4));
                    largura = (int)(bits & 0x3FFF) + 1;
                    altura = (int)((bits >> 14) & 0x3FFF) + 1;
                    break;
                case "ANIM" or "ANMF":
                    throw new FormatoInvalidoException();
            }

            if (tipo is not ("EXIF" or "XMP "))
            {
                corpo.Write(chunk);
            }
            pos += (int)total;
        }

        Exigir(largura > 0 && altura > 0);
        var bytesDoCorpo = corpo.ToArray();
        if (posicaoVp8x >= 0)
        {
            // Desliga as flags "tem EXIF" (bit 3) e "tem XMP" (bit 2), já que esses chunks saíram.
            bytesDoCorpo[posicaoVp8x + 8] &= unchecked((byte)~0x0C);
        }

        var saida = new byte[12 + bytesDoCorpo.Length];
        "RIFF"u8.CopyTo(saida);
        BinaryPrimitives.WriteUInt32LittleEndian(saida.AsSpan(4), (uint)(4 + bytesDoCorpo.Length));
        "WEBP"u8.CopyTo(saida.AsSpan(8));
        bytesDoCorpo.CopyTo(saida.AsSpan(12));
        return (saida, largura, altura);
    }

    private static int Ler24(ReadOnlySpan<byte> b) => b[0] | (b[1] << 8) | (b[2] << 16);

    private static void Exigir(bool condicao)
    {
        if (!condicao)
        {
            throw new FormatoInvalidoException();
        }
    }

    private sealed class FormatoInvalidoException : Exception;
}
