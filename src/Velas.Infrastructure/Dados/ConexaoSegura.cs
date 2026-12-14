using Npgsql;

namespace Velas.Infrastructure.Dados;

/// <summary>Regras de segurança aplicadas à string de conexão antes de usá-la.</summary>
public static class ConexaoSegura
{
    private static readonly string[] HostsLocais = ["localhost", "127.0.0.1", "::1", "postgres"];

    /// <summary>
    /// Valida e endurece a string de conexão:
    /// <list type="bullet">
    /// <item>fora da máquina local, exige TLS com verificação do certificado (VerifyFull ou VerifyCA);</item>
    /// <item>nunca inclui parâmetros (senha) em mensagens de erro ou logs;</item>
    /// <item>limita o tempo de comandos e o tamanho do pool.</item>
    /// </list>
    /// </summary>
    /// <param name="exigirTls">Em produção, <c>true</c>: conexão sem TLS a host remoto é recusada.</param>
    public static string Preparar(string? stringDeConexao, bool exigirTls, string nome)
    {
        if (string.IsNullOrWhiteSpace(stringDeConexao))
        {
            throw new InvalidOperationException(
                $"A string de conexão '{nome}' não foi configurada. Defina-a por variável de ambiente " +
                $"(ConnectionStrings__{nome}) ou dotnet user-secrets; nunca no appsettings.json.");
        }

        var csb = new NpgsqlConnectionStringBuilder(stringDeConexao)
        {
            IncludeErrorDetail = false,
            LogParameters = false,
            Pooling = true,
        };

        if (csb.CommandTimeout is 0 or > 30)
        {
            csb.CommandTimeout = 30;
        }
        if (csb.MaxPoolSize > 50)
        {
            csb.MaxPoolSize = 50;
        }

        var hostLocal = csb.Host is not null && csb.Host.Split(',').All(h => HostsLocais.Contains(h.Trim(), StringComparer.OrdinalIgnoreCase));
        var tlsVerificado = csb.SslMode is SslMode.VerifyFull or SslMode.VerifyCA;

        if (exigirTls && !hostLocal && !tlsVerificado)
        {
            throw new InvalidOperationException(
                $"A conexão '{nome}' aponta para um servidor remoto sem TLS verificado. " +
                "Use 'SSL Mode=VerifyFull' em produção.");
        }

        return csb.ConnectionString;
    }
}
