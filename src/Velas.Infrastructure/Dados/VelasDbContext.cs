using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Velas.Domain.Auditoria;
using Velas.Domain.Catalogo;
using Velas.Domain.Comum;
using Velas.Infrastructure.Identidade;

namespace Velas.Infrastructure.Dados;

/// <summary>
/// Contexto do EF Core. Todo acesso a dados passa por aqui, com consultas LINQ parametrizadas.
/// É proibido montar SQL concatenando strings (veja docs/seguranca.md).
/// </summary>
public sealed class VelasDbContext
    : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>, IDataProtectionKeyContext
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

    public DbSet<RegistroDeAuditoria> Auditoria => Set<RegistroDeAuditoria>();

    /// <summary>Chaves do ASP.NET Core Data Protection (cookies de login e antiforgery).</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Esquema);
        builder.ApplyConfigurationsFromAssembly(typeof(VelasDbContext).Assembly);
        builder.Entity<DataProtectionKey>().ToTable("chaves_data_protection");
        builder.Entity<IdentityUserPasskey<Guid>>().ToTable("usuarios_passkeys");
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
