using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Velas.Application.Imagens;

namespace Velas.Infrastructure.Imagens;

public static class ConfiguracaoDeImagens
{
    public static IServiceCollection AdicionarImagens(this IServiceCollection servicos, IConfiguration configuracao)
    {
        var secao = configuracao.GetSection("Cloudinary");
        var opcoes = secao.Get<OpcoesDoCloudinary>() ?? new OpcoesDoCloudinary();

        if (!opcoes.Completo)
        {
            // Sem credenciais o painel funciona, só não aceita fotos (falha fechada).
            servicos.AddSingleton<IArmazenamentoDeImagens, ArmazenamentoNaoConfigurado>();
            return servicos;
        }

        opcoes.Validar(); // configuração errada derruba a inicialização, em vez de falhar no primeiro upload
        servicos.Configure<OpcoesDoCloudinary>(secao);
        servicos.AddHttpClient<IArmazenamentoDeImagens, ArmazenamentoCloudinary>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(60);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("loja-velas/1.0");
        });
        return servicos;
    }
}
