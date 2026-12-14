namespace Velas.Web.Seguranca;

/// <summary>Configurações de segurança lidas da seção <c>Seguranca</c> do appsettings.</summary>
public sealed class OpcoesDeSeguranca
{
    public const string Secao = "Seguranca";

    /// <summary>Requisições por minuto, por IP, em qualquer rota.</summary>
    public int LimiteGlobalPorMinuto { get; set; } = 300;

    /// <summary>Requisições por minuto, por IP, nas rotas sensíveis (login, checkout...).</summary>
    public int LimiteSensivelPorMinuto { get; set; } = 10;

    /// <summary>Tamanho máximo do corpo de uma requisição, em bytes.</summary>
    public long TamanhoMaximoDoCorpoBytes { get; set; } = 1 * 1024 * 1024;

    /// <summary>
    /// IPs dos proxies reversos confiáveis (ex.: o balanceador da hospedagem). Só deles
    /// aceitamos os cabeçalhos X-Forwarded-For/Proto. Vazio = não confia em ninguém.
    /// </summary>
    public List<string> ProxiesConfiaveis { get; set; } = [];

    /// <summary>Redes (CIDR) de proxies reversos confiáveis, ex.: <c>10.0.0.0/8</c>.</summary>
    public List<string> RedesDeProxiesConfiaveis { get; set; } = [];
}
