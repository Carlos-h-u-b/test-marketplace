using Velas.Imagens.Contratos;

namespace Velas.Imagens.Tests;

public class AssinaturaInternaTests
{
    private static readonly byte[] Segredo = new byte[32];

    [Fact]
    public void Aceita_segredo_anterior_durante_a_troca()
    {
        var antigo = Enumerable.Repeat((byte)7, 32).ToArray();
        var agora = DateTimeOffset.UtcNow;
        var assinatura = AssinaturaInterna.Calcular(antigo, "GET", "/interno/uso", agora.ToUnixTimeSeconds(), []);

        Assert.True(AssinaturaInterna.Conferir([Segredo, antigo], "GET", "/interno/uso", agora.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), assinatura, [], agora));
        Assert.False(AssinaturaInterna.Conferir([Segredo], "GET", "/interno/uso", agora.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), assinatura, [], agora));
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é base64")]
    [InlineData("AAAA")] // 3 bytes
    public void Recusa_segredo_fraco(string base64) =>
        Assert.Throws<InvalidOperationException>(() => AssinaturaInterna.LerSegredo(base64, "teste"));

    [Theory]
    [InlineData(null, "x")]
    [InlineData("abc", "x")]
    [InlineData("-5", "x")]
    public void Recusa_cabecalhos_malformados(string? data, string assinatura) =>
        Assert.False(AssinaturaInterna.Conferir([Segredo], "GET", "/", data, assinatura, [], DateTimeOffset.UtcNow));
}
