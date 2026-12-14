namespace Velas.Domain.Comum;

/// <summary>Base de todas as entidades: identificador UUID v7 e datas de auditoria.</summary>
public abstract class Entidade
{
    /// <summary>
    /// UUID v7 (ordenado no tempo): não é sequencial nem adivinhável como um inteiro
    /// autoincremento, então não revela quantos registros existem nem permite enumerar IDs.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public DateTimeOffset CriadoEm { get; private set; }

    public DateTimeOffset AtualizadoEm { get; private set; }

    /// <summary>Chamado pela infraestrutura ao salvar; não deve ser usado pelo domínio.</summary>
    public void MarcarAuditoria(DateTimeOffset agora, bool novo)
    {
        if (novo)
        {
            CriadoEm = agora;
        }
        AtualizadoEm = agora;
    }
}
