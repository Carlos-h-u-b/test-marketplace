namespace Velas.Domain.Auditoria;

/// <summary>
/// Quem fez o quê no painel, e quando. A tabela é só de inclusão: o usuário da aplicação no banco
/// não consegue alterar nem apagar registros (veja a migração PainelCatalogo).
/// </summary>
public sealed class RegistroDeAuditoria
{
    private RegistroDeAuditoria() { Acao = null!; Entidade = null!; }

    public RegistroDeAuditoria(Guid usuarioId, string acao, string entidade, Guid entidadeId, string? detalhes, DateTimeOffset quando)
    {
        UsuarioId = usuarioId;
        Acao = acao;
        Entidade = entidade;
        EntidadeId = entidadeId;
        Detalhes = detalhes;
        CriadoEm = quando;
    }

    public long Id { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string Acao { get; private set; }
    public string Entidade { get; private set; }
    public Guid EntidadeId { get; private set; }

    /// <summary>Resumo legível da mudança. Nunca contém senhas, tokens ou dados pessoais de clientes.</summary>
    public string? Detalhes { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }
}
