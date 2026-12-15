using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Velas.Domain.Auditoria;

namespace Velas.Infrastructure.Dados.Configuracoes;

internal sealed class AuditoriaConfiguracao : IEntityTypeConfiguration<RegistroDeAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroDeAuditoria> b)
    {
        b.ToTable("auditoria");
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.Acao).HasMaxLength(40);
        b.Property(x => x.Entidade).HasMaxLength(40);
        b.Property(x => x.Detalhes).HasMaxLength(1000);
        b.HasIndex(x => x.CriadoEm);
        b.HasIndex(x => new { x.Entidade, x.EntidadeId });
    }
}
