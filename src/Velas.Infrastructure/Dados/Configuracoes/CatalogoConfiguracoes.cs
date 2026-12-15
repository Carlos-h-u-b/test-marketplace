using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Velas.Domain.Catalogo;
using Velas.Domain.Comum;

namespace Velas.Infrastructure.Dados.Configuracoes;

// As restrições (CHECK, UNIQUE, FK) repetem no banco as regras do domínio: mesmo que um bug
// ou um acesso indevido tente gravar dado inválido, o PostgreSQL recusa.

internal sealed class CategoriaConfiguracao : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> b)
    {
        b.ToTable("categorias");
        b.Property(x => x.Nome).HasMaxLength(Limites.Nome);
        b.Property(x => x.Slug).HasMaxLength(Limites.Slug);
        b.HasIndex(x => x.Slug).IsUnique();
    }
}

internal sealed class AromaConfiguracao : IEntityTypeConfiguration<Aroma>
{
    public void Configure(EntityTypeBuilder<Aroma> b)
    {
        b.ToTable("aromas");
        b.Property(x => x.Nome).HasMaxLength(Limites.Nome);
        b.Property(x => x.Familia).HasMaxLength(Limites.Nome);
        b.HasIndex(x => x.Nome).IsUnique();
    }
}

internal sealed class VelaConfiguracao : IEntityTypeConfiguration<Vela>
{
    public void Configure(EntityTypeBuilder<Vela> b)
    {
        b.ToTable("velas", t =>
        {
            t.HasCheckConstraint("ck_velas_nota", "nota_media_centesimos BETWEEN 0 AND 500");
            t.HasCheckConstraint("ck_velas_total_avaliacoes", "total_avaliacoes >= 0");
        });
        b.Property(x => x.Nome).HasMaxLength(Limites.Nome);
        b.Property(x => x.Slug).HasMaxLength(Limites.Slug);
        b.Property(x => x.Descricao).HasMaxLength(Limites.Descricao);
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => new { x.Ativa, x.Destaque });
        b.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Variacoes).WithOne().HasForeignKey(x => x.VelaId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Imagens).WithOne().HasForeignKey(x => x.VelaId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Variacoes).HasField("_variacoes");
        b.Navigation(x => x.Imagens).HasField("_imagens");
    }
}

internal sealed class VariacaoVelaConfiguracao : IEntityTypeConfiguration<VariacaoVela>
{
    public void Configure(EntityTypeBuilder<VariacaoVela> b)
    {
        b.ToTable("variacoes_vela", t =>
        {
            t.HasCheckConstraint("ck_variacoes_preco", "preco_centavos > 0");
            t.HasCheckConstraint("ck_variacoes_estoque", "estoque >= 0 AND estoque_reservado >= 0 AND estoque_reservado <= estoque");
            t.HasCheckConstraint("ck_variacoes_estoque_minimo", "estoque_minimo >= 0");
            t.HasCheckConstraint("ck_variacoes_peso", "peso_gramas > 0");
            t.HasCheckConstraint("ck_variacoes_queima", "tempo_queima_horas >= 0");
            t.HasCheckConstraint("ck_variacoes_tamanho", "tamanho BETWEEN 1 AND 3");
        });
        b.Property(x => x.Sku).HasMaxLength(Limites.Sku);
        b.HasIndex(x => x.Sku).IsUnique();
        // Um aroma/tamanho por vela, inclusive para velas sem aroma (NULL conta como valor igual).
        b.HasIndex(x => new { x.VelaId, x.AromaId, x.Tamanho }).IsUnique().AreNullsDistinct(false);
        b.HasOne<Aroma>().WithMany().HasForeignKey(x => x.AromaId).OnDelete(DeleteBehavior.Restrict);
        b.Ignore(x => x.EstoqueDisponivel);
        b.Ignore(x => x.EstoqueBaixo);
        // Concorrência otimista com a coluna de sistema xmin: duas edições simultâneas
        // do estoque não sobrescrevem uma à outra em silêncio.
        b.Property<uint>("Versao").IsRowVersion();
    }
}

internal sealed class ImagemVelaConfiguracao : IEntityTypeConfiguration<ImagemVela>
{
    public void Configure(EntityTypeBuilder<ImagemVela> b)
    {
        b.ToTable("imagens_vela", t =>
        {
            t.HasCheckConstraint("ck_imagens_url_https", "url LIKE 'https://%'");
            t.HasCheckConstraint("ck_imagens_ordem", "ordem >= 0");
        });
        b.Property(x => x.Url).HasMaxLength(Limites.Url);
        b.Property(x => x.TextoAlternativo).HasMaxLength(Limites.TextoAlternativo);
        b.Property(x => x.IdExterno).HasMaxLength(Limites.IdExterno);
        b.HasIndex(x => x.IdExterno).IsUnique();
        b.HasIndex(x => new { x.VelaId, x.Ordem });
    }
}
