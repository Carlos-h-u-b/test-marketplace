# Segurança — Loja Virtual de Velas

> Status: vigente · Última atualização: 14/12/2026

Segurança é o requisito número 1 do projeto. Este documento registra **cada decisão de segurança, onde ela está no código e por quê**. Toda mudança que afete segurança deve atualizar este arquivo no mesmo PR.

## 1. Princípios

1. **Negar por padrão.** Tudo começa fechado (CSP, CORS, hosts, proxies, papéis) e cada abertura é explícita, justificada e revisada.
2. **Defesa em camadas.** Nenhum controle é único: CSP + encoding do Razor contra XSS; antiforgery + SameSite contra CSRF; rate limit + bloqueio de conta + 2FA contra força bruta.
3. **Menor privilégio.** Contêiner sem root, usuário do banco sem DDL, token do CI só leitura, admin com 2FA.
4. **Nada sensível sai do servidor.** Nenhum stack trace, SQL, caminho de arquivo ou versão de software chega ao navegador; nenhum segredo vai para o repositório ou para os logs.
5. **Falhar fechado.** Se algo de segurança não estiver configurado (HTTPS, proxy, host), a aplicação recusa a requisição em vez de seguir sem proteção.

## 2. Controles implementados (PR 1 — base)

| Ameaça | Controle | Onde |
|---|---|---|
| Tráfego interceptado (MITM) | HTTPS obrigatório com redirecionamento **308**; **HSTS de 1 ano** com `includeSubDomains` em produção; `upgrade-insecure-requests` na CSP | `Seguranca/ConfiguracaoDeSeguranca.cs` |
| XSS (injeção de script) | Razor codifica toda saída por padrão; **CSP estrita** sem `unsafe-inline` nem `unsafe-eval`; só scripts da própria origem; `<ImportMap />` removido (gerava script inline); nenhum handler `onclick` inline no HTML | `Seguranca/PoliticaDeConteudo.cs`, `Components/App.razor` |
| Clickjacking | `frame-ancestors 'none'` + `X-Frame-Options: DENY` | `Seguranca/CabecalhosDeSegurancaMiddleware.cs` |
| MIME sniffing | `X-Content-Type-Options: nosniff` | idem |
| Vazamento de URL para outros sites | `Referrer-Policy: strict-origin-when-cross-origin` | idem |
| Abuso de APIs do navegador | `Permissions-Policy` desligando câmera, microfone, geolocalização, pagamento etc. | idem |
| Ataques entre janelas (tabnabbing, Spectre) | `Cross-Origin-Opener-Policy` e `Cross-Origin-Resource-Policy: same-origin` | idem |
| CSRF | Antiforgery do ASP.NET Core em todo formulário; cookie `__Host-velas-af` (`Secure`, `HttpOnly`, `SameSite=Strict`) | `ConfiguracaoDeSeguranca.cs`, `Program.cs` |
| Roubo de cookies | Política global: todo cookie `Secure`, `HttpOnly` e no mínimo `SameSite=Lax` | `ConfiguracaoDeSeguranca.cs` |
| Força bruta / DoS na aplicação | **Rate limiting por IP**: global (300 req/min, janela deslizante) e política `sensivel` (10 req/min) para login, cadastro, recuperação de senha e checkout. Resposta 429 com `Retry-After` | `ConfiguracaoDeSeguranca.cs`, `PoliticasDeLimite.cs` |
| Requisições gigantes | Corpo limitado a **1 MB** no Kestrel (upload de fotos terá limite próprio, só no `/admin`); mensagens do Blazor limitadas a 32 KB (padrão) | `ConfiguracaoDeSeguranca.cs` |
| Host header injection / DNS rebinding | `AllowedHosts` fechado (`localhost` por padrão; produção define o domínio real) | `appsettings.json` |
| IP falsificado via `X-Forwarded-For` | Cabeçalhos de proxy só são aceitos de proxies listados em `Seguranca:ProxiesConfiaveis` / `RedesDeProxiesConfiaveis`. Lista vazia = não confia em ninguém | `ConfiguracaoDeSeguranca.cs` |
| Vazamento de detalhes técnicos | Sem cabeçalho `Server`; página de erro genérica com só um código de rastreio; `DetailedErrors` do Blazor só em desenvolvimento; página de exceção do desenvolvedor nunca em produção | `ConfiguracaoDeSeguranca.cs`, `Program.cs`, `Pages/Error.razor` |
| Segredos no repositório | `.gitignore` bloqueia `.env`, `*.pfx`, `*.pem`, `appsettings.*.local.json`; em desenvolvimento usa-se `dotnet user-secrets`; em produção, variáveis de ambiente / cofre da hospedagem; **Gitleaks** no CI varre todo o histórico | `.gitignore`, `.github/workflows/ci.yml` |
| Contêiner comprometido | Imagem **chiseled** (sem shell nem gerenciador de pacotes) rodando como **usuário não-root**; recomendado rodar com `--read-only --cap-drop ALL --security-opt no-new-privileges` | `Dockerfile` |

