# Visão e Arquitetura — Marketplace de Velas

> Status: rascunho para revisão · Última atualização: 14/12/2026

## 1. Visão do produto

Um marketplace on-line onde **artesãos e pequenas marcas de velas** abrem sua própria loja e vendem para **compradores** que procuram velas aromáticas, decorativas e de presente.

### Problema

- Pequenos produtores de velas dependem de redes sociais e conversas no WhatsApp para vender, sem catálogo organizado, carrinho ou pagamento integrado.
- Compradores têm dificuldade de comparar aromas, tamanhos e preços entre produtores e de confiar em lojas desconhecidas.

### Proposta de valor

| Para quem | O que entregamos |
|---|---|
| **Vendedor** | Loja pronta em minutos, gestão de estoque por variação (aroma/tamanho), recebimento automático via Pix e cartão, painel com pedidos e vendas. |
| **Comprador** | Busca e filtros por aroma, tamanho, preço e loja; um único carrinho para várias lojas; pagamento seguro; avaliações de outros compradores. |
| **Plataforma** | Comissão sobre cada venda, retida automaticamente no pagamento (split). |

### Personas

- **Ana, artesã** — produz cerca de 100 velas por mês em casa, vende pelo Instagram e quer parar de controlar pedidos em planilha.
- **Bruno, comprador de presente** — quer achar uma vela de lavanda de tamanho médio, ver avaliações e pagar com Pix.
- **Administrador** — modera lojas e avaliações e acompanha métricas gerais.

### Métricas de sucesso (primeiros 6 meses)

- Número de lojas ativas (com ao menos 1 venda no mês).
- GMV (valor total vendido) e taxa de conversão do carrinho.
- Nota média das avaliações e taxa de pedidos com problema.

## 2. Escopo do MVP

### 2.1 Catálogo (comprador)

- Página inicial com destaques e categorias (aromáticas, decorativas, kits de presente).
- Busca por texto e filtros: aroma, tamanho, faixa de preço, loja, nota mínima.
- Página da vela: fotos, descrição, variações (aroma × tamanho), preço, estoque disponível, tempo de queima, avaliações.
- Página da loja: descrição, produtos e nota média.

### 2.2 Carrinho

- Adicionar variações específicas com quantidade, validando o estoque.
- Carrinho único com itens de várias lojas, agrupados por loja (cada loja gera um subpedido e um frete próprio).
- Carrinho persistido para usuário logado; para visitante, guardado no navegador e unido ao fazer login.

### 2.3 Checkout

- Cadastro/login (e-mail e senha ou conta Google).
- Endereço de entrega e cálculo de frete por loja (MVP: tabela fixa por região definida pelo vendedor; integração com transportadora na fase 2).
- Pagamento via **Pix, cartão de crédito e boleto**, com split automático entre vendedor e plataforma.
- Reserva de estoque ao criar o pedido; baixa definitiva quando o pagamento é confirmado (webhook); liberação se o pagamento expirar.
- E-mails transacionais: pedido recebido, pagamento confirmado, pedido enviado.

### 2.4 Painel do vendedor

- Cadastro da loja (nome, logo, descrição, dados para recebimento).
- CRUD de velas e variações (aroma, tamanho, preço, estoque, fotos).
- Lista de pedidos com mudança de status (pago → em preparação → enviado com código de rastreio → entregue).
- Resumo de vendas: faturamento do período, pedidos por status, produtos com estoque baixo.

### 2.5 Avaliações

- Comprador avalia (nota 1–5 e comentário) apenas itens de pedidos entregues.
- Vendedor pode responder uma vez a cada avaliação.

### 2.6 Administração (mínimo)

- Aprovar/suspender lojas e ocultar avaliações abusivas.

### Fora do MVP (fase 2+)

Cupons de desconto, integração com Correios/Melhor Envio, chat comprador–vendedor, assinatura mensal de velas, app mobile, programa de fidelidade.

## 3. Stack proposta (.NET / C#)

> Stack definida a pedido do Carlos: back-end e front-end em **C#**.

