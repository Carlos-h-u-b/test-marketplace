using System.Security.Cryptography;
using System.Text.Json;
using Velas.Imagens.Contratos;

namespace Velas.Imagens;

/// <summary>Metadados gravados ao lado de cada foto.</summary>
internal sealed record Metadados(string Id, int Largura, int Altura, long Bytes, string Sha256, DateTimeOffset CriadaEm);

/// <summary>
/// Organização das fotos no disco (volume persistente):
/// <c>originais/ab/cd/{id}.webp</c>, <c>versoes/{versao}/ab/cd/{id}.webp</c>, <c>meta/ab/cd/{id}.json</c>.
/// </summary>
/// <remarks>
/// Todo caminho é montado só com um <c>id</c> gerado aqui (32 hexadecimais) e um nome de versão da lista fixa,
/// já validados: nada vindo de fora chega ao sistema de arquivos. Gravações são atômicas (temporário + renomear).
/// </remarks>
internal sealed class Acervo
{
    private static readonly string[] PastasFixas = ["originais", "meta", "tmp"];

    private readonly string _raiz;
    private readonly TimeProvider _relogio;

    public Acervo(string raiz, TimeProvider relogio)
    {
        _raiz = Path.GetFullPath(raiz);
        _relogio = relogio;
        foreach (var pasta in PastasFixas.Concat(Versoes.Publicas.Select(v => Path.Combine("versoes", v))))
        {
            Directory.CreateDirectory(Path.Combine(_raiz, pasta));
        }
    }

    public string Raiz => _raiz;

    public async Task<FotoArmazenada> GravarAsync(FotoProcessada foto, CancellationToken ct)
    {
        var id = Guid.CreateVersion7().ToString("N");
        var sha = Convert.ToHexStringLower(SHA256.HashData(foto.Original.Webp));
        var meta = new Metadados(id, foto.Original.Largura, foto.Original.Altura, foto.Original.Webp.Length, sha, _relogio.GetUtcNow());

        var gravados = new List<string>();
        try
        {
            // Versões primeiro e metadados por último: uma foto só "existe" quando o .json está gravado.
            foreach (var versao in foto.Versoes)
            {
                gravados.Add(await GravarArquivoAsync(CaminhoDaVersao(id, versao.Nome), versao.Webp, ct));
            }
            gravados.Add(await GravarArquivoAsync(CaminhoDoOriginal(id), foto.Original.Webp, ct));
            gravados.Add(await GravarArquivoAsync(CaminhoDosMetadados(id), JsonSerializer.SerializeToUtf8Bytes(meta), ct));
        }
        catch
        {
            foreach (var arquivo in gravados)
            {
                File.Delete(arquivo);
            }
            throw;
        }

        return new FotoArmazenada(id, meta.Largura, meta.Altura, meta.Bytes, sha, foto.Versoes.Select(v => v.Nome).ToList());
    }

    /// <summary>Caminho de uma versão pública, ou null se o id/versão não forem válidos ou o arquivo não existir.</summary>
    public string? Versao(string id, string versao)
    {
        if (!Versoes.IdValido(id) || !Versoes.Publicas.Contains(versao))
        {
            return null;
        }
        var caminho = CaminhoDaVersao(id, versao);
        return File.Exists(caminho) ? caminho : null;
    }

    public bool Apagar(string id)
    {
        if (!Versoes.IdValido(id))
        {
            return false;
        }

        // Metadados primeiro: a foto deixa de "existir" mesmo que algo falhe depois.
        var existia = File.Exists(CaminhoDosMetadados(id));
        File.Delete(CaminhoDosMetadados(id));
        foreach (var versao in Versoes.Publicas)
        {
            File.Delete(CaminhoDaVersao(id, versao));
        }
        File.Delete(CaminhoDoOriginal(id));
        return existia;
    }

    public PaginaDeFotos Listar(int pagina, int tamanho = 200)
    {
        pagina = Math.Max(1, pagina);
        // Ids são UUID v7: a ordem do nome já é a ordem de criação.
        var arquivos = Directory.EnumerateFiles(Path.Combine(_raiz, "meta"), "*.json", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho + 1)
            .ToList();

        var fotos = arquivos.Take(tamanho)
            .Select(LerMetadados)
            .OfType<Metadados>()
            .Select(m => new FotoListada(m.Id, m.CriadaEm, m.Bytes, m.Sha256))
            .ToList();
        return new PaginaDeFotos(fotos, pagina, arquivos.Count > tamanho);
    }

    public UsoDoDisco Uso()
    {
        var fotos = Directory.EnumerateFiles(Path.Combine(_raiz, "meta"), "*.json", SearchOption.AllDirectories).Count();
        var usados = new DirectoryInfo(_raiz).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        var disco = new DriveInfo(_raiz);
        return new UsoDoDisco(fotos, usados, disco.AvailableFreeSpace, disco.TotalSize);
    }

    /// <summary>Ids de todas as fotos com original (para regerar versões).</summary>
    public IEnumerable<string> Ids() =>
        Directory.EnumerateFiles(Path.Combine(_raiz, "originais"), "*.webp", SearchOption.AllDirectories)
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(Versoes.IdValido);

    public Task<byte[]> LerOriginalAsync(string id, CancellationToken ct) => File.ReadAllBytesAsync(CaminhoDoOriginal(id), ct);

    public async Task SubstituirVersoesAsync(string id, IEnumerable<VersaoGerada> versoes, CancellationToken ct)
    {
        foreach (var versao in versoes)
        {
            await GravarArquivoAsync(CaminhoDaVersao(id, versao.Nome), versao.Webp, ct, substituir: true);
        }
    }

    /// <summary>Testa se o volume aceita gravação (usado pelo /saude).</summary>
    public bool Gravavel()
    {
        try
        {
            var teste = Path.Combine(_raiz, "tmp", $"saude-{Guid.NewGuid():N}");
            File.WriteAllBytes(teste, [1]);
            File.Delete(teste);
            return new DriveInfo(_raiz).AvailableFreeSpace > 50L * 1024 * 1024;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static Metadados? LerMetadados(string arquivo)
    {
        try
        {
            return JsonSerializer.Deserialize<Metadados>(File.ReadAllBytes(arquivo));
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return null;
        }
    }

    private string CaminhoDaVersao(string id, string versao) => Combinar("versoes", versao, id[..2], id[2..4], $"{id}.webp");
    private string CaminhoDoOriginal(string id) => Combinar("originais", id[..2], id[2..4], $"{id}.webp");
    private string CaminhoDosMetadados(string id) => Combinar("meta", id[..2], id[2..4], $"{id}.json");

    private string Combinar(params string[] partes)
    {
        var caminho = Path.GetFullPath(Path.Combine([_raiz, .. partes]));
        // Defesa extra: mesmo com entradas já validadas, nunca sai da pasta do acervo.
        return caminho.StartsWith(_raiz + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? caminho
            : throw new InvalidOperationException("Caminho fora do acervo.");
    }

    private async Task<string> GravarArquivoAsync(string destino, byte[] conteudo, CancellationToken ct, bool substituir = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        var temporario = Path.Combine(_raiz, "tmp", Guid.NewGuid().ToString("N"));
        await File.WriteAllBytesAsync(temporario, conteudo, ct);
        File.Move(temporario, destino, overwrite: substituir);
        return destino;
    }
}
