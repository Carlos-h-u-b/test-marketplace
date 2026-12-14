using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Velas.Infrastructure.Dados;

namespace Velas.IntegrationTests;

/// <summary>Sobe a aplicação em memória, no ambiente de produção, ligada ao PostgreSQL de teste.</summary>
public sealed class FabricaDaLoja : WebApplicationFactory<Program>
{
    public const string Host = "loja.example";

    private readonly Dictionary<string, string?> _config;

    public FabricaDaLoja(BancoDeTeste banco)
    {
        _config = new()
        {
            ["https_port"] = "443",
            // Host "de produção" fictício: o HSTS é omitido de propósito para localhost.
            ["AllowedHosts"] = Host,
            [$"ConnectionStrings:{ConfiguracaoDoBanco.NomeDaConexao}"] = banco.ConexaoApp,
        };
    }

    public string Ambiente { get; init; } = "Production";

    public FabricaDaLoja ComConfiguracao(string chave, string valor)
    {
        _config[chave] = valor;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Ambiente);
        foreach (var (chave, valor) in _config)
        {
            builder.UseSetting(chave, valor);
        }
    }

    public HttpClient ClienteHttps() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri($"https://{Host}"),
        AllowAutoRedirect = false,
    });
}
