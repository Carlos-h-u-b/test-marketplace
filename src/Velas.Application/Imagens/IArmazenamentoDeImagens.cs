namespace Velas.Application.Imagens;

/// <summary>Serviço externo que guarda e entrega as fotos (Cloudinary em produção).</summary>
public interface IArmazenamentoDeImagens
{
    /// <summary>False quando as credenciais não foram configuradas: o upload fica desligado.</summary>
    bool Configurado { get; }

    /// <summary>Origem das URLs entregues (para a CSP), por exemplo <c>https://res.cloudinary.com</c>.</summary>
    string? Origem { get; }

    /// <summary>Envia uma imagem já validada e limpa. <paramref name="id"/> vira o nome do arquivo no serviço.</summary>
    Task<ImagemArmazenada> EnviarAsync(ImagemValidada imagem, Guid id, CancellationToken ct = default);

    Task ExcluirAsync(string idExterno, CancellationToken ct = default);
}

public sealed record ImagemArmazenada(string Url, string IdExterno);
