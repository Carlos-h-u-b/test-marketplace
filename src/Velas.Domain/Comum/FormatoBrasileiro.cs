using System.Globalization;

namespace Velas.Domain.Comum;

/// <summary>
/// Números e dinheiro no formato brasileiro ("R$ 1.234,50") sem depender do ICU.
/// As imagens Docker "chiseled" rodam em modo de globalização invariante, onde
/// <c>CultureInfo.GetCultureInfo("pt-BR")</c> lança exceção; o projeto inteiro roda assim
/// (InvariantGlobalization em Directory.Build.props) para os testes pegarem o mesmo problema.
/// </summary>
public static class FormatoBrasileiro
{
    public static CultureInfo Cultura { get; } = Criar();

    private static CultureInfo Criar()
    {
        var cultura = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        var numeros = cultura.NumberFormat;
        numeros.NumberDecimalSeparator = ",";
        numeros.NumberGroupSeparator = ".";
        numeros.CurrencyDecimalSeparator = ",";
        numeros.CurrencyGroupSeparator = ".";
        numeros.CurrencySymbol = "R$";
        numeros.CurrencyPositivePattern = 2; // "R$ 1,00"
        numeros.CurrencyNegativePattern = 9; // "-R$ 1,00"
        return CultureInfo.ReadOnly(cultura);
    }
}