## 2.1 Banco de dados (PR 2)

| Ameaça | Controle | Onde |
|---|---|---|
| SQL injection | Todo acesso via **EF Core/LINQ** (consultas parametrizadas). SQL bruto só com `ExecuteSql`/`FromSql` interpolado, que o EF transforma em parâmetros. Analisador CA2100 quebra o build se SQL for montado com strings | `Velas.Infrastructure/Dados` |
| Invasor usando a conta da aplicação para destruir ou roubar o banco | **Dois usuários no PostgreSQL**: `velas_app` (aplicação) só faz `SELECT/INSERT/UPDATE/DELETE` no esquema `loja`; não cria, altera, apaga nem trunca tabelas, não cria funções, não lê arquivos do servidor nem vê o histórico de migrações. `velas_migrador` é dono do esquema e só é usado no deploy (`dotnet Velas.Web.dll migrar`). Nenhum dos dois é superusuário | `deploy/postgres/papeis.sql`, `Dados/Migrador.cs` |
| Consulta travada ou abuso de conexões | `velas_app` com `statement_timeout=30s`, `idle_in_transaction_session_timeout=60s`, `lock_timeout=10s` e no máximo 60 conexões; pool da aplicação limitado a 50 e timeout de comando de 30 s | `papeis.sql`, `Dados/ConexaoSegura.cs` |
| Interceptação do tráfego com o banco | Fora do ambiente de desenvolvimento, a aplicação **recusa iniciar** se o banco for remoto e a conexão não usar `SSL Mode=VerifyFull` (ou `VerifyCA`) | `Dados/ConexaoSegura.cs` |
| Vazamento de dados em logs e erros | `Include Error Detail=false`, `Log Parameters=false` e `EnableSensitiveDataLogging(false)`: valores de parâmetros nunca aparecem em log nem em mensagem de erro. Mensagens de erro de configuração não incluem a string de conexão | `Dados/ConexaoSegura.cs`, `Dados/ConfiguracaoDoBanco.cs` |
| Dado inválido gravado por bug ou acesso indevido | Restrições no próprio banco: `CHECK` (preço > 0, estoque ≥ 0, reservado ≤ estoque, URL de imagem só `https://`), `UNIQUE` (slug, SKU, aroma × tamanho) e chaves estrangeiras com `RESTRICT` | `Dados/Configuracoes/CatalogoConfiguracoes.cs` |
| Duas pessoas alterando o estoque ao mesmo tempo | Concorrência otimista com a coluna de sistema `xmin`: a segunda gravação falha em vez de sobrescrever a primeira | idem |
| Enumeração de registros pela URL | IDs são **UUID v7**, não inteiros sequenciais | `Velas.Domain/Comum/Entidade.cs` |
| Perda das chaves de cookies a cada reinício | Chaves do **Data Protection** persistidas na tabela `loja.chaves_data_protection` | `Dados/ConfiguracaoDoBanco.cs` |
| Banco exposto na rede local (desenvolvimento) | Docker Compose publica a porta só em `127.0.0.1`, senhas vêm do `.env` (fora do git) e o PostgreSQL usa `scram-sha-256` | `docker-compose.yml`, `.env.example` |