### 3.1 Escolhas

| Camada | Escolha | Por quê |
|---|---|---|
| Plataforma | **.NET 10 (LTS) com C#** | Versão com suporte de longo prazo, ótimo desempenho e um só idioma em todo o projeto. |
| Aplicação web | **ASP.NET Core — Blazor Web App** | Front-end e back-end no mesmo projeto em C#. O catálogo usa renderização estática no servidor (bom para SEO e velocidade); carrinho e painel do vendedor usam componentes interativos. |
| API | **ASP.NET Core Minimal APIs** | Endpoints REST para webhooks de pagamento e para um futuro app mobile. |
| UI | **MudBlazor** (ou Tailwind CSS) | Biblioteca de componentes pronta para Blazor (tabelas, formulários, diálogos) que acelera o painel do vendedor. |
| Banco de dados | **PostgreSQL** | Dados relacionais (pedidos, itens, estoque) e transações para evitar venda acima do estoque. |
| ORM | **Entity Framework Core** + provedor **Npgsql** | Modelo em classes C#, migrações versionadas no repositório, LINQ tipado. |
| Autenticação | **ASP.NET Core Identity** + login com Google | Cadastro, senha com hash, confirmação de e-mail e papéis comprador/vendedor/admin já prontos. |
| Pagamentos | **Mercado Pago** (SDK oficial .NET, split de marketplace) | Pix, cartão e boleto no Brasil; o split repassa o valor ao vendedor e retém a comissão da plataforma. |
| Imagens | **Cloudinary** (SDK .NET) ou armazenamento S3 compatível | Upload, redimensionamento e CDN. |
| E-mail | **Resend** ou **SendGrid** (SDKs .NET) | E-mails transacionais com templates Razor. |
| Tarefas agendadas | **Hangfire** (persistido no Postgres) | Expirar pedidos não pagos, reprocessar webhooks, enviar e-mails em segundo plano. |
| Busca | Busca full-text do **Postgres** via EF Core | Suficiente para o MVP; Meilisearch só se necessário. |
| Hospedagem | **Docker** em **Azure App Service** (ou Railway/Render) + **Azure Database for PostgreSQL** (ou Neon) | Azure tem integração nativa com .NET; Railway/Render são alternativas mais baratas para começar. |
| Qualidade | xUnit, Testcontainers (Postgres real nos testes), Playwright para .NET, GitHub Actions | Testes unitários, de integração e do fluxo carrinho → checkout em cada PR. |
| Observabilidade | Serilog + OpenTelemetry + Sentry | Erros de pagamento e webhooks precisam ser rastreáveis. |

### 3.2 Organização da solução

```
src/
  Velas.Web/            # Blazor Web App: páginas, componentes, endpoints, Identity
  Velas.Application/    # casos de uso (criar pedido, reservar estoque, avaliar)
  Velas.Domain/         # entidades e regras de negócio, sem dependências externas
  Velas.Infrastructure/ # EF Core, Mercado Pago, Cloudinary, e-mail, Hangfire
tests/
  Velas.UnitTests/
  Velas.IntegrationTests/
  Velas.E2ETests/       # Playwright
```

Começa como um **monólito modular** (um único deploy), com as camadas separadas para que a API possa ser extraída depois sem reescrever regras de negócio.

### 3.3 Visão geral da arquitetura

```
 Navegador (comprador / vendedor / admin)
              │
              ▼
 ┌──────────────────────────────────────┐
 │  ASP.NET Core (.NET 10) em contêiner │
 │  • Blazor: catálogo SSR + painéis    │
 │  • Minimal APIs (webhooks)           │
 │  • Identity (sessões e papéis)       │
 │  • Hangfire (tarefas agendadas)      │
 └──────┬───────────┬──────────┬────────┘
        │           │          │
        ▼           ▼          ▼
  PostgreSQL    Mercado Pago   Cloudinary
  (EF Core)     (pagamento +   (imagens)
                 webhooks)
        │
        ▼
  Resend / SendGrid (e-mails)
```

