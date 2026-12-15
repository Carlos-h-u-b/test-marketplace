using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Velas.Application.Imagens;

namespace Velas.Infrastructure.Imagens;

public static class ConfiguracaoDeImagens
{
    public static IServiceCollection AdicionarImagens(this IServiceCollection servicos, IConfiguration configuracao)
    {
        var opcoes = configuracao.GetSection("Imagens").Get<OpcoesDoServicoDeImagens>() ?? new OpcoesDoServicoDeImagens();
        if (!opcoes.Completo)
        {
            // Sem configuração o painel funciona, só não aceita fotos (falha fechada).
            servicos.AddSingleton<IArmazenamentoDeImagens, ImagensNaoConfiguradas>();
            return servicos;
        }

        var (interno, publico, segredo) = opcoes.Validar();
        servicos.AddSingleton(new ConfiguracaoValidada(interno, publico, segredo));
        servicos.AddHttpClient<IArmazenamentoDeImagens, ClienteDoServicoDeImagens>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(60);
            http.MaxResponseContentBufferSize = 16 * 1024 * 1024;
        })
        // A API interna nunca redireciona; seguir redirecionamento poderia levar a assinatura para outro lugar.
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false });
        return servicos;
    }
}
