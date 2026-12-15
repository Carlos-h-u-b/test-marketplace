# Visão e Arquitetura — Loja Virtual de Velas

> Status: rascunho para revisão · Última atualização: 14/12/2026

## 1. Visão do produto

Uma **loja virtual própria** para vender as velas da marca diretamente ao consumidor. Há um único vendedor (a própria marca), que cadastra os produtos, controla o estoque e atende os pedidos por um painel administrativo.

### Problema

- As vendas hoje dependem de redes sociais e conversas no WhatsApp, sem catálogo organizado, carrinho ou pagamento integrado.
- O controle de pedidos e estoque é manual, o que gera erros e vendas de produtos esgotados.

### Proposta de valor

| Para quem | O que entregamos |
|---|---|
| **Cliente** | Catálogo com fotos, filtros por aroma, tamanho e preço; carrinho; pagamento por Pix, cartão ou boleto; acompanhamento do pedido; avaliações de outros clientes. |
| **Dono da loja** | Painel para cadastrar velas e variações, controlar estoque, acompanhar pedidos e vendas, sem depender de planilhas. |

### Personas

- **Bruno, cliente presenteando** — quer achar uma vela de lavanda de tamanho médio, ver avaliações e pagar com Pix.
- **Carla, cliente recorrente** — compra o aroma favorito todo mês e quer recomprar rápido.
- **Dono/administrador** — publica produtos, separa e envia pedidos, responde avaliações.

### Métricas de sucesso (primeiros 6 meses)

- Faturamento mensal e ticket médio.
- Taxa de conversão (visitas → pedidos pagos) e de abandono de carrinho.
- Taxa de recompra e nota média das avaliações.

## 2. Escopo do MVP

### 2.1 Catálogo

- Página inicial com destaques, lançamentos e categorias (aromáticas, decorativas, kits de presente).
- Busca por texto e filtros: aroma, família olfativa, tamanho, faixa de preço, nota mínima.
- Página da vela: fotos, descrição, variações (aroma × tamanho), preço, disponibilidade, tempo de queima, avaliações.

### 2.2 Carrinho

- Adicionar variações específicas com quantidade, validando o estoque.
- Carrinho persistido para cliente logado; para visitante, guardado no navegador e unido ao fazer login.

### 2.3 Checkout

- Cadastro/login (e-mail e senha ou conta Google); compra sem cadastro pode vir na fase 2.
- Endereço de entrega e cálculo de frete (MVP: tabela por região ou faixa de CEP, com frete grátis acima de um valor; integração com Correios/Melhor Envio na fase 2).
- Pagamento via **Pix, cartão de crédito e boleto** pelo Mercado Pago.
- Reserva de estoque ao criar o pedido; baixa definitiva quando o pagamento é confirmado (webhook); liberação se o pagamento expirar.
- E-mails transacionais: pedido recebido, pagamento confirmado, pedido enviado (com código de rastreio).

### 2.4 Área do cliente

- Histórico de pedidos e status de cada um.
- Endereços salvos e botão "comprar novamente".

### 2.5 Painel administrativo (dono da loja)

- CRUD de velas, variações (aroma, tamanho, preço, estoque) e fotos; ativar/desativar produtos.
- Lista de pedidos com mudança de status (pago → em preparação → enviado com código de rastreio → entregue) e cancelamento.
- Alerta de estoque baixo.
- Resumo de vendas: faturamento do período, pedidos por status, produtos mais vendidos.
- Moderação e resposta de avaliações.
- Configurações da loja: tabela de frete, valor de frete grátis, dados de contato.

### 2.6 Avaliações

- Cliente avalia (nota 1–5 e comentário) apenas itens de pedidos entregues.
- A loja pode responder e ocultar avaliações abusivas.

### Fora do MVP (fase 2+)

Cupons de desconto, integração com Correios/Melhor Envio, compra sem cadastro, assinatura mensal de velas, lista de desejos, programa de fidelidade, app mobile.

## 3. Stack proposta (.NET / C#)

> Stack definida a pedido do Carlos: back-end e front-end em **C#**.

### 3.1 Escolhas