> **Pendente para o deploy:** as chaves do Data Protection ficam no banco sem criptografia própria (o log avisa com `XmlKeyManager[35]`). Em produção, proteger com `ProtectKeysWithAzureKeyVault` ou com um certificado, junto com a escolha da hospedagem.

Os testes em `tests/Velas.IntegrationTests/PrivilegiosDoBancoTests.cs` e `CatalogoNoBancoTests.cs` sobem um **PostgreSQL real** (Testcontainers), criam os usuários com o mesmo `papeis.sql` de produção, aplicam as migrações com o migrador e comprovam cada item acima, inclusive que `'; DROP TABLE ...` é gravado como texto e não executado.

## 3. Cadeia de build e dependências

| Controle | Onde |
|---|---|
| Analisadores .NET (`latest-recommended`), incluindo regras de segurança CA2xxx/CA3xxx/CA5xxx (SQL injection, desserialização insegura, criptografia fraca) | `Directory.Build.props` |
| **Todo aviso quebra o build** (`TreatWarningsAsErrors`) | `Directory.Build.props` |
| **NuGetAudit** em dependências diretas e transitivas: pacote com vulnerabilidade conhecida quebra o build | `Directory.Build.props` |
| **Lock files** (`packages.lock.json`) com restore travado no CI e no Docker: nenhum pacote muda sem aparecer no PR | `Directory.Build.props`, `Dockerfile` |
| Versões centralizadas, inclusive transitivas | `Directory.Packages.props` |
| Só o feed oficial nuget.org com *package source mapping* (contra *dependency confusion*) | `nuget.config` |
| GitHub Actions fixadas por **SHA de commit**, token com permissão só de leitura, `persist-credentials: false` | `.github/workflows/ci.yml` |
| `dotnet list package --vulnerable --include-transitive` no CI | `.github/workflows/ci.yml` |
| **Dependabot** semanal para NuGet, Actions e imagem Docker | `.github/dependabot.yml` |
| **CodeQL** (análise estática de segurança, consultas `security-extended`) em C# e nos workflows, a cada PR, push na `main` e toda segunda | `.github/workflows/codeql.yml` |
| **Dependency Review**: PR que adiciona dependência com vulnerabilidade moderada ou pior é bloqueado | `.github/workflows/ci.yml` |

> O repositório é **público**: qualquer pessoa lê o código. Isso não reduz a segurança (a proteção não depende de esconder o código), mas reforça a regra de nunca commitar segredos, dados de clientes ou dumps de banco.

## 4. Testes automatizados de segurança

`tests/Velas.IntegrationTests` sobe a aplicação **em modo de produção** e verifica, a cada PR:

- todos os cabeçalhos de segurança em páginas, arquivos estáticos e respostas 404;
- ausência de `Server`, `X-Powered-By` e detalhes de exceção;
- redirecionamento HTTP → HTTPS (308) e HSTS;
- rejeição de `Host` desconhecido;
- resposta 429 ao exceder o rate limit;
- atributos `Secure`, `HttpOnly` e `SameSite` dos cookies.

`tests/Velas.UnitTests` garante que a CSP nunca contenha `unsafe-inline`, `unsafe-eval` ou curingas.

Também foi verificado manualmente, com Chromium em modo produção, que a página carrega e um componente interativo do Blazor Server funciona (WebSocket) **sem nenhuma violação de CSP** no console.

## 5. Regras para as próximas etapas

Estas regras valem para todo código novo e são checadas na revisão de PR.

### Dados e banco

- **Somente EF Core / LINQ.** Proibido montar SQL com concatenação de strings. SQL bruto só com `FromSql($"...")`/`ExecuteSql($"...")` (parametrizados automaticamente), nunca `FromSqlRaw`/`ExecuteSqlRaw` com dados do usuário.
- Toda tabela nova é criada por migração; o usuário da aplicação recebe só os privilégios de dados automaticamente. Nunca dar privilégios extras a `velas_app`.
- Regras de negócio importantes também viram `CHECK`/`UNIQUE` no banco.
- Valores monetários em centavos (`int`), nunca `float`.

