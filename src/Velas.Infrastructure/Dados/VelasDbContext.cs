using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Velas.Domain.Catalogo;
using Velas.Domain.Comum;

namespace Velas.Infrastructure.Dados;

/// <summary>
/// Contexto do EF Core. Todo acesso a dados passa por aqui, com consultas LINQ parametrizadas.
/// É proibido montar SQL concatenando strings (veja docs/seguranca.md).
/// </summary>
public sealed class VelasDbContext : DbContext, IDataProtectionKeyContext
{
    public const string Esquema = "loja";
    public const string TabelaDeMigracoes = "__ef_migracoes";

    private readonly TimeProvider _relogio;

    public VelasDbContext(DbContextOptions<VelasDbContext> opcoes, TimeProvider? relogio = null)
        : base(opcoes)
    {
        _relogio = relogio ?? TimeProvider.System;
    }

    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Aroma> Aromas => Set<Aroma>();
    public DbSet<Vela> Velas => Set<Vela>();
    public DbSet<VariacaoVela> Variacoes => Set<VariacaoVela>();
    public DbSet<ImagemVela> Imagens => Set<ImagemVela>();

    /// <summary>Chaves do ASP.NET Core Data Protection (cookies de login e antiforgery).</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VelasDbContext).Assembly);
        modelBuilder.Entity<DataProtectionKey>().ToTable("chaves_data_protection");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AplicarAuditoria();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AplicarAuditoria();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void AplicarAuditoria()
    {
        var agora = _relogio.GetUtcNow();
        foreach (var entrada in ChangeTracker.Entries<Entidade>())
        {
            if (entrada.State is EntityState.Added or EntityState.Modified)
            {
                entrada.Entity.MarcarAuditoria(agora, entrada.State == EntityState.Added);
            }
        }
    }
}
