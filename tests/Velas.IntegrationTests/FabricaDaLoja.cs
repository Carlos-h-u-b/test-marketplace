using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Velas.IntegrationTests;

/// <summary>Sobe a aplicação em memória, no ambiente de produção, para testar a configuração real.</summary>
public class FabricaDaLoja : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string?> _config = new()
    {
        ["https_port"] = "443",
        // Host "de produção" fictício: o HSTS é omitido de propósito para localhost.
        ["AllowedHosts"] = Host,
    };

    public const string Host = "loja.example";

    public FabricaDaLoja ComConfiguracao(string chave, string valor)
    {
        _config[chave] = valor;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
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
