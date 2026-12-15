# Loja Virtual de Velas

Loja online própria para vender as velas da marca diretamente ao consumidor. **Não é um marketplace**: há um único vendedor (a própria marca), que cadastra os produtos, controla o estoque e atende os pedidos por um painel administrativo.

## Status

🚧 **Em desenvolvimento.** A solução .NET 10, a base de segurança, o banco de dados (catálogo) e o login (com 2FA e Google) estão prontos; as telas da loja vêm nas próximas etapas. A visão do produto está em [docs/visao-e-arquitetura.md](docs/visao-e-arquitetura.md) e as decisões de segurança em [docs/seguranca.md](docs/seguranca.md).

## O que a loja vai oferecer (MVP)

**Para o cliente**

- Catálogo com fotos, busca e filtros por aroma, tamanho, faixa de preço e nota.
- Carrinho e checkout com pagamento por **Pix, cartão de crédito ou boleto** (Mercado Pago).
- Área do cliente com histórico de pedidos, endereços salvos e "comprar novamente".
- Avaliações de velas compradas e entregues.

**Para o dono da loja**

- Painel administrativo em `/admin` para cadastrar velas, variações (aroma × tamanho), fotos, preços e estoque.
- Gestão de pedidos (pago → em preparação → enviado → entregue), com código de rastreio.
- Alerta de estoque baixo, resumo de vendas e moderação de avaliações.

O que fica para depois do MVP (cupons, integração com Correios/Melhor Envio, assinatura mensal, entre outros) está listado no documento de visão.

## Stack planejada

| Camada | Tecnologia |
|---|---|
| Plataforma | .NET 10 (LTS) com C# |
| Aplicação web | ASP.NET Core Blazor Web App (vitrine SSR + painel interativo) |
| API / webhooks | ASP.NET Core Minimal APIs |
| Banco de dados | PostgreSQL com Entity Framework Core (Npgsql) |
| Autenticação | ASP.NET Core Identity + login com Google |
| Pagamentos | Mercado Pago (Pix, cartão, boleto) |
| Tarefas agendadas | Hangfire (persistido no Postgres) |
| Imagens / e-mail | Serviço próprio `Velas.Imagens` (SkiaSharp); Resend ou SendGrid |
| Infraestrutura | Docker; Azure App Service ou Railway/Render |
| Testes e CI | xUnit, Testcontainers, Playwright, GitHub Actions |

