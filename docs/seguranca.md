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

## 2.2 Login e contas (PR 3)

Base: telas de conta oficiais do template do .NET 10 (ASP.NET Core Identity), endurecidas.

| Ameaça | Controle | Onde |
|---|---|---|
| Senha fraca / quebra de hash | Mínimo de **12 caracteres**, 6 distintos, maiúscula, minúscula e número. Hash **PBKDF2-SHA512 com 210 mil iterações** (recomendação OWASP; padrão do .NET é 100 mil) | `Seguranca/ConfiguracaoDeIdentidade.cs` |
| Força bruta / credential stuffing | **Bloqueio da conta após 5 erros** por 15 minutos (vale também para códigos de 2FA e de recuperação) + rate limit `sensivel` (10 envios/min por IP) em login, cadastro, 2FA, recuperação e redefinição de senha; abrir a página não conta | `ConfiguracaoDeIdentidade.cs`, `Pages/Login.razor` (`lockoutOnFailure: true`), atributos `[EnableRateLimiting]` |
| Contas falsas | E-mail confirmado obrigatório antes do primeiro login; e-mail único também no banco (`UNIQUE`) | idem, migração `Identidade` |
| Descobrir quais e-mails têm conta (enumeração) | Login responde igual para e-mail inexistente e senha errada; cadastro com e-mail já usado responde igual a um cadastro novo; confirmação de cadastro e "esqueci a senha" não revelam se a conta existe | `Pages/Register.razor`, `Pages/RegisterConfirmation.razor` |
| Roubo de sessão | Cookie `__Host-velas-sessao` (`Secure`, `HttpOnly`, `SameSite=Lax`, sem `Domain`), expira após 8 h sem uso. Cookies temporários de 2FA e de login externo: `__Host-`, 10 minutos | `ConfiguracaoDeIdentidade.cs` |
| Sessão que continua válida depois de trocar a senha | *Security stamp* verificado a cada 5 minutos: trocar senha, ativar 2FA ou ser promovido derruba as outras sessões | idem, `AdministradorInicial.cs` |
| Links de e-mail vazados | Links de confirmação e de redefinição de senha valem **2 horas** (padrão: 1 dia) | idem |
| Invasão do painel com senha roubada | Política `admin`: papel `ADMIN` **e** login feito com o código do autenticador nesta sessão (`amr=mfa`). Admin que entrou só com senha (ou pelo Google sem 2FA) é barrado | `Seguranca/PoliticasDeAcesso.cs`, `Pages/Admin/Painel.razor` |
| Criação indevida de administradores | Não há tela para isso. Só pelo comando `dotnet Velas.Web.dll promover-admin <email>`, que exige acesso ao servidor e e-mail confirmado | `Seguranca/AdministradorInicial.cs` |
| Login pelo Google pulando o 2FA | `bypassTwoFactor: false`: quem ativou 2FA precisa do código também ao entrar pelo Google. Google só é ativado se as credenciais estiverem configuradas; usa PKCE e não guardamos tokens do Google. A CSP libera `https://accounts.google.com` **apenas** em `form-action` e só quando o Google está ativo | `ConfiguracaoDeIdentidade.cs`, `Pages/ExternalLogin.razor`, `PoliticaDeConteudo.cs` |
| Link de confirmação exibido na tela | Só em desenvolvimento. Fora dele, enquanto o provedor de e-mail não existir, cadastro e recuperação de senha **falham fechados** (`EmailNaoConfigurado`) | `Seguranca/EmailNaoConfigurado.cs` |
| CSRF em endpoints de conta | Antiforgery em todos os formulários; POST com token inválido recebe **400** antes de chegar a qualquer endpoint | `Program.cs` |
| Dados pessoais em logs | Logs de conta registram só o ID (UUID) do usuário, nunca nome ou e-mail | `Components/Account` |
| LGPD | Telas para baixar os dados pessoais (JSON) e excluir a conta (vindas do template) | `Pages/Manage/PersonalData.razor`, `DeletePersonalData.razor` |
| Phishing de senha | Suporte a **passkeys** (WebAuthn) para clientes, do template do .NET 10 | `Pages/Manage/Passkeys.razor` |

