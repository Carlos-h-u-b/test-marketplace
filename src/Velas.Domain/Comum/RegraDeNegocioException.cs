namespace Velas.Domain.Comum;

/// <summary>Violação de regra do domínio. A mensagem é escrita para o usuário e pode ser exibida.</summary>
public sealed class RegraDeNegocioException : InvalidOperationException
{
    public RegraDeNegocioException() { }
    public RegraDeNegocioException(string mensagem) : base(mensagem) { }
    public RegraDeNegocioException(string mensagem, Exception interna) : base(mensagem, interna) { }
}
