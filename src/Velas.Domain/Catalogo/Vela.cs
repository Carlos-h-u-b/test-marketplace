using Velas.Domain.Comum;

namespace Velas.Domain.Catalogo;

/// <summary>Produto do catálogo. O que é vendido de fato é uma <see cref="VariacaoVela"/>.</summary>
public sealed class Vela : Entidade
{
    private readonly List<VariacaoVela> _variacoes = [];
    private readonly List<ImagemVela> _imagens = [];

    private Vela() { Nome = null!; Slug = null!; Descricao = null!; }

    public Vela(Guid categoriaId, string nome, string slug, string descricao, TipoCera tipoCera)
    {
        CategoriaId = categoriaId;
        Nome = Garantir.TextoObrigatorio(nome, Limites.Nome, nameof(nome));
        Slug = Garantir.Slug(slug, nameof(slug));
        Descricao = Garantir.TextoObrigatorio(descricao, Limites.Descricao, nameof(descricao));
        TipoCera = Enum.IsDefined(tipoCera) ? tipoCera : throw new ArgumentOutOfRangeException(nameof(tipoCera));
        // Começa fora da vitrine: só vai à venda depois de ter variação (preço e estoque).
        Ativa = false;
    }

    public Guid CategoriaId { get; private set; }
    public string Nome { get; private set; }
    public string Slug { get; private set; }
    public string Descricao { get; private set; }
    public TipoCera TipoCera { get; private set; }
    public bool Destaque { get; private set; }
    public bool Ativa { get; private set; }

    /// <summary>Nota média × 100 (ex.: 4,75 = 475), desnormalizada para listagem rápida.</summary>
    public int NotaMediaCentesimos { get; private set; }
    public int TotalAvaliacoes { get; private set; }

    public IReadOnlyList<VariacaoVela> Variacoes => _variacoes;
    public IReadOnlyList<ImagemVela> Imagens => _imagens;

    public void AlterarDados(Guid categoriaId, string nome, string slug, string descricao, TipoCera tipoCera)
    {
        CategoriaId = categoriaId;
        Nome = Garantir.TextoObrigatorio(nome, Limites.Nome, nameof(nome));
        Slug = Garantir.Slug(slug, nameof(slug));
        Descricao = Garantir.TextoObrigatorio(descricao, Limites.Descricao, nameof(descricao));
        TipoCera = Enum.IsDefined(tipoCera) ? tipoCera : throw new ArgumentOutOfRangeException(nameof(tipoCera));
    }

    /// <summary>Põe a vela à venda. Exige ao menos uma variação (é ela que tem preço e estoque).</summary>
    public void Ativar()
    {
        if (_variacoes.Count == 0)
        {
            throw new RegraDeNegocioException("Adicione pelo menos uma variação antes de pôr a vela à venda.");
        }
        Ativa = true;
    }
    public void Desativar() => Ativa = false;
    public void DefinirDestaque(bool destaque) => Destaque = destaque;

    public VariacaoVela AdicionarVariacao(
        Guid? aromaId, Tamanho tamanho, string sku, int precoCentavos, int estoque,
        int pesoGramas, int tempoQueimaHoras, int estoqueMinimo = 0)
    {
        if (_variacoes.Exists(v => v.AromaId == aromaId && v.Tamanho == tamanho))
        {
            throw new RegraDeNegocioException("Já existe uma variação com este aroma e tamanho.");
        }

        var variacao = new VariacaoVela(Id, aromaId, tamanho, sku, precoCentavos, estoque,
            pesoGramas, tempoQueimaHoras, estoqueMinimo);
        _variacoes.Add(variacao);
        return variacao;
    }

    /// <summary>Limite de fotos por vela (evita abuso de armazenamento e páginas pesadas).</summary>
    public const int MaximoDeImagens = 10;

    public ImagemVela AdicionarImagem(string url, string idExterno, string textoAlternativo)
    {
        if (_imagens.Count >= MaximoDeImagens)
        {
            throw new RegraDeNegocioException($"Cada vela pode ter no máximo {MaximoDeImagens} fotos.");
        }

        var ordem = _imagens.Count == 0 ? 0 : _imagens.Max(i => i.Ordem) + 1;
        var imagem = new ImagemVela(Id, url, idExterno, textoAlternativo, ordem);
        _imagens.Add(imagem);
        return imagem;
    }

    public ImagemVela RemoverImagem(Guid imagemId)
    {
        var imagem = _imagens.Find(i => i.Id == imagemId) ?? throw new RegraDeNegocioException("Foto não encontrada nesta vela.");
        _imagens.Remove(imagem);
        Renumerar();
        return imagem;
    }

    /// <summary>Move a foto uma posição para frente (-1) ou para trás (+1). A primeira é a foto principal.</summary>
    public void MoverImagem(Guid imagemId, int direcao)
    {
        var ordenadas = _imagens.OrderBy(i => i.Ordem).ToList();
        var indice = ordenadas.FindIndex(i => i.Id == imagemId);
        if (indice < 0)
        {
            throw new RegraDeNegocioException("Foto não encontrada nesta vela.");
        }

        var destino = indice + Math.Sign(direcao);
        if (destino < 0 || destino >= ordenadas.Count)
        {
            return;
        }

        (ordenadas[indice], ordenadas[destino]) = (ordenadas[destino], ordenadas[indice]);
        for (var i = 0; i < ordenadas.Count; i++)
        {
            ordenadas[i].DefinirOrdem(i);
        }
    }

    private void Renumerar()
    {
        var ordem = 0;
        foreach (var imagem in _imagens.OrderBy(i => i.Ordem))
        {
            imagem.DefinirOrdem(ordem++);
        }
    }
}