Testes em `LoginTests.cs`, `CadastroTests.cs` e `PainelAdminTests.cs` preenchem os formulários reais (com antiforgery) e comprovam: atributos do cookie de sessão, bloqueio após 5 erros mesmo com a senha certa depois, conta não confirmada sem login, mesma resposta para e-mail inexistente, 429 no 11º envio, logout sem token recusado, nenhum link de confirmação em produção, senhas fracas recusadas, cadastro repetido indistinguível, e o painel: visitante vai para o login, cliente e admin só com senha são barrados, admin com código TOTP entra.

> **Pendente:** as telas de conta ainda estão em inglês (texto do template) e serão traduzidas junto com o visual da loja. O envio real de e-mails (confirmação, redefinição de senha) entra com o provedor de e-mail.

## 2.3 Painel administrativo: catálogo (PR 4)

O painel usa **MudBlazor** com Blazor Server interativo. Só as páginas `/admin` são interativas e carregam o MudBlazor; a loja e as telas de conta continuam páginas estáticas.

| Ameaça | Controle | Onde |
|---|---|---|
| Acesso ao painel sem ser admin | Política `admin` (papel ADMIN + 2FA) em **todas** as páginas da pasta `Pages/Admin` via `_Imports.razor`. Antes de cada alteração a política é conferida de novo | `Pages/Admin/_Imports.razor`, `Pages/Admin/PaginaAdmin.cs` |
| Admin rebaixado ou senha trocada com o painel aberto | A tela interativa revalida a sessão **a cada minuto**: security stamp, conta existente e papel ADMIN. Se falhar, o painel perde o acesso na hora | `Account/IdentityRevalidatingAuthenticationStateProvider.cs` |
| CSP mais fraca por causa do MudBlazor | O MudBlazor posiciona menus e diálogos com `style` inline. `style-src 'unsafe-inline'` vale **só para `/admin`**, que já exige admin com 2FA. **Scripts inline e `eval` continuam proibidos em todo o site.** A loja pública mantém a CSP rígida e nem carrega o CSS/JS do MudBlazor. Fontes do Google não são usadas | `CabecalhosDeSegurancaMiddleware.cs`, `PoliticaDeConteudo.cs`, `App.razor` |
| Páginas do painel ou da conta guardadas em cache (computador compartilhado, proxy, CDN) | `Cache-Control: no-store` e `X-Robots-Tag: noindex` em `/admin` e `/Account` | `CabecalhosDeSegurancaMiddleware.cs` |
| Alteração sem rastro / negar autoria | Toda alteração grava em `loja.auditoria` quem fez, quando, o quê e os valores principais (nome, preço, estoque), **na mesma transação** da alteração | `Catalogo/ServicoDeCatalogoAdmin.cs` |
| Invasor apagando o rastro | O usuário do banco da aplicação **não pode** `UPDATE`, `DELETE` nem `TRUNCATE` na auditoria, só inserir e ler | migração `PainelCatalogo` |
| Vazamento de detalhes internos em erros | Erros de banco (duplicado, em uso, valor inválido, edição simultânea) viram mensagens fixas escritas por nós; nunca texto do PostgreSQL | `ServicoDeCatalogoAdmin.Executar` |
| Valores absurdos (preço, estoque) | Validação no formulário, no domínio (preço entre R$ 0,01 e R$ 100.000) e `CHECK` no banco | `Domain/Comum/Dinheiro.cs`, entidades, migrações |
| Vela à venda sem preço | Domínio recusa ativar vela sem nenhuma variação | `Domain/Catalogo/Vela.cs` |
| Edição simultânea sobrescrevendo outra | Controle de concorrência (`xmin`): a segunda gravação é recusada com aviso | `CatalogoConfiguracoes.cs` |
| Dependência nova com falha conhecida | O MudBlazor pede `Microsoft.AspNetCore.Components` 10.0.1, que puxa `Microsoft.Extensions.Validation` com falha alta (GHSA-rqwp-67g9-2w53). As dependências transitivas foram fixadas na 10.0.16 | `Directory.Packages.props` |