| Camada | Escolha | Por quê |
|---|---|---|
| Plataforma | **.NET 10 (LTS) com C#** | Versão com suporte de longo prazo, ótimo desempenho e um só idioma em todo o projeto. |
| Aplicação web | **ASP.NET Core — Blazor Web App** | Loja e painel administrativo no mesmo projeto em C#. O catálogo usa renderização estática no servidor (bom para SEO e velocidade); carrinho e painel usam componentes interativos. |
| API | **ASP.NET Core Minimal APIs** | Endpoint do webhook de pagamento e base para um futuro app mobile. |
| UI | **MudBlazor** (painel) + CSS próprio ou Tailwind (vitrine) | Componentes prontos aceleram o painel; a vitrine ganha identidade visual própria. |
| Banco de dados | **PostgreSQL** | Dados relacionais (pedidos, itens, estoque) e transações para evitar venda acima do estoque. |
| ORM | **Entity Framework Core** + provedor **Npgsql** | Modelo em classes C#, migrações versionadas no repositório, LINQ tipado. |
| Autenticação | **ASP.NET Core Identity** + login com Google | Cadastro, senha com hash, confirmação de e-mail e papéis cliente/admin já prontos. |
| Pagamentos | **Mercado Pago** (SDK oficial .NET, Checkout Transparente ou Checkout Pro) | Pix, cartão e boleto no Brasil, com o dinheiro caindo direto na conta da loja. |
| Imagens | **Serviço próprio** (`Velas.Imagens`, em proposta) | Upload, redimensionamento e entrega na própria VPS. Ver [servico-de-imagens.md](servico-de-imagens.md). |
| E-mail | **Resend** ou **SendGrid** (SDKs .NET) | E-mails transacionais com templates Razor. |
| Tarefas agendadas | **Hangfire** (persistido no Postgres) | Expirar pedidos não pagos, reprocessar webhooks, enviar e-mails em segundo plano. |
| Busca | Busca full-text do **Postgres** via EF Core | Mais que suficiente para o catálogo de uma loja. |
| Hospedagem | **Docker** em **Azure App Service** (ou Railway/Render) + **Azure Database for PostgreSQL** (ou Neon) | Azure tem integração nativa com .NET; Railway/Render são alternativas mais baratas para começar. |
| Qualidade | xUnit, Testcontainers (Postgres real nos testes), Playwright para .NET, GitHub Actions | Testes unitários, de integração e do fluxo carrinho → checkout em cada PR. |
| Observabilidade | Serilog + OpenTelemetry + Sentry | Erros de pagamento e webhooks precisam ser rastreáveis. |

### 3.2 Organização da solução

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
```

Um único projeto web e um único deploy. O painel administrativo fica em `/admin`, protegido pelo papel `ADMIN`.

### 3.3 Visão geral da arquitetura

```
 Navegador (cliente / dono da loja)
              │
              ▼
 ┌──────────────────────────────────────┐
 │  ASP.NET Core (.NET 10) em contêiner │
 │  • Blazor: vitrine SSR + /admin      │
 │  • Minimal APIs (webhooks)           │
 │  • Identity (sessões e papéis)       │
 │  • Hangfire (tarefas agendadas)      │
 └──────┬───────────┬──────────┬────────┘
        │           │          │
        ▼           ▼          ▼
  PostgreSQL    Mercado Pago   Velas.Imagens
  (EF Core)     (pagamento +   (serviço próprio)
                 webhooks)
        │
        ▼
  Resend / SendGrid (e-mails)
