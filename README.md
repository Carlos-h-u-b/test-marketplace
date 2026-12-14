# Loja Virtual de Velas

Loja online própria para vender as velas da marca diretamente ao consumidor. **Não é um marketplace**: há um único vendedor (a própria marca), que cadastra os produtos, controla o estoque e atende os pedidos por um painel administrativo.

## Status

🚧 **Fase de documentação.** Ainda não há código neste repositório. A visão do produto, o escopo do MVP, a stack e o modelo de dados estão descritos em [docs/visao-e-arquitetura.md](docs/visao-e-arquitetura.md).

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
```

Um único projeto web e um único deploy.

## Como rodar localmente

> ⏳ **A preencher quando o código existir.** Esta seção deve cobrir:

- **Pré-requisitos:** versão do .NET SDK, Docker, etc.
- **Banco de dados:** como subir o PostgreSQL (ex.: `docker compose up`) e aplicar as migrações do EF Core.
- **Configuração:** variáveis de ambiente necessárias (conexão com o banco, chaves de sandbox do Mercado Pago, Cloudinary, e-mail, login com Google). Segredos nunca devem ser commitados.
- **Execução:** comando para iniciar a aplicação e a URL local.
- **Testes:** como rodar os testes unitários, de integração e end-to-end.
- **Usuário administrador:** como criar o primeiro usuário com papel `ADMIN`.

## Roteiro

1. Setup da solução .NET, CI, banco e autenticação com papéis
2. Painel administrativo: velas, variações, fotos e estoque
3. Vitrine: página inicial, listagem, busca, filtros e página da vela
4. Carrinho e checkout com Mercado Pago (sandbox) e webhooks
5. Gestão de pedidos, área do cliente e e-mails transacionais
6. Avaliações, ajustes de SEO e lançamento

## Documentação

- [Visão e arquitetura](docs/visao-e-arquitetura.md): visão do produto, escopo do MVP, stack, modelo de dados, requisitos não funcionais e questões em aberto.
