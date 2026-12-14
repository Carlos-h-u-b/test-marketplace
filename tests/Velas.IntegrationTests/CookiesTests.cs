namespace Velas.IntegrationTests;

public class CookiesTests : IClassFixture<FabricaDaLoja>
{
    private readonly HttpClient _cliente;

    public CookiesTests(FabricaDaLoja fabrica) => _cliente = fabrica.ClienteHttps();

    [Fact]
    public async Task Cookie_antiforgery_e_host_only_seguro_httponly_e_samesite_strict()
    {
        using var resposta = await _cliente.GetAsync(new Uri("/", UriKind.Relative));

        Assert.True(resposta.Headers.TryGetValues("Set-Cookie", out var cookies));
        var antiforgery = Assert.Single(cookies, c => c.StartsWith("__Host-velas-af=", StringComparison.Ordinal));
        var atributos = antiforgery.ToLowerInvariant();
        Assert.Contains("; secure", atributos, StringComparison.Ordinal);
        Assert.Contains("; httponly", atributos, StringComparison.Ordinal);
        Assert.Contains("; samesite=strict", atributos, StringComparison.Ordinal);
        Assert.Contains("; path=/", atributos, StringComparison.Ordinal);
        Assert.DoesNotContain("domain=", atributos, StringComparison.Ordinal);
    }
}
