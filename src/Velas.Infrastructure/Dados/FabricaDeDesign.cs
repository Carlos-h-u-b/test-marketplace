using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Velas.Infrastructure.Dados;

/// <summary>
/// Usada só pelo <c>dotnet ef migrations add</c>, que não conecta ao banco.
/// A string abaixo não tem senha e não serve para nada fora da geração de migrações.
/// </summary>
internal sealed class FabricaDeDesign : IDesignTimeDbContextFactory<VelasDbContext>
{
    public VelasDbContext CreateDbContext(string[] args)
    {
        var opcoes = new DbContextOptionsBuilder<VelasDbContext>();
        ConfiguracaoDoBanco.ConfigurarAvulso(opcoes, "Host=localhost;Database=velas_design");
        return new VelasDbContext(opcoes.Options);
    }
}
