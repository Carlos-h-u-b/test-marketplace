using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Velas.Domain.Comum;
using Velas.Infrastructure.Identidade;

namespace Velas.Infrastructure.Dados.Configuracoes;

internal sealed class UsuarioConfiguracao : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("usuarios");
        b.Property(x => x.Nome).HasMaxLength(Limites.Nome);
        // E-mail único também no banco (o Identity só checa no código; dois cadastros simultâneos passariam).
        b.HasIndex(x => x.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
    }
}

internal sealed class PapelConfiguracao : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> b) => b.ToTable("papeis");
}

internal sealed class UsuarioPapelConfiguracao : IEntityTypeConfiguration<IdentityUserRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> b) => b.ToTable("usuarios_papeis");
}

internal sealed class UsuarioClaimConfiguracao : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> b) => b.ToTable("usuarios_claims");
}

internal sealed class UsuarioLoginConfiguracao : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> b) => b.ToTable("usuarios_logins_externos");
}

internal sealed class UsuarioTokenConfiguracao : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> b) => b.ToTable("usuarios_tokens");
}

internal sealed class PapelClaimConfiguracao : IEntityTypeConfiguration<IdentityRoleClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRoleClaim<Guid>> b) => b.ToTable("papeis_claims");
}
