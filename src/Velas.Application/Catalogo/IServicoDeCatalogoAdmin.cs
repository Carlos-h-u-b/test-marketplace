using Velas.Application.Comum;
using Velas.Domain.Catalogo;

namespace Velas.Application.Catalogo;

/// <summary>
/// Operações do painel sobre o catálogo. Toda alteração grava um registro de auditoria com o
/// administrador responsável. A autorização (papel ADMIN + 2FA) é feita antes, na camada web.
/// </summary>
public interface IServicoDeCatalogoAdmin
{
    Task<ResumoDoPainel> ResumoAsync(CancellationToken ct = default);

    Task<IReadOnlyList<CategoriaItem>> CategoriasAsync(CancellationToken ct = default);
    Task<Resultado> SalvarCategoriaAsync(Guid adminId, Guid? id, string nome, string? slug, int ordem, CancellationToken ct = default);
    Task<Resultado> ExcluirCategoriaAsync(Guid adminId, Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<AromaItem>> AromasAsync(CancellationToken ct = default);
    Task<Resultado> SalvarAromaAsync(Guid adminId, Guid? id, string nome, string familia, CancellationToken ct = default);
    Task<Resultado> ExcluirAromaAsync(Guid adminId, Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<VelaItem>> VelasAsync(CancellationToken ct = default);
    Task<VelaDetalhe?> VelaAsync(Guid id, CancellationToken ct = default);
    Task<Resultado> SalvarVelaAsync(Guid adminId, Guid? id, DadosDaVela dados, CancellationToken ct = default);
    Task<Resultado> DefinirVelaAtivaAsync(Guid adminId, Guid id, bool ativa, CancellationToken ct = default);
    Task<Resultado> DefinirDestaqueAsync(Guid adminId, Guid id, bool destaque, CancellationToken ct = default);

    Task<Resultado> AdicionarVariacaoAsync(Guid adminId, Guid velaId, NovaVariacao dados, CancellationToken ct = default);
    Task<Resultado> AlterarVariacaoAsync(Guid adminId, Guid variacaoId, AlteracaoDeVariacao dados, CancellationToken ct = default);

    /// <summary>Valida o arquivo (tipo real, tamanho, dimensões), remove metadados e envia ao serviço de imagens.</summary>
    Task<Resultado> AdicionarImagemAsync(Guid adminId, Guid velaId, byte[] arquivo, string textoAlternativo, CancellationToken ct = default);
    Task<Resultado> AlterarTextoDaImagemAsync(Guid adminId, Guid velaId, Guid imagemId, string textoAlternativo, CancellationToken ct = default);
    Task<Resultado> MoverImagemAsync(Guid adminId, Guid velaId, Guid imagemId, int direcao, CancellationToken ct = default);
    Task<Resultado> ExcluirImagemAsync(Guid adminId, Guid velaId, Guid imagemId, CancellationToken ct = default);

    /// <summary>Todas as fotos do serviço de imagens, com a vela em que estão (ou órfãs) e o uso do disco.</summary>
    Task<BibliotecaDeFotos> BibliotecaAsync(CancellationToken ct = default);

    /// <summary>Apaga do serviço uma foto que não está em nenhuma vela há mais de 24 horas.</summary>
    Task<Resultado> ExcluirFotoOrfaAsync(Guid adminId, string idExterno, CancellationToken ct = default);

    Task<IReadOnlyList<RegistroItem>> AuditoriaAsync(int quantidade, CancellationToken ct = default);
}

public sealed record ResumoDoPainel(int VelasAtivas, int VelasInativas, IReadOnlyList<EstoqueBaixoItem> EstoqueBaixo);
public sealed record EstoqueBaixoItem(Guid VelaId, string Vela, string Sku, int Disponivel, int Minimo);
public sealed record CategoriaItem(Guid Id, string Nome, string Slug, int Ordem, int TotalVelas);
public sealed record AromaItem(Guid Id, string Nome, string Familia, int TotalVariacoes);
public sealed record VelaItem(Guid Id, string Nome, string Categoria, bool Ativa, bool Destaque, int Variacoes, int EstoqueTotal);

public sealed record VelaDetalhe(
    Guid Id, Guid CategoriaId, string Nome, string Slug, string Descricao, TipoCera TipoCera,
    bool Ativa, bool Destaque, IReadOnlyList<VariacaoDetalhe> Variacoes, IReadOnlyList<ImagemDetalhe> Imagens);

public sealed record ImagemDetalhe(Guid Id, string IdExterno, string TextoAlternativo, int Ordem);

public sealed record VariacaoDetalhe(
    Guid Id, Guid? AromaId, string? Aroma, Tamanho Tamanho, string Sku, int PrecoCentavos,
    int Estoque, int EstoqueReservado, int EstoqueMinimo, int PesoGramas, int TempoQueimaHoras);

public sealed record DadosDaVela(Guid CategoriaId, string Nome, string? Slug, string Descricao, TipoCera TipoCera);
public sealed record NovaVariacao(Guid? AromaId, Tamanho Tamanho, string Sku, int PrecoCentavos, int Estoque, int PesoGramas, int TempoQueimaHoras, int EstoqueMinimo);
public sealed record AlteracaoDeVariacao(int PrecoCentavos, int Estoque, int PesoGramas, int TempoQueimaHoras, int EstoqueMinimo);
public sealed record RegistroItem(DateTimeOffset Quando, Guid UsuarioId, string? EmailDoUsuario, string Acao, string Entidade, Guid EntidadeId, string? Detalhes);

public sealed record FotoDaBiblioteca(string IdExterno, DateTimeOffset CriadaEm, long Bytes, Guid? VelaId, string? Vela, string? TextoAlternativo, bool Orfa);
public sealed record BibliotecaDeFotos(IReadOnlyList<FotoDaBiblioteca> Fotos, Velas.Imagens.Contratos.UsoDoDisco? Uso, string? Erro);
