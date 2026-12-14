namespace Velas.Web.Seguranca;

/// <summary>Políticas de autorização.</summary>
public static class PoliticasDeAcesso
{
    /// <summary>
    /// Painel /admin: papel ADMIN <b>e</b> login feito com segundo fator nesta sessão
    /// (claim <c>amr=mfa</c>, emitida pelo Identity só após o código do autenticador).
    /// </summary>
    public const string Admin = "admin";
}