```

Fluxo de pagamento:

1. O cliente finaliza o carrinho; o servidor cria o `Pedido`, reserva o estoque numa transação e cria o pagamento no Mercado Pago.
2. O cliente paga (Pix/cartão/boleto).
3. O Mercado Pago chama o webhook `POST /api/webhooks/mercadopago`; o servidor valida a assinatura, marca o pagamento como aprovado (de forma idempotente) e confirma a baixa do estoque.
4. O cliente recebe o e-mail de confirmação e o pedido aparece no painel administrativo para separação.

### 3.4 Alternativa considerada

**ASP.NET Core Web API + front-end em Next.js/React.** Dá mais liberdade de design e um ecossistema de front-end maior, mas exige duas linguagens (C# e TypeScript) e dois deploys. Faz sentido se houver alguém forte em React; caso contrário, Blazor mantém tudo em C#.

## 4. Modelo de dados inicial

### 4.1 Diagrama

```mermaid
erDiagram
    USUARIO ||--o{ ENDERECO : tem
    USUARIO ||--o{ PEDIDO : faz
    USUARIO ||--o{ AVALIACAO : escreve
    USUARIO ||--o| CARRINHO : tem
    CATEGORIA ||--o{ VELA : agrupa
    VELA ||--o{ VARIACAO_VELA : "tem variações"
    VELA ||--o{ IMAGEM_VELA : tem
    AROMA ||--o{ VARIACAO_VELA : classifica
    CARRINHO ||--o{ ITEM_CARRINHO : contem
    VARIACAO_VELA ||--o{ ITEM_CARRINHO : referencia
    PEDIDO ||--|{ ITEM_PEDIDO : contem
    VARIACAO_VELA ||--o{ ITEM_PEDIDO : referencia
    PEDIDO ||--o{ PAGAMENTO : tem
    VELA ||--o{ AVALIACAO : recebe
    ITEM_PEDIDO ||--o| AVALIACAO : origina
```

### 4.2 Entidades

Todas as tabelas têm `id` (UUID), `criado_em` e `atualizado_em`. Valores monetários são guardados em **centavos** (`integer`) para evitar erros de arredondamento.

**Usuario**

| Campo | Tipo | Observação |
|---|---|---|
| nome | text | |
| email | text, único | |
| senha_hash | text, nulo | nulo quando o login é só pelo Google (gerenciado pelo Identity) |
| papel | enum `CLIENTE`, `ADMIN` | `ADMIN` é o dono da loja e quem ele autorizar |
| telefone | text, nulo | |

**Endereco** — `usuario_id`, `cep`, `logradouro`, `numero`, `complemento`, `bairro`, `cidade`, `uf`, `principal` (bool).

**Categoria** — `nome`, `slug` (único), `ordem`. Ex.: Aromáticas, Decorativas, Kits de presente.

**Vela** (produto)

| Campo | Tipo | Observação |
|---|---|---|
| categoria_id | FK Categoria | |
| nome, slug | text, slug único | slug usado na URL `/velas/[slug]` |
| descricao | text | |
| tipo_cera | enum `SOJA`, `PARAFINA`, `COCO`, `ABELHA`, `MISTA` | |
| destaque | bool | aparece na página inicial |
| ativa | bool | ocultar sem excluir |
| nota_media, total_avaliacoes | decimal, int | desnormalizados para listagem rápida |

**Aroma** — `nome` (único, ex.: "Lavanda"), `familia` (floral, cítrico, amadeirado, doce...). Usado nos filtros.

**VariacaoVela** (SKU: combinação de aroma e tamanho)

| Campo | Tipo | Observação |
|---|---|---|
| vela_id | FK Vela | |
| aroma_id | FK Aroma, nulo | nulo para velas sem aroma |
| tamanho | enum `P`, `M`, `G` | |
| peso_gramas | int | também usado no cálculo de frete |
| tempo_queima_horas | int | |
| preco_centavos | int | |
| estoque | int ≥ 0 | |
| estoque_reservado | int ≥ 0 | reservado por pedidos aguardando pagamento |
| estoque_minimo | int | dispara o alerta de estoque baixo |
| sku | text, único | |

Restrição: único (`vela_id`, `aroma_id`, `tamanho`).

**ImagemVela** — `vela_id`, `url`, `ordem`.

**Carrinho** — `usuario_id` (único). **ItemCarrinho** — `carrinho_id`, `variacao_id`, `quantidade`.

**Pedido**

| Campo | Tipo | Observação |
|---|---|---|
| numero | int sequencial, único | número amigável mostrado ao cliente (#1042) |
| cliente_id | FK Usuario | |
| endereco_entrega | jsonb | cópia do endereço no momento da compra |
| subtotal_centavos, frete_centavos, total_centavos | int | |
| status | enum `AGUARDANDO_PAGAMENTO`, `PAGO`, `EM_PREPARACAO`, `ENVIADO`, `ENTREGUE`, `CANCELADO`, `EXPIRADO` | |
| codigo_rastreio | text, nulo | |
| expira_em | timestamp | prazo do Pix/boleto antes de liberar a reserva |

**ItemPedido** — `pedido_id`, `variacao_id`, `nome_snapshot`, `aroma_snapshot`, `tamanho_snapshot`, `preco_unitario_centavos`, `quantidade`. Os campos *snapshot* preservam o que foi comprado mesmo que o produto seja editado depois.

**Pagamento**

| Campo | Tipo | Observação |
|---|---|---|
| pedido_id | FK Pedido | |
| provedor | text | `mercadopago` |
| provedor_pagamento_id | text, único | garante idempotência dos webhooks |
| metodo | enum `PIX`, `CARTAO`, `BOLETO` | |
| status | enum `PENDENTE`, `APROVADO`, `RECUSADO`, `ESTORNADO`, `EXPIRADO` | |
| valor_centavos | int | |
| payload | jsonb | última resposta do provedor, para auditoria |

**Avaliacao**

| Campo | Tipo | Observação |
|---|---|---|
| autor_id | FK Usuario | |
| vela_id | FK Vela | |
| item_pedido_id | FK ItemPedido, único | só quem comprou avalia, uma vez por item |
| nota | int 1–5 | |
| comentario | text | |
| resposta_loja | text, nulo | |
| visivel | bool | moderação pelo admin |

**ConfiguracaoLoja** (registro único) — `nome_loja`, `email_contato`, `whatsapp`, `tabela_frete` (jsonb por região/faixa de CEP), `frete_gratis_acima_centavos`.

### 4.3 Regras importantes

- **Estoque**: reservar e baixar dentro de uma transação com `UPDATE ... WHERE estoque - estoque_reservado >= quantidade` para impedir venda acima do disponível.
- **Expiração**: um job agendado (Hangfire) cancela pedidos `AGUARDANDO_PAGAMENTO` vencidos e devolve a reserva.
- **Webhooks idempotentes**: processar cada `provedor_pagamento_id` uma única vez.
- **Autorização**: `/admin` só para o papel `ADMIN`; cliente só vê os próprios pedidos e endereços.

## 5. Requisitos não funcionais

- **LGPD**: coletar só os dados necessários, política de privacidade, exclusão de conta sob pedido. Dados de cartão nunca passam pelo nosso servidor (tokenização do Mercado Pago).
- **Desempenho**: páginas de catálogo renderizadas no servidor com cache; meta de LCP < 2,5 s no celular.
- **Acessibilidade**: WCAG 2.1 AA nas páginas de compra.
- **Segurança**: senhas com hash (padrão do ASP.NET Core Identity), proteção antiforgery (CSRF) do ASP.NET Core, rate limit em login e checkout, autenticação em dois fatores para administradores, segredos apenas em variáveis de ambiente. Detalhes e decisões em [seguranca.md](seguranca.md).

## 6. Roteiro sugerido

| Etapa | Entrega |
|---|---|
| 1 | Setup da solução .NET, CI, banco e autenticação com papéis |
| 2 | Painel administrativo: velas, variações, fotos e estoque |
| 3 | Vitrine: página inicial, listagem, busca, filtros e página da vela |
| 4 | Carrinho e checkout com Mercado Pago (sandbox) e webhooks |
| 5 | Gestão de pedidos no painel, área do cliente e e-mails transacionais |
| 6 | Avaliações, ajustes de SEO e lançamento |

## 7. Questões em aberto

- Front-end: Blazor (tudo em C#) ou Next.js com API em C# (seção 3.4).
- Hospedagem: Azure ou Railway/Render.
- Frete: tabela própria no MVP é suficiente ou já precisamos de Correios/Melhor Envio? Haverá retirada no local?
- Valor mínimo para frete grátis.
- Política de trocas e devoluções.
- Nome e identidade visual da loja.
