namespace Velas.Application.Comum;

/// <summary>Resultado de uma operação: sucesso (com id) ou erro com mensagem segura para mostrar ao usuário.</summary>
public sealed record Resultado(bool Sucesso, string? Erro = null, Guid? Id = null)
{
    public static Resultado Ok(Guid? id = null) => new(true, null, id);
    public static Resultado Falha(string erro) => new(false, erro);
}