Testes: `ServicoDeCatalogoAdminTests.cs` (cadastro completo com auditoria, mensagens sem detalhes internos, categoria em uso não exclui), `PrivilegiosDoBancoTests.cs` (aplicação não altera nem apaga a auditoria), `PainelAdminTests.cs` (todas as páginas do painel exigem admin, `no-store`, CSP do painel diferente da CSP da loja). O fluxo completo pelo navegador foi conferido com Playwright, sem violações de CSP no console.

## 2.4 Serviço de imagens (`Velas.Imagens`)

Especificação completa em [servico-de-imagens.md](servico-de-imagens.md). Controles implementados:

| Ameaça | Controle | Onde |
|---|---|---|
| Arquivo malicioso disfarçado de foto (SVG, HTML, poliglota) | Tipo pelos bytes, só JPEG/PNG/WebP; **regravação completa** em WebP (o que vem depois da imagem é descartado); `Content-Type: image/webp` fixo, `nosniff`, `CSP: default-src 'none'; sandbox` | `Velas.Imagens.Contratos/ValidadorDeImagem.cs`, `Processador.cs`, `Apoio.cs` |
| Bomba de descompressão | Dimensões lidas do cabeçalho e conferidas de novo pelo decodificador **antes** de alocar memória (máx. 40 MP); uma foto processada por vez | `ValidadorDeImagem.cs`, `Processador.cs`, `FilaDeProcessamento` |
| Localização GPS e dados da câmera | Regravação não carrega metadados; testes procuram os textos do EXIF nas versões entregues | `ServicoDeImagensTests.cs` |
| Acesso à API interna (enviar, apagar, listar) | Só responde pela **porta interna** (decidida pela porta da conexão, nunca pelo cabeçalho `Host`) **e** com HMAC-SHA256 de método, caminho, data e hash do corpo; janela de 5 min; comparação em tempo constante; segredo de 32+ bytes obrigatório na inicialização; troca de segredo sem parar o serviço | `Program.cs`, `AssinaturaInterna.cs` |
| Caminho malicioso (`../`) | `id` (32 hexadecimais gerados pelo serviço) e versão (lista fixa) validados antes de montar o caminho, e o caminho final é conferido dentro da pasta do acervo | `Acervo.cs` |
| Original exposto | O original fica só no disco; não há rota para ele | `Program.cs` |
| DoS | Versões fixas (nada processado na hora da entrega), limite de 600 pedidos/min por IP, corpo máximo de 8 MB no Kestrel | `Program.cs` |
| Gravação pela metade | Arquivo temporário + renomear; a foto só "existe" quando os metadados são gravados, por último | `Acervo.cs` |
| Contêiner comprometido | Imagem chiseled, usuário sem privilégios, roda com sistema de arquivos só leitura (testado com `--read-only`), sem acesso ao banco nem a segredos da loja | `Dockerfile.imagens` |

Testes em `tests/Velas.Imagens.Tests` (41, incluindo o validador): envio e entrega dos três formatos sem metadados, tamanhos e miniatura quadrada, orientação da câmera, poliglota, arquivos perigosos recusados sem nada gravado, API interna invisível pela porta pública, assinatura ausente/errada/vencida/de outro corpo/de outro caminho, exclusão idempotente, caminhos inválidos e o original nunca entregues, regeração de versões.

## 2.5 Fotos no painel (loja → serviço de imagens)

