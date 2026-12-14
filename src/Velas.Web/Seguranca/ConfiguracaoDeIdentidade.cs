using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Velas.Infrastructure.Dados;
using Velas.Infrastructure.Identidade;
using Velas.Web.Components.Account;

namespace Velas.Web.Seguranca;

/// <summary>
/// Login, senhas, 2FA, cookies de sessão e papéis. Cada escolha está explicada em docs/seguranca.md.
/// </summary>
internal static class ConfiguracaoDeIdentidade
{
    public const string SecaoGoogle = "Autenticacao:Google";

    public static bool GoogleConfigurado(IConfiguration configuracao) =>
        !string.IsNullOrWhiteSpace(configuracao[$"{SecaoGoogle}:ClientId"]) &&
        !string.IsNullOrWhiteSpace(configuracao[$"{SecaoGoogle}:ClientSecret"]);

    public static WebApplicationBuilder AdicionarIdentidade(this WebApplicationBuilder builder)
    {
        var servicos = builder.Services;

        servicos.AddCascadingAuthenticationState();
        servicos.AddScoped<IdentityRedirectManager>();
        servicos.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

        var autenticacao = servicos.AddAuthentication(o =>
        {
            o.DefaultScheme = IdentityConstants.ApplicationScheme;
            o.DefaultSignInScheme = IdentityConstants.ExternalScheme;
        });
        autenticacao.AddIdentityCookies();

        // Login com Google só é ativado se as credenciais existirem (user-secrets / variáveis de ambiente).
        if (GoogleConfigurado(builder.Configuration))
        {
            autenticacao.AddGoogle(google =>
            {
                google.ClientId = builder.Configuration[$"{SecaoGoogle}:ClientId"]!;
                google.ClientSecret = builder.Configuration[$"{SecaoGoogle}:ClientSecret"]!;
                google.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
                google.CorrelationCookie.HttpOnly = true;
                google.UsePkce = true;
                google.SaveTokens = false; // não guardamos tokens do Google
            });
        }

        servicos.AddIdentityCore<Usuario>(o =>
            {
                ConfiguracaoDoBanco.ConfigurarIdentity(o);

                // Conta só funciona depois de confirmar o e-mail.
                o.SignIn.RequireConfirmedAccount = true;
                o.SignIn.RequireConfirmedEmail = true;
                o.User.RequireUniqueEmail = true;

                // Senha: comprimento é o que mais pesa (NIST 800-63B). Hash PBKDF2-SHA512 do Identity.
                o.Password.RequiredLength = 12;
                o.Password.RequiredUniqueChars = 6;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireNonAlphanumeric = false;

                // Bloqueio após 5 erros seguidos, por 15 minutos (também vale para códigos de 2FA).
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<VelasDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        // Hash de senha PBKDF2-SHA512 com 210 mil iterações (recomendação OWASP; o padrão do .NET é 100 mil).
        servicos.Configure<PasswordHasherOptions>(o => o.IterationCount = 210_000);

        // Links de confirmação e de redefinição de senha valem 2 horas (padrão: 1 dia).
        servicos.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(2));

        // Mudou a senha, ativou 2FA ou foi bloqueado: outras sessões caem em até 5 minutos.
        servicos.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));

        servicos.ConfigureApplicationCookie(c =>
        {
            c.Cookie.Name = "__Host-velas-sessao";
            c.Cookie.HttpOnly = true;
            c.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            c.Cookie.SameSite = SameSiteMode.Lax; // Lax para o retorno do login com Google funcionar
            c.ExpireTimeSpan = TimeSpan.FromHours(8);
            c.SlidingExpiration = true;
            c.LoginPath = "/Account/Login";
            c.LogoutPath = "/Account/Logout";
            c.AccessDeniedPath = "/Account/AccessDenied";
        });
        servicos.ConfigureExternalCookie(c => CookieCurto(c, "__Host-velas-externo"));
        servicos.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, c => CookieCurto(c, "__Host-velas-2fa"));
        servicos.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorRememberMeScheme, c =>
        {
            c.Cookie.Name = "__Host-velas-2fa-lembrar";
            c.Cookie.HttpOnly = true;
            c.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            c.Cookie.SameSite = SameSiteMode.Strict;
            c.ExpireTimeSpan = TimeSpan.FromDays(14);
        });

        servicos.AddAuthorizationBuilder()
            .AddPolicy(PoliticasDeAcesso.Admin, p => p
                .RequireAuthenticatedUser()
                .RequireRole(Papeis.Admin)
                .RequireClaim("amr", "mfa"));

        if (builder.Environment.IsDevelopment())
        {
            // Mostra o link de confirmação na tela (só em desenvolvimento, nunca em produção).
            servicos.AddSingleton<IEmailSender<Usuario>, IdentityNoOpEmailSender>();
        }
        else
        {
            servicos.AddSingleton<IEmailSender<Usuario>, EmailNaoConfigurado>();
        }

        return builder;
    }

    private static void CookieCurto(CookieAuthenticationOptions c, string nome)
    {
        c.Cookie.Name = nome;
        c.Cookie.HttpOnly = true;
        c.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        c.Cookie.SameSite = SameSiteMode.Lax;
        c.ExpireTimeSpan = TimeSpan.FromMinutes(10);
        c.SlidingExpiration = false;
    }
}
