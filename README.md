# Loja Virtual de Velas

Loja online própria para vender as velas da marca diretamente ao consumidor. **Não é um marketplace**: há um único vendedor (a própria marca), que cadastra os produtos, controla o estoque e atende os pedidos por um painel administrativo.

## Status

🚧 **Início do desenvolvimento.** A solução .NET 10 e a base de segurança estão prontas; banco, autenticação e as telas da loja vêm nas próximas etapas. A visão do produto está em [docs/visao-e-arquitetura.md](docs/visao-e-arquitetura.md) e as decisões de segurança em [docs/seguranca.md](docs/seguranca.md).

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
| Imagens / e-mail | Cloudinary; Resend ou SendGrid |
| Infraestrutura | Docker; Azure App Service ou Railway/Render |
| Testes e CI | xUnit, Testcontainers, Playwright, GitHub Actions |

Os motivos de cada escolha e a alternativa considerada (API em C# + Next.js) estão na [seção 3 do documento de visão](docs/visao-e-arquitetura.md#3-stack-proposta-net--c).

## Estrutura planejada

```
src/
  Velas.Web/            # Blazor Web App: vitrine, área do cliente, painel /admin, endpoints, Identity
  Velas.Application/    # casos de uso (criar pedido, reservar estoque, avaliar)
  Velas.Domain/         # entidades e regras de negócio, sem dependências externas
  Velas.Infrastructure/ # EF Core, Mercado Pago, Cloudinary, e-mail, Hangfire
tests/
  Velas.UnitTests/
  Velas.IntegrationTests/
  Velas.E2ETests/       # Playwright
docs/
  visao-e-arquitetura.md
  seguranca.md          # decisões e regras de segurança
```

Um único projeto web e um único deploy.

## Como rodar localmente

**Pré-requisitos:** [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) (a versão mínima está em `global.json`) e, opcionalmente, Docker.

```bash
dotnet dev-certs https --trust   # certificado HTTPS local (uma vez)
dotnet run --project src/Velas.Web
```

A loja abre em `https://localhost:7221`. O site funciona **apenas em HTTPS**, inclusive localmente, porque os cookies de segurança exigem conexão segura.

**Testes:**

```bash
dotnet test
```

**Segredos:** nunca coloque senhas ou chaves em `appsettings.json`. Em desenvolvimento use `dotnet user-secrets --project src/Velas.Web set "Chave" "valor"`; em produção, variáveis de ambiente. Detalhes em [docs/seguranca.md](docs/seguranca.md).

**Docker:**

```bash
docker build -t velas-web .
docker run --rm -p 8080:8080 --read-only --cap-drop ALL --security-opt no-new-privileges \
  -e AllowedHosts=localhost velas-web
```

O contêiner escuta HTTP na porta 8080 e espera estar atrás de um proxy que termina o TLS (configurado em `Seguranca:RedesDeProxiesConfiaveis`). Sem isso, ele redireciona tudo para HTTPS.

> ⏳ Banco de dados (PostgreSQL + migrações) e criação do primeiro administrador entram nas próximas etapas.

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