Os motivos de cada escolha e a alternativa considerada (API em C# + Next.js) estão na [seção 3 do documento de visão](docs/visao-e-arquitetura.md#3-stack-proposta-net--c).

## Estrutura planejada

```
src/
  Velas.Web/            # Blazor Web App: vitrine, área do cliente, painel /admin, endpoints, Identity
  Velas.Application/    # casos de uso (criar pedido, reservar estoque, avaliar)
  Velas.Domain/         # entidades e regras de negócio, sem dependências externas
  Velas.Infrastructure/ # EF Core, Mercado Pago, cliente do serviço de imagens, e-mail, Hangfire
tests/
  Velas.UnitTests/
  Velas.IntegrationTests/
  Velas.E2ETests/       # Playwright
deploy/
  postgres/papeis.sql   # usuários do banco com privilégio mínimo
docs/
  visao-e-arquitetura.md
  seguranca.md          # decisões e regras de segurança
```

Um único projeto web e um único deploy.

## Como rodar localmente

**Pré-requisitos:** [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) (a versão mínima está em `global.json`) e Docker.

**1. Banco de dados local**

```bash
cp .env.example .env          # depois troque as três senhas (ex.: openssl rand -base64 32)
docker compose up -d --wait   # PostgreSQL só em 127.0.0.1, já com os usuários velas_app e velas_migrador
```

**2. Strings de conexão** (ficam fora do repositório, no *user-secrets*; use as senhas do `.env`):

```bash
dotnet user-secrets --project src/Velas.Web set "ConnectionStrings:Velas" "Host=localhost;Database=velas;Username=velas_app;Password=<VELAS_SENHA_APP>"
dotnet user-secrets --project src/Velas.Web set "ConnectionStrings:VelasMigracoes" "Host=localhost;Database=velas;Username=velas_migrador;Password=<VELAS_SENHA_MIGRADOR>"
```

**3. Migrações e execução**

```bash
dotnet run --project src/Velas.Web -- migrar   # cria/atualiza as tabelas com o usuário migrador
dotnet dev-certs https --trust                 # certificado HTTPS local (uma vez)
dotnet run --project src/Velas.Web
```

A loja abre em `https://localhost:7221`. O site funciona **apenas em HTTPS**, inclusive localmente, porque os cookies de segurança exigem conexão segura. `https://localhost:7221/health/pronto` confirma a conexão com o banco.

**Nova migração** (depois de alterar entidades): `dotnet tool restore` e `dotnet ef migrations add <Nome> -p src/Velas.Infrastructure -s src/Velas.Infrastructure -o Dados/Migracoes`.

**Serviço de imagens** (fotos das velas; detalhes em [docs/servico-de-imagens.md](docs/servico-de-imagens.md)):

```bash
export Imagens__Pasta="$PWD/dados/fotos"          # fora do git
export Imagens__Segredo="$(openssl rand -base64 32)" # o mesmo valor vai para a loja
ASPNETCORE_HTTP_PORTS="5180;5181" Imagens__PortaInterna=5181 dotnet run --project src/Velas.Imagens
```

A porta 5180 entrega as fotos; a 5181 é a API interna, que só a loja usa. Para a loja enviar fotos pelo painel, rode-a com:

```bash
export Imagens__EnderecoInterno="http://localhost:5181"
export Imagens__EnderecoPublico="http://localhost:5180"
export Imagens__Segredo="<o mesmo valor do serviço>"
```

Sem essas três variáveis o painel funciona, mas o envio de fotos fica desligado.

**Testes:**

```bash
dotnet test   # os testes de integração sobem um PostgreSQL temporário via Docker (Testcontainers)
```

**Segredos:** nunca coloque senhas ou chaves em `appsettings.json`. Em desenvolvimento use `dotnet user-secrets --project src/Velas.Web set "Chave" "valor"`; em produção, variáveis de ambiente. Detalhes em [docs/seguranca.md](docs/seguranca.md).

**Docker:**

```bash
docker build -t velas-web .
docker run --rm -p 8080:8080 --read-only --cap-drop ALL --security-opt no-new-privileges \
  -e AllowedHosts=localhost -e ConnectionStrings__Velas="..." velas-web
```

O contêiner escuta HTTP na porta 8080 e espera estar atrás de um proxy que termina o TLS (configurado em `Seguranca:RedesDeProxiesConfiaveis`). Sem isso, ele redireciona tudo para HTTPS.

**Produção (VPS):** Caddy + loja + serviço de imagens + PostgreSQL + backup com Docker Compose, em `deploy/producao/`. Passo a passo em [docs/implantacao.md](docs/implantacao.md).

**Primeiro administrador:** crie uma conta em `/Account/Register` (em desenvolvimento o link de confirmação aparece na tela), depois rode

```bash
dotnet run --project src/Velas.Web -- promover-admin seu-email@exemplo.com
```

e ative a autenticação em dois fatores em *Minha conta*. O painel `/admin` só abre com login feito usando o código do autenticador.

**Painel:** em `/admin` você cadastra categorias, aromas e velas; dentro de cada vela adiciona as variações (tamanho × aroma) com SKU, preço e estoque, e põe a vela à venda. O resumo mostra o que está com estoque baixo e a página *Auditoria* lista quem alterou o quê.

**Login com Google (opcional):** crie credenciais OAuth no Google Cloud com a URL de retorno `https://localhost:7221/signin-google` e guarde-as no user-secrets:

```bash
dotnet user-secrets --project src/Velas.Web set "Autenticacao:Google:ClientId" "<client-id>"
dotnet user-secrets --project src/Velas.Web set "Autenticacao:Google:ClientSecret" "<client-secret>"
```

## Roteiro

1. Setup da solução .NET, CI, banco e autenticação com papéis
2. Painel administrativo: velas, variações, fotos e estoque
3. Vitrine: página inicial, listagem, busca, filtros e página da vela
4. Carrinho e checkout com Mercado Pago (sandbox) e webhooks
5. Gestão de pedidos, área do cliente e e-mails transacionais
6. Avaliações, ajustes de SEO e lançamento

## Documentação

- [Visão e arquitetura](docs/visao-e-arquitetura.md): visão do produto, escopo do MVP, stack, modelo de dados, requisitos não funcionais e questões em aberto.
- [Segurança](docs/seguranca.md): controles implementados, regras para as próximas etapas e checklist de produção.
