using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Velas.Imagens.Contratos;

namespace Velas.Imagens.Tests;

/// <summary>Sobe o serviço em memória com uma pasta temporária e um segredo de teste.</summary>
public sealed class FabricaDoServico : WebApplicationFactory<Program>
{
    public static readonly byte[] Segredo = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();

    public string Pasta { get; } = Path.Combine(Path.GetTempPath(), "velas-imagens-" + Guid.NewGuid().ToString("N"));

    /// <summary>Simula de qual porta a requisição veio (interna ou pública).</summary>
    public bool PortaInterna { get; set; } = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("Imagens:Pasta", Pasta);
        builder.UseSetting("Imagens:Segredo", Convert.ToBase64String(Segredo));
        builder.ConfigureTestServices(s => s.Replace(ServiceDescriptor.Singleton<IVerificadorDeRede>(new VerificadorFalso(this))));
    }

    public HttpClient Cliente() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public static HttpRequestMessage Assinada(HttpMethod metodo, string caminho, byte[]? corpo = null, DateTimeOffset? quando = null, byte[]? segredo = null)
    {
        corpo ??= [];
        var data = (quando ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var requisicao = new HttpRequestMessage(metodo, caminho);
        if (metodo != HttpMethod.Get && metodo != HttpMethod.Delete)
        {
            requisicao.Content = new ByteArrayContent(corpo);
            requisicao.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        }
        requisicao.Headers.Add(AssinaturaInterna.CabecalhoData, data.ToString(System.Globalization.CultureInfo.InvariantCulture));
        requisicao.Headers.Add(AssinaturaInterna.CabecalhoAssinatura,
            AssinaturaInterna.Calcular(segredo ?? Segredo, metodo.Method, caminho, data, corpo));
        return requisicao;
    }

    public static byte[] Arquivo(string nome) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Imagens", nome));

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (Directory.Exists(Pasta))
        {
            Directory.Delete(Pasta, recursive: true);
        }
    }

    private sealed class VerificadorFalso(FabricaDoServico fabrica) : IVerificadorDeRede
    {
        public bool Interna(HttpContext contexto) => fabrica.PortaInterna;
    }
}