| Ameaça | Controle | Onde |
|---|---|---|
| Arquivo perigoso enviado pelo painel | Só administrador com 2FA (política conferida de novo a cada ação); limite de 8 MB aplicado no que chega ao servidor, não no tamanho que o navegador informa; o mesmo `ValidadorDeImagem` do serviço roda **antes** do envio, então um arquivo recusado nunca sai da loja | `VelaEditar.razor`, `ServicoDeCatalogoAdmin.cs` |
| Loja falando com outro destino | Endereço interno sem usuário/senha, sem caminho e sem query (recusado na inicialização); sem seguir redirecionamentos e sem proxy; tempo limite de 60 s e resposta de no máximo 16 MB | `OpcoesDoServicoDeImagens.cs`, `ConfiguracaoDeImagens.cs` |
| Requisição forjada para o serviço | Toda chamada é assinada (HMAC de método, caminho, data e corpo); o segredo só existe em variável de ambiente e nunca é registrado em log | `ClienteDoServicoDeImagens.cs` |
| Resposta adulterada do serviço | O `id` devolvido precisa ter 32 hexadecimais; o banco confere o mesmo formato (`ck_imagens_id_externo`) e não aceita o mesmo `id` duas vezes; as URLs são montadas pela loja a partir do `id` e de uma lista fixa de tamanhos | `ImagemVela.cs`, `CatalogoConfiguracoes.cs` |
| Fotos esquecidas no disco | Se o banco falha depois do envio, a loja apaga a foto que acabou de enviar; se a exclusão no serviço falha, o log registra a foto órfã; a página **Fotos** lista as que não estão em nenhuma vela há mais de 24 h e só deixa apagar essas | `ServicoDeCatalogoAdmin.cs`, `Fotos.razor` |
| Rastreabilidade | Envio, descrição, ordem e exclusão de fotos (inclusive órfãs) ficam na auditoria, gravada na mesma transação | `ServicoDeCatalogoAdmin.cs` |
| Imagem de outra origem na página | A CSP libera em `img-src` só a origem pública do serviço configurada (`Imagens__EnderecoPublico`) | `CabecalhosDeSegurancaMiddleware.cs` |

Se `Imagens__EnderecoInterno`, `Imagens__EnderecoPublico` ou `Imagens__Segredo` faltarem, o envio fica desligado e o resto do painel funciona normalmente.

## 2.6 Implantação (VPS)

Arquivos em `deploy/producao/`; passo a passo em [implantacao.md](implantacao.md).