### Autenticação e autorização (PR 3)

- ASP.NET Core Identity: hash de senha PBKDF2 (padrão), senha mínima de 12 caracteres, **bloqueio de conta** após 5 tentativas, confirmação de e-mail obrigatória.
- **2FA obrigatório para administradores.**
- Cookie de sessão `__Host-`, `HttpOnly`, `Secure`, `SameSite=Lax`, expiração deslizante curta; troca do *security stamp* ao mudar senha.
- Mensagens de login genéricas ("e-mail ou senha inválidos") para não revelar se o e-mail existe.
- `/admin` protegido por política de autorização (`[Authorize(Policy = "Admin")]`), nunca só escondendo links.
- **Autorização por recurso:** toda consulta de pedido, endereço ou avaliação filtra pelo usuário logado (contra IDOR). Testes de integração cobrem "cliente A não vê pedido do cliente B".
- Rate limit `sensivel` em login, cadastro, recuperação de senha e checkout.

### Pagamentos (PR do checkout)

- Dados de cartão **nunca** passam pelo servidor: tokenização no navegador pelo SDK do Mercado Pago (CSP liberará apenas os domínios oficiais necessários).
- Webhook: validar a assinatura `x-signature`, rejeitar requisições antigas (timestamp), processar de forma idempotente e **reconsultar o pagamento na API do Mercado Pago** antes de mudar o status do pedido.
- Preço e total sempre recalculados no servidor; nunca confiar em valores vindos do navegador.

### Entrada, uploads e logs

- Validação de toda entrada com *DataAnnotations*/validadores no servidor (a validação do navegador é só conveniência).
- Uploads (fotos): só no `/admin`, tipos permitidos por assinatura do arquivo (não pela extensão), tamanho máximo, nome gerado pelo servidor, armazenamento fora do `wwwroot` (Cloudinary).
- **Logs sem dados pessoais nem segredos:** nunca registrar senha, token, cookie, CPF, endereço completo, e-mail completo ou payload de pagamento. Usar mensagens estruturadas e redação (`Microsoft.Extensions.Compliance.Redaction`) quando o Serilog entrar.

### LGPD

- Coletar só o necessário; política de privacidade; exportação e exclusão de conta a pedido do titular.
- Backups do banco criptografados; acesso ao painel da hospedagem com 2FA.

## 6. Configuração em produção (checklist)

- [ ] `ASPNETCORE_ENVIRONMENT=Production` (nunca `Development`).
- [ ] `AllowedHosts` com o domínio real, ex.: `minhaloja.com.br;www.minhaloja.com.br`.
- [ ] TLS terminado no proxy da hospedagem e o IP/rede dele em `Seguranca__RedesDeProxiesConfiaveis__0`.
- [ ] Segredos (banco, Mercado Pago, Google, e-mail) só em variáveis de ambiente ou cofre (Azure Key Vault), nunca em `appsettings.json`.
- [ ] Usuários do banco criados com `deploy/postgres/papeis.sql`, senhas longas e aleatórias, diferentes entre si.
- [ ] `ConnectionStrings__Velas` (usuário `velas_app`) na aplicação e `ConnectionStrings__VelasMigracoes` (usuário `velas_migrador`) **só** no passo de deploy que roda `migrar`; ambas com `SSL Mode=VerifyFull`.
- [ ] Chaves do Data Protection protegidas em repouso (Key Vault ou certificado).
- [ ] Banco sem acesso público pela internet (rede privada ou firewall liberando só a aplicação) e backups criptografados.
- [ ] Contêiner com `--read-only --cap-drop ALL --security-opt no-new-privileges`.
- [ ] No GitHub: ativar *secret scanning* e *push protection*, Dependabot alerts e proteção da branch `main` (PR obrigatório + CI verde).
- [ ] Depois do domínio estável, avaliar `preload` no HSTS.

## 7. Como relatar uma vulnerabilidade

Veja [SECURITY.md](../SECURITY.md).
