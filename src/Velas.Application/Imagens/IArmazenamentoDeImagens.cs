using Velas.Imagens.Contratos;

namespace Velas.Application.Imagens;

/// <summary>Cliente do serviço de imagens próprio (Velas.Imagens). Ver docs/servico-de-imagens.md.</summary>
public interface IArmazenamentoDeImagens
{
    /// <summary>False quando o endereço ou o segredo não foram configurados: o envio de fotos fica desligado.</summary>
    bool Configurado { get; }

    /// <summary>Origem pública das fotos (para a CSP), por exemplo <c>https://img.minhaloja.com.br</c>.</summary>
    string? Origem { get; }

    /// <summary>Envia o arquivo como veio (o serviço valida de novo, corrige a orientação e regrava).</summary>
    /// <exception cref="FalhaNoServicoDeImagensException">Serviço fora do ar, recusa ou resposta inesperada.</exception>
    Task<FotoArmazenada> EnviarAsync(byte[] arquivo, CancellationToken ct = default);

    Task ExcluirAsync(string id, CancellationToken ct = default);

    Task<IReadOnlyList<FotoListada>> ListarTodasAsync(CancellationToken ct = default);

    Task<UsoDoDisco> UsoAsync(CancellationToken ct = default);

    /// <summary>URL pública de uma versão (<see cref="Versoes"/>).</summary>
    string Url(string id, string versao);
}

public sealed class FalhaNoServicoDeImagensException(string mensagem) : Exception(mensagem)
{
    public FalhaNoServicoDeImagensException() : this("Não foi possível falar com o serviço de imagens.") { }
}
