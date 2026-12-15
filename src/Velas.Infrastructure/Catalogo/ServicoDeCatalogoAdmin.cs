using Microsoft.EntityFrameworkCore;
using Npgsql;
using Velas.Application.Catalogo;
using Velas.Application.Comum;
using Velas.Domain.Auditoria;
using Velas.Domain.Catalogo;
using Velas.Domain.Comum;
using Velas.Infrastructure.Dados;

namespace Velas.Infrastructure.Catalogo;

internal sealed class ServicoDeCatalogoAdmin : IServicoDeCatalogoAdmin
{
    private readonly VelasDbContext _db;
    private readonly TimeProvider _relogio;

    public ServicoDeCatalogoAdmin(VelasDbContext db, TimeProvider relogio)
    {
        _db = db;
        _relogio = relogio;
    }

    // ---------- Consultas (somente leitura, sem rastreamento) ----------

    public async Task<ResumoDoPainel> ResumoAsync(CancellationToken ct = default)
    {
        var ativas = await _db.Velas.CountAsync(v => v.Ativa, ct);
        var inativas = await _db.Velas.CountAsync(v => !v.Ativa, ct);
        var linhas = await _db.Variacoes.AsNoTracking()
            .Where(x => x.Estoque - x.EstoqueReservado <= x.EstoqueMinimo)
            .Join(_db.Velas, x => x.VelaId, v => v.Id, (x, v) => new
            {
                VelaId = v.Id, Vela = v.Nome, x.Sku, Disponivel = x.Estoque - x.EstoqueReservado, Minimo = x.EstoqueMinimo,
            })
            .OrderBy(x => x.Disponivel).ThenBy(x => x.Vela).Take(50)
            .ToListAsync(ct);
        var baixo = linhas.ConvertAll(x => new EstoqueBaixoItem(x.VelaId, x.Vela, x.Sku, x.Disponivel, x.Minimo));
        return new ResumoDoPainel(ativas, inativas, baixo);
    }