Fluxo de pagamento:

1. O comprador finaliza o carrinho; o servidor cria o `Pedido` e os `SubPedidos` por loja, reserva o estoque numa transação e cria o pagamento no Mercado Pago.
2. O comprador paga (Pix/cartão/boleto).
3. O Mercado Pago chama o webhook `POST /api/webhooks/mercadopago`; o servidor valida a assinatura, marca o pagamento como aprovado (de forma idempotente) e confirma a baixa do estoque.
4. Vendedor e comprador recebem e-mail; o subpedido aparece no painel do vendedor.

### 3.4 Alternativa considerada

**ASP.NET Core Web API + front-end em Next.js/React.** Dá mais liberdade de design e um ecossistema de front-end maior, mas exige duas linguagens (C# e TypeScript) e dois deploys. Faz sentido se a equipe tiver alguém forte em React; caso contrário, Blazor mantém tudo em C#.

## 4. Modelo de dados inicial

### 4.1 Diagrama

```mermaid
erDiagram
    USUARIO ||--o| LOJA : "possui (vendedor)"
    USUARIO ||--o{ ENDERECO : tem
    USUARIO ||--o{ PEDIDO : faz
    USUARIO ||--o{ AVALIACAO : escreve
    USUARIO ||--o| CARRINHO : tem
    LOJA ||--o{ VELA : vende
    VELA ||--o{ VARIACAO_VELA : "tem variações"
    VELA ||--o{ IMAGEM_VELA : tem
    AROMA ||--o{ VARIACAO_VELA : classifica
    CARRINHO ||--o{ ITEM_CARRINHO : contem
    VARIACAO_VELA ||--o{ ITEM_CARRINHO : referencia
    PEDIDO ||--|{ SUBPEDIDO : "dividido por loja"
    LOJA ||--o{ SUBPEDIDO : recebe
    SUBPEDIDO ||--|{ ITEM_PEDIDO : contem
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
| senha_hash | text, nulo | nulo quando o login é só pelo Google |
| papel | enum `COMPRADOR`, `VENDEDOR`, `ADMIN` | um vendedor também pode comprar |
| telefone | text, nulo | |

**Endereco** — `usuario_id`, `cep`, `logradouro`, `numero`, `complemento`, `bairro`, `cidade`, `uf`, `principal` (bool).

**Loja**

| Campo | Tipo | Observação |
|---|---|---|
| dono_id | FK Usuario, único | uma loja por vendedor no MVP |
| nome, slug | text, slug único | slug usado na URL `/lojas/[slug]` |
| descricao, logo_url | text | |
| status | enum `PENDENTE`, `ATIVA`, `SUSPENSA` | aprovação pelo admin |
| mp_conta_id | text | conta Mercado Pago conectada para o split |
| comissao_percentual | decimal | padrão da plataforma, ajustável por loja |
| tabela_frete | jsonb | valores fixos por região no MVP |

**Vela** (produto)

| Campo | Tipo | Observação |
|---|---|---|
| loja_id | FK Loja | |
| nome, slug | text | |
| descricao | text | |
| categoria | enum `AROMATICA`, `DECORATIVA`, `KIT` | |
| tipo_cera | enum `SOJA`, `PARAFINA`, `COCO`, `ABELHA`, `MISTA` | |
| ativa | bool | ocultar sem excluir |
| nota_media, total_avaliacoes | decimal, int | desnormalizados para listagem rápida |

**Aroma** — `nome` (único, ex.: "Lavanda"), `familia` (floral, cítrico, amadeirado, doce...). Tabela compartilhada para permitir filtro por aroma entre lojas.

**VariacaoVela** (SKU: combinação de aroma e tamanho)

| Campo | Tipo | Observação |
|---|---|---|
| vela_id | FK Vela | |
| aroma_id | FK Aroma, nulo | nulo para velas sem aroma |
| tamanho | enum `P`, `M`, `G` | |
| peso_gramas | int | |
| tempo_queima_horas | int | |
| preco_centavos | int | |
| estoque | int ≥ 0 | |
| estoque_reservado | int ≥ 0 | reservado por pedidos aguardando pagamento |
| sku | text, único por loja | |

Restrição: único (`vela_id`, `aroma_id`, `tamanho`).

**ImagemVela** — `vela_id`, `url`, `ordem`.

**Carrinho** — `usuario_id` (único). **ItemCarrinho** — `carrinho_id`, `variacao_id`, `quantidade`.

**Pedido** (o que o comprador pagou)

| Campo | Tipo | Observação |
|---|---|---|
| comprador_id | FK Usuario | |
| endereco_entrega | jsonb | cópia do endereço no momento da compra |
| subtotal_centavos, frete_centavos, total_centavos | int | |
| status | enum `AGUARDANDO_PAGAMENTO`, `PAGO`, `CANCELADO`, `EXPIRADO` | |

**SubPedido** (a parte de cada loja)

| Campo | Tipo | Observação |
|---|---|---|
| pedido_id | FK Pedido | |
| loja_id | FK Loja | |
| subtotal_centavos, frete_centavos | int | |
| comissao_centavos | int | valor retido pela plataforma |
| status | enum `AGUARDANDO_PAGAMENTO`, `PAGO`, `EM_PREPARACAO`, `ENVIADO`, `ENTREGUE`, `CANCELADO` | |
| codigo_rastreio | text, nulo | |

**ItemPedido** — `subpedido_id`, `variacao_id`, `nome_snapshot`, `aroma_snapshot`, `tamanho_snapshot`, `preco_unitario_centavos`, `quantidade`. Os campos *snapshot* preservam o que foi comprado mesmo que o vendedor edite o produto depois.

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
| resposta_vendedor | text, nulo | |
| visivel | bool | moderação pelo admin |

### 4.3 Regras importantes

- **Estoque**: reservar e baixar dentro de uma transação com `UPDATE ... WHERE estoque - estoque_reservado >= quantidade` para impedir venda acima do disponível.
- **Expiração**: um job agendado (Hangfire) cancela pedidos `AGUARDANDO_PAGAMENTO` vencidos e devolve a reserva.
- **Webhooks idempotentes**: processar cada `provedor_pagamento_id` uma única vez.
- **Autorização**: vendedor só acessa dados da própria loja; comprador só vê os próprios pedidos.

## 5. Requisitos não funcionais

- **LGPD**: coletar só os dados necessários, política de privacidade, exclusão de conta sob pedido. Dados de cartão nunca passam pelo nosso servidor (tokenização do Mercado Pago).
- **Desempenho**: páginas de catálogo com cache/ISR; meta de LCP < 2,5 s no celular.
- **Acessibilidade**: WCAG 2.1 AA nas páginas de compra.
- **Segurança**: senhas com hash (padrão do ASP.NET Core Identity), proteção antiforgery (CSRF) do ASP.NET Core, rate limit em login e checkout, segredos apenas em variáveis de ambiente.

## 6. Roteiro sugerido

| Etapa | Entrega |
|---|---|
| 1 | Setup do projeto, CI, banco e autenticação com papéis |
| 2 | Painel do vendedor: loja, velas, variações e estoque |
| 3 | Catálogo público: listagem, busca, filtros, página da vela e da loja |
| 4 | Carrinho e checkout com Mercado Pago (sandbox) e webhooks |
| 5 | Gestão de pedidos pelo vendedor e e-mails transacionais |
| 6 | Avaliações, moderação admin e lançamento beta com lojas convidadas |

## 7. Questões em aberto

- Front-end: Blazor (tudo em C#) ou Next.js com API em C# (seção 3.4).
- Hospedagem: Azure ou Railway/Render.
- Percentual de comissão da plataforma e se haverá mensalidade para vendedores.
- Vendedores pessoa física (CPF) poderão vender ou só CNPJ/MEI?
- Frete: tabela fixa do vendedor no MVP é suficiente ou já precisamos de Correios/Melhor Envio?
- Política de trocas e devoluções e quem arca com o estorno.
