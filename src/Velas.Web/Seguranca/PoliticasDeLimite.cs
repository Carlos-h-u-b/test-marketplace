namespace Velas.Web.Seguranca;

/// <summary>Nomes das políticas de rate limiting usadas nos endpoints.</summary>
public static class PoliticasDeLimite
{
    /// <summary>
    /// Política estrita para rotas sensíveis a força bruta e abuso: login, cadastro,
    /// recuperação de senha e checkout. Aplicar com <c>.RequireRateLimiting(PoliticasDeLimite.Sensivel)</c>.
    /// </summary>
    public const string Sensivel = "sensivel";
}