| Ameaça | Controle | Onde |
|---|---|---|
| Serviços internos expostos | Só o Caddy publica portas (80/443). Banco e serviço de imagens ficam em redes Docker `internal` (sem rota para a internet, nem de saída). A API interna das fotos escuta **só** no endereço da rede `interna`, então nem o Caddy chega a ela | `compose.yaml` |
| Tráfego sem criptografia | HTTPS automático (Let's Encrypt; certificado de IP enquanto não há domínio), HTTP redirecionado, HTTP/3; a loja exige HTTPS e envia HSTS | `Caddyfile` |
| Cabeçalho `X-Forwarded-For` forjado | O Caddy não confia em cabeçalhos vindos da internet; a loja e o serviço de imagens só aceitam esses cabeçalhos das sub-redes fixas do Caddy | `Caddyfile`, `compose.yaml` |
| Contêiner comprometido | Todos com sistema de arquivos só leitura, `cap_drop: ALL` (o PostgreSQL recebe só as capacidades que precisa para iniciar), `no-new-privileges`, limites de memória/CPU/processos, logs com tamanho máximo | `compose.yaml` |
| Senha do migrador exposta | Só o contêiner `ferramentas` (que roda `migrar` e sai) recebe essa senha; a loja usa `velas_app` | `compose.yaml` |
| Conexão com o banco sem TLS | O banco não sai da rede Docker interna do próprio servidor (host `postgres`, aceito como local por `ConexaoSegura`); o tráfego nunca passa pela rede da VPS. Se o banco for movido para outro servidor, `SSL Mode=VerifyFull` volta a ser obrigatório | `compose.yaml`, `ConexaoSegura.cs` |
| Segredos | Só no `.env` do servidor (`chmod 600`, ignorado pelo git), gerados com `openssl rand` | `.env.example` |
| Perda de dados | Backup diário criptografado (restic) do banco e das fotos originais, retenção 7/4/6, verificação parcial a cada backup e teste de restauração mensal num PostgreSQL descartável sem rede | `backup.sh`, `restaurar-teste.sh` |
| Primeiro administrador sem e-mail configurado | `promover-admin <email> --confirmar-email`: só quem tem acesso ao servidor consegue usar | `AdministradorInicial.cs` |

**Pendências conhecidas:** cópia do backup fora da VPS; provedor de e-mail (até lá, cadastro e redefinição de senha não funcionam em produção, de propósito); chaves do Data Protection criptografadas em repouso.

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

### Autenticação e autorização

- Toda página ou endpoint do painel usa `[Authorize(Policy = PoliticasDeAcesso.Admin)]`; nunca proteger só escondendo links.
- **Autorização por recurso:** toda consulta de pedido, endereço ou avaliação filtra pelo usuário logado (contra IDOR). Testes de integração cobrem "cliente A não vê pedido do cliente B".
- Rate limit `sensivel` também no checkout quando ele existir.

### Pagamentos (PR do checkout)

- Dados de cartão **nunca** passam pelo servidor: tokenização no navegador pelo SDK do Mercado Pago (CSP liberará apenas os domínios oficiais necessários).
- Webhook: validar a assinatura `x-signature`, rejeitar requisições antigas (timestamp), processar de forma idempotente e **reconsultar o pagamento na API do Mercado Pago** antes de mudar o status do pedido.
- Preço e total sempre recalculados no servidor; nunca confiar em valores vindos do navegador.

### Entrada, uploads e logs

- Validação de toda entrada com *DataAnnotations*/validadores no servidor (a validação do navegador é só conveniência).
- Uploads (fotos): só no `/admin`, tipos permitidos por assinatura do arquivo (não pela extensão), tamanho máximo, nome gerado pelo servidor, armazenamento fora do `wwwroot` (serviço `Velas.Imagens`, seção 2.5).
- **Logs sem dados pessoais nem segredos:** nunca registrar senha, token, cookie, CPF, endereço completo, e-mail completo ou payload de pagamento. Usar mensagens estruturadas e redação (`Microsoft.Extensions.Compliance.Redaction`) quando o Serilog entrar.

### LGPD

- Coletar só o necessário; política de privacidade; exportação e exclusão de conta a pedido do titular.
- Backups do banco criptografados; acesso ao painel da hospedagem com 2FA.

## 6. Configuração em produção (checklist)

- [ ] `ASPNETCORE_ENVIRONMENT=Production` (nunca `Development`).
- [ ] `AllowedHosts` com o domínio real, ex.: `minhaloja.com.br;www.minhaloja.com.br`.
- [ ] TLS terminado no proxy da hospedagem e o IP/rede dele em `Seguranca__RedesDeProxiesConfiaveis__0`.
- [ ] Serviço de imagens: `Imagens__Segredo` igual na loja e no serviço (32+ bytes aleatórios, `openssl rand -base64 32`), `Imagens__EnderecoInterno` apontando para a porta interna pela rede privada do Docker e `Imagens__EnderecoPublico` com o endereço HTTPS das fotos.
- [ ] Segredos (banco, Mercado Pago, Google, e-mail) só em variáveis de ambiente ou cofre (Azure Key Vault), nunca em `appsettings.json`.
- [ ] Primeiro administrador: cadastrar-se no site, confirmar o e-mail, rodar `dotnet Velas.Web.dll promover-admin <email>` e ativar 2FA em Minha conta.
- [ ] Login com Google: `Autenticacao__Google__ClientId` e `Autenticacao__Google__ClientSecret` como segredos; no Google Cloud, só a URL de retorno `https://<domínio>/signin-google`.
- [ ] Usuários do banco criados com `deploy/postgres/papeis.sql`, senhas longas e aleatórias, diferentes entre si.
- [ ] `ConnectionStrings__Velas` (usuário `velas_app`) na aplicação e `ConnectionStrings__VelasMigracoes` (usuário `velas_migrador`) **só** no passo de deploy que roda `migrar`; com `SSL Mode=VerifyFull` se o banco estiver em outro servidor (na VPS com `deploy/producao/compose.yaml` ele fica na rede Docker interna, seção 2.6).
- [ ] Chaves do Data Protection protegidas em repouso (Key Vault ou certificado).
- [ ] Banco sem acesso público pela internet (rede privada ou firewall liberando só a aplicação) e backups criptografados.
- [ ] Contêiner com `--read-only --cap-drop ALL --security-opt no-new-privileges`.
- [ ] No GitHub: ativar *secret scanning* e *push protection*, Dependabot alerts e proteção da branch `main` (PR obrigatório + CI verde).
- [ ] Depois do domínio estável, avaliar `preload` no HSTS.

## 7. Como relatar uma vulnerabilidade

Veja [SECURITY.md](../SECURITY.md).
