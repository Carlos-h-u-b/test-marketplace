using Velas.Imagens.Contratos;

namespace Velas.Imagens;

/// <summary>Seção "Imagens" da configuração (variáveis de ambiente Imagens__*).</summary>
internal sealed class OpcoesDoServico
{
    /// <summary>Pasta do acervo (volume persistente). Ex.: /dados/fotos.</summary>
    public string? Pasta { get; set; }

    /// <summary>Segredo da API interna, Base64 com 32 bytes ou mais. Compartilhado só com a loja.</summary>
    public string? Segredo { get; set; }

    /// <summary>Segredo antigo, aceito durante a troca (opcional).</summary>
    public string? SegredoAnterior { get; set; }

    /// <summary>Porta que só existe na rede Docker interna. A API interna só responde por ela.</summary>
    public int PortaInterna { get; set; } = 8081;

    /// <summary>Redes do proxy reverso (Caddy), para ler o IP real do visitante. Ex.: 172.20.0.0/16.</summary>
    public string[] ProxiesConfiaveis { get; set; } = [];

    public IReadOnlyList<byte[]> Segredos()
    {
        var segredos = new List<byte[]> { AssinaturaInterna.LerSegredo(Segredo, "Imagens:Segredo") };
        if (!string.IsNullOrWhiteSpace(SegredoAnterior))
        {
            segredos.Add(AssinaturaInterna.LerSegredo(SegredoAnterior, "Imagens:SegredoAnterior"));
        }
        return segredos;
    }
}

/// <summary>Decide se a requisição chegou pela porta interna. Trocado nos testes.</summary>
internal interface IVerificadorDeRede
{
    bool Interna(HttpContext contexto);
}

internal sealed class VerificadorPorPorta(int portaInterna) : IVerificadorDeRede
{
    // Usa a porta onde a conexão chegou de fato, nunca o cabeçalho Host (que o cliente controla).
    public bool Interna(HttpContext contexto) => contexto.Connection.LocalPort == portaInterna;
}