    public async Task<IReadOnlyList<CategoriaItem>> CategoriasAsync(CancellationToken ct = default) =>
        await _db.Categorias.AsNoTracking()
            .OrderBy(c => c.Ordem).ThenBy(c => c.Nome)
            .Select(c => new CategoriaItem(c.Id, c.Nome, c.Slug, c.Ordem, _db.Velas.Count(v => v.CategoriaId == c.Id)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AromaItem>> AromasAsync(CancellationToken ct = default) =>
        await _db.Aromas.AsNoTracking()
            .OrderBy(a => a.Nome)
            .Select(a => new AromaItem(a.Id, a.Nome, a.Familia, _db.Variacoes.Count(x => x.AromaId == a.Id)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<VelaItem>> VelasAsync(CancellationToken ct = default) =>
        await _db.Velas.AsNoTracking()
            .OrderBy(v => v.Nome)
            .Select(v => new VelaItem(
                v.Id, v.Nome,
                _db.Categorias.Where(c => c.Id == v.CategoriaId).Select(c => c.Nome).First(),
                v.Ativa, v.Destaque, v.Variacoes.Count, v.Variacoes.Sum(x => x.Estoque)))
            .ToListAsync(ct);

    public async Task<VelaDetalhe?> VelaAsync(Guid id, CancellationToken ct = default)
    {
        var vela = await _db.Velas.AsNoTracking().Include(v => v.Variacoes).SingleOrDefaultAsync(v => v.Id == id, ct);
        if (vela is null)
        {
            return null;
        }

        var aromas = await _db.Aromas.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.Nome, ct);
        var variacoes = vela.Variacoes
            .OrderBy(x => NomeDoAroma(aromas, x.AromaId) ?? "").ThenBy(x => x.Tamanho)
            .Select(x => new VariacaoDetalhe(
                x.Id, x.AromaId, NomeDoAroma(aromas, x.AromaId), x.Tamanho, x.Sku,
                x.PrecoCentavos, x.Estoque, x.EstoqueReservado, x.EstoqueMinimo, x.PesoGramas, x.TempoQueimaHoras))
            .ToList();
        return new VelaDetalhe(vela.Id, vela.CategoriaId, vela.Nome, vela.Slug, vela.Descricao, vela.TipoCera, vela.Ativa, vela.Destaque, variacoes);
    }

    private static string? NomeDoAroma(Dictionary<Guid, string> aromas, Guid? id) =>
        id is { } a && aromas.TryGetValue(a, out var nome) ? nome : null;

    public async Task<IReadOnlyList<RegistroItem>> AuditoriaAsync(int quantidade, CancellationToken ct = default) =>
        await _db.Auditoria.AsNoTracking()
            .OrderByDescending(r => r.Id)
            .Take(Math.Clamp(quantidade, 1, 500))
            .Select(r => new RegistroItem(r.CriadoEm, r.UsuarioId,
                _db.Users.Where(u => u.Id == r.UsuarioId).Select(u => u.Email).FirstOrDefault(),
                r.Acao, r.Entidade, r.EntidadeId, r.Detalhes))
            .ToListAsync(ct);

    // ---------- Categorias ----------

    public Task<Resultado> SalvarCategoriaAsync(Guid adminId, Guid? id, string nome, string? slug, int ordem, CancellationToken ct = default) =>
        Executar(async () =>
        {
            var slugFinal = string.IsNullOrWhiteSpace(slug) ? Texto.Slugificar(nome) : slug.Trim();
            Categoria categoria;
            if (id is null)
            {
                categoria = new Categoria(nome, slugFinal, ordem);
                _db.Categorias.Add(categoria);
                Auditar(adminId, "criar", "categoria", categoria.Id, $"nome: {categoria.Nome}");
            }
            else
            {
                categoria = await _db.Categorias.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new NaoEncontrado();
                var antes = categoria.Nome;
                categoria.Alterar(nome, slugFinal, ordem);
                Auditar(adminId, "alterar", "categoria", categoria.Id, $"nome: {antes} → {categoria.Nome}");
            }
            await _db.SaveChangesAsync(ct);
            return categoria.Id;
        }, "Já existe uma categoria com esse endereço (slug).");

    public Task<Resultado> ExcluirCategoriaAsync(Guid adminId, Guid id, CancellationToken ct = default) =>
        Executar(async () =>
        {
            var categoria = await _db.Categorias.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new NaoEncontrado();
            _db.Categorias.Remove(categoria);
            Auditar(adminId, "excluir", "categoria", id, $"nome: {categoria.Nome}");
            await _db.SaveChangesAsync(ct);
            return id;
        }, emUso: "Esta categoria tem velas. Mova-as para outra categoria antes de excluir.");

    // ---------- Aromas ----------

    public Task<Resultado> SalvarAromaAsync(Guid adminId, Guid? id, string nome, string familia, CancellationToken ct = default) =>
        Executar(async () =>
        {
            Aroma aroma;
            if (id is null)
            {
                aroma = new Aroma(nome, familia);
                _db.Aromas.Add(aroma);
                Auditar(adminId, "criar", "aroma", aroma.Id, $"nome: {aroma.Nome}");
            }
            else
            {
                aroma = await _db.Aromas.SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw new NaoEncontrado();
                var antes = aroma.Nome;
                aroma.Alterar(nome, familia);
                Auditar(adminId, "alterar", "aroma", aroma.Id, $"nome: {antes} → {aroma.Nome}");
            }
            await _db.SaveChangesAsync(ct);
            return aroma.Id;
        }, "Já existe um aroma com esse nome.");

    public Task<Resultado> ExcluirAromaAsync(Guid adminId, Guid id, CancellationToken ct = default) =>
        Executar(async () =>
        {
            var aroma = await _db.Aromas.SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw new NaoEncontrado();
            _db.Aromas.Remove(aroma);
            Auditar(adminId, "excluir", "aroma", id, $"nome: {aroma.Nome}");
            await _db.SaveChangesAsync(ct);
            return id;
        }, emUso: "Este aroma é usado por variações de velas e não pode ser excluído.");

    // ---------- Velas ----------

    public Task<Resultado> SalvarVelaAsync(Guid adminId, Guid? id, DadosDaVela dados, CancellationToken ct = default) =>
        Executar(async () =>
        {
            if (!await _db.Categorias.AnyAsync(c => c.Id == dados.CategoriaId, ct))
            {
                throw new ArgumentException("Escolha uma categoria válida.");
            }

            var slug = string.IsNullOrWhiteSpace(dados.Slug) ? Texto.Slugificar(dados.Nome) : dados.Slug.Trim();
            Vela vela;
            if (id is null)
            {
                vela = new Vela(dados.CategoriaId, dados.Nome, slug, dados.Descricao, dados.TipoCera);
                _db.Velas.Add(vela);
                Auditar(adminId, "criar", "vela", vela.Id, $"nome: {vela.Nome}");
            }
            else
            {
                vela = await _db.Velas.SingleOrDefaultAsync(v => v.Id == id, ct) ?? throw new NaoEncontrado();
                vela.AlterarDados(dados.CategoriaId, dados.Nome, slug, dados.Descricao, dados.TipoCera);
                Auditar(adminId, "alterar", "vela", vela.Id, $"nome: {vela.Nome}");
            }
            await _db.SaveChangesAsync(ct);
            return vela.Id;
        }, "Já existe uma vela com esse endereço (slug).");

    public Task<Resultado> DefinirVelaAtivaAsync(Guid adminId, Guid id, bool ativa, CancellationToken ct = default) =>
        Executar(async () =>
        {
            var vela = await _db.Velas.Include(v => v.Variacoes).SingleOrDefaultAsync(v => v.Id == id, ct) ?? throw new NaoEncontrado();
            if (ativa) { vela.Ativar(); } else { vela.Desativar(); }
            Auditar(adminId, ativa ? "ativar" : "desativar", "vela", id, $"nome: {vela.Nome}");
            await _db.SaveChangesAsync(ct);
            return id;
        });

    public Task<Resultado> DefinirDestaqueAsync(Guid adminId, Guid id, bool destaque, CancellationToken ct = default) =>
        Executar(async () =>
        {
            var vela = await _db.Velas.SingleOrDefaultAsync(v => v.Id == id, ct) ?? throw new NaoEncontrado();
            vela.DefinirDestaque(destaque);
            Auditar(adminId, destaque ? "destacar" : "remover destaque", "vela", id, $"nome: {vela.Nome}");
            await _db.SaveChangesAsync(ct);
            return id;
        });

    // ---------- Variações ----------

    public Task<Resultado> AdicionarVariacaoAsync(Guid adminId, Guid velaId, NovaVariacao dados, CancellationToken ct = default) =>
        Executar(async () =>
        {
            var vela = await _db.Velas.Include(v => v.Variacoes).SingleOrDefaultAsync(v => v.Id == velaId, ct) ?? throw new NaoEncontrado();
            if (dados.AromaId is { } aromaId && !await _db.Aromas.AnyAsync(a => a.Id == aromaId, ct))
            {
                throw new ArgumentException("Escolha um aroma válido.");
            }

            var variacao = vela.AdicionarVariacao(dados.AromaId, dados.Tamanho, dados.Sku, dados.PrecoCentavos,
                dados.Estoque, dados.PesoGramas, dados.TempoQueimaHoras, dados.EstoqueMinimo);
            _db.Variacoes.Add(variacao);
            Auditar(adminId, "criar", "variacao", variacao.Id,
                $"vela: {vela.Nome}; sku: {variacao.Sku}; preço: {Dinheiro.Formatar(variacao.PrecoCentavos)}; estoque: {variacao.Estoque}");
            await _db.SaveChangesAsync(ct);
            return variacao.Id;
        }, "Já existe uma variação com esse SKU ou com esse aroma e tamanho.");

    public Task<Resultado> AlterarVariacaoAsync(Guid adminId, Guid variacaoId, AlteracaoDeVariacao dados, CancellationToken ct = default) =>
        Executar(async () =>
        {
            var variacao = await _db.Variacoes.SingleOrDefaultAsync(x => x.Id == variacaoId, ct) ?? throw new NaoEncontrado();
            var (precoAntes, estoqueAntes) = (variacao.PrecoCentavos, variacao.Estoque);

            variacao.AlterarPreco(dados.PrecoCentavos);
            variacao.AjustarEstoque(dados.Estoque);
            variacao.AlterarDados(dados.PesoGramas, dados.TempoQueimaHoras, dados.EstoqueMinimo);

            Auditar(adminId, "alterar", "variacao", variacao.Id,
                $"sku: {variacao.Sku}; preço: {Dinheiro.Formatar(precoAntes)} → {Dinheiro.Formatar(variacao.PrecoCentavos)}; estoque: {estoqueAntes} → {variacao.Estoque}");
            await _db.SaveChangesAsync(ct);
            return variacao.Id;
        }, "Já existe uma variação com esse SKU.");

    // ---------- Infraestrutura ----------

    private void Auditar(Guid adminId, string acao, string entidade, Guid entidadeId, string detalhes) =>
        _db.Auditoria.Add(new RegistroDeAuditoria(adminId, acao, entidade, entidadeId, detalhes, _relogio.GetUtcNow()));

    /// <summary>
    /// Converte falhas esperadas em mensagens amigáveis. Mensagens vêm do nosso código, nunca do banco,
    /// para não vazar detalhes internos. Erros inesperados continuam subindo (e vão para o log).
    /// </summary>
    private async Task<Resultado> Executar(Func<Task<Guid>> acao, string? duplicado = null, string? emUso = null)
    {
        try
        {
            return Resultado.Ok(await acao());
        }
        catch (NaoEncontrado)
        {
            return Resultado.Falha("Registro não encontrado. Ele pode ter sido excluído.");
        }
        catch (ArgumentException e)
        {
            return Resultado.Falha(MensagemDoDominio(e));
        }
        catch (RegraDeNegocioException e)
        {
            return Resultado.Falha(e.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Resultado.Falha("Outra pessoa alterou este registro ao mesmo tempo. Recarregue a página e tente de novo.");
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Resultado.Falha(duplicado ?? "Esse registro já existe.");
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation })
        {
            return Resultado.Falha(emUso ?? "Esse registro está em uso.");
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.CheckViolation })
        {
            return Resultado.Falha("Valores inválidos.");
        }
        finally
        {
            _db.ChangeTracker.Clear();
        }
    }

    // ArgumentException.Message acrescenta " (Parameter 'x')"; mostramos só a frase do domínio.
    private static string MensagemDoDominio(ArgumentException e)
    {
        var i = e.Message.IndexOf(" (Parameter", StringComparison.Ordinal);
        return i > 0 ? e.Message[..i] : e.Message;
    }

    private sealed class NaoEncontrado : Exception;
}
