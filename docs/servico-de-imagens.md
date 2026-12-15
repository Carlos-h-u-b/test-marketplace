# Serviço de imagens próprio ("Velas Imagens"): especificação

> **Status:** proposta para revisão, com as decisões do dono da loja registradas na seção 13. Substitui o Cloudinary previsto em `visao-e-arquitetura.md`.
> Nada aqui foi implementado ainda. Depois da aprovação, as seções 12 e 13 viram o plano dos PRs.

## 1. Objetivo

Guardar, processar e entregar as fotos da loja **sem depender de serviço externo**, rodando na VPS da Locaweb junto com a loja.

O serviço faz quatro coisas:

1. **Recebe** fotos enviadas pelo painel `/admin`.
2. **Confere e limpa** cada foto: tipo real, tamanho, dimensões e remoção da localização GPS e de outros metadados.
3. **Gera versões em tamanhos fixos** (miniatura, pequena, média, grande) em WebP.
4. **Entrega** essas versões ao navegador dos clientes com cache longo, e permite **listar, achar órfãs e apagar** fotos.

**Fora do escopo:** vídeos, edição de imagem (recorte manual, filtros), transformações livres pela URL (motivo na seção 6), e qualquer CDN paga (pode entrar depois sem mudar o serviço).

## 2. Por que um serviço separado

| Opção | Prós | Contras |
|---|---|---|
| Cloudinary | Zero manutenção, CDN mundial | Conta e chaves externas, custo acima do plano grátis, fotos fora do nosso controle |
| Pasta dentro da própria loja | Mais simples | Arquivo enviado por usuário servido pela mesma origem da loja; processar imagem no mesmo processo que guarda sessões e pagamentos; falha num afeta o outro |
| **Serviço próprio separado (proposta)** | Fotos sob nosso controle, sem custo extra; isolamento: se o decodificador de imagem tiver uma falha, o invasor cai num contêiner sem banco, sem cookies e sem segredos de pagamento | Um contêiner a mais para manter, e **o backup passa a ser responsabilidade nossa** (seção 10) |

Processar imagem é a parte mais arriscada de qualquer upload: a falha crítica do libwebp em 2023 (CVE-2023-4863), por exemplo, afetou navegadores e servidores. Por isso o processamento fica isolado num processo à parte, com o mínimo de permissões.

## 3. Arquitetura

```
Internet ──HTTPS──> Caddy (proxy reverso, TLS automático)
                     ├── loja.seudominio.com.br ──> contêiner "loja"  (Blazor, Identity, pagamentos)
                     │                                  │  API interna (rede Docker privada, assinada)
                     │                                  ▼
                     └── img.seudominio.com.br ──> contêiner "imagens" (só GET público)
                                                        │
                                                   volume "fotos" (/dados/fotos)
```

- **Projeto novo** `src/Velas.Imagens`: API mínima em ASP.NET Core (.NET 10), na mesma solução, com Dockerfile próprio.
- **Subdomínio próprio** (`img.`) para entregar as fotos. O navegador trata como outra origem: nenhum cookie da loja vai junto, e um arquivo malicioso nunca roda com os privilégios da loja.
- **Duas portas de entrada no mesmo serviço:**
  - **Pública** (porta 8080, publicada pelo Caddy): só `GET` de versões prontas.
  - **Interna** (porta 8081, só na rede Docker `interna`, **nunca** publicada): enviar, listar, apagar. Só a loja fala com ela.
- O serviço **não acessa o PostgreSQL**. Descrição da foto, ordem e vela a que pertence continuam no banco da loja; o serviço só sabe de arquivos.

## 4. Fluxo de envio

1. O admin escolhe a foto no painel (como hoje).
2. A loja já faz a primeira barreira (que já existe no código): até 8 MB, tipo real pelos bytes (JPEG, PNG ou WebP), dimensões entre 200 e 8000 px, sem animação, metadados removidos.
3. A loja envia os bytes à **API interna** com uma requisição assinada (seção 7.2).
4. O serviço **repete todas as verificações** (não confia na loja) e então:
   1. decodifica a imagem com limite de pixels e de tempo;
   2. corrige a orientação (fotos de celular "deitadas") e converte para sRGB;
   3. **regrava do zero** o original em WebP de alta qualidade. Regravar descarta qualquer coisa escondida no arquivo: metadados, dados depois do fim da imagem, "poliglotas" (arquivo que é imagem e script ao mesmo tempo);
   4. gera as versões da seção 5;
   5. grava tudo de forma atômica (arquivo temporário e renomeia; se algo falhar no meio, nada fica pela metade);
   6. responde `{ id, largura, altura, bytes, sha256, versoes }`.
5. A loja grava no banco o `id` com a descrição e a ordem, e registra na auditoria.
6. Se a gravação no banco falhar, a loja pede ao serviço para apagar o `id` (não sobra foto órfã). Esse cuidado já existe no código atual.

**Fotos repetidas:** o serviço calcula o SHA-256 da imagem regravada. A mesma foto enviada duas vezes recebe um `id` novo (a loja trata cada uso como independente), mas o relatório de órfãs (seção 8) aponta duplicadas.

## 5. Versões geradas (fixas)

| Nome | Lado maior | Uso |
|---|---|---|
| `mini` | 200 px, recorte quadrado | Miniaturas no painel, carrinho |
| `p` | 480 px | Listagem em celular |
| `m` | 960 px | Listagem em computador, página da vela em celular |
| `g` | 1600 px | Página da vela em computador, zoom |
| `original` | até 2400 px | Fica **só no servidor**, nunca é publicado; serve para gerar versões novas no futuro |

- Formato **WebP** (todos os navegadores atuais suportam). Qualidade 80 para as versões, 90 para o original.
- Nunca aumenta uma foto: se a original tiver 900 px, a `g` fica com 900 px.
- A loja monta o `<img srcset>` com `p`, `m` e `g`, e o navegador escolhe o tamanho certo. Menos dados no celular dos clientes.
- **Versão nova no futuro** (ex.: `xl`): um comando `regerar-versoes` cria a versão a partir dos originais, sem pedir as fotos de novo.

## 6. Entrega pública

```
GET https://img.seudominio.com.br/v/{id}/{versao}.webp
```

- `id`: 32 caracteres hexadecimais gerados pelo serviço (UUID v7, sem traços). Nunca vem do nome do arquivo enviado.
- `versao`: só `mini`, `p`, `m` ou `g`. Qualquer outro valor responde **404** sem tocar no disco.
- **Sem transformação pela URL** (do tipo `?w=1234`): cada largura pedida exigiria processar a imagem na hora, e qualquer pessoa poderia derrubar o servidor pedindo milhares de tamanhos diferentes. Com versões fixas, cada pedido é só a leitura de um arquivo pronto.
- Cabeçalhos de toda resposta de imagem:
  - `Content-Type: image/webp` fixo (nunca deduzido do arquivo);
  - `X-Content-Type-Options: nosniff`;
  - `Content-Security-Policy: default-src 'none'; sandbox` (mesmo aberto direto na aba, nada roda);
  - `Cache-Control: public, max-age=31536000, immutable` (uma foto nunca muda; trocar de foto gera outro `id`);
  - `ETag` com o SHA-256; `Cross-Origin-Resource-Policy: cross-origin` só para a loja poder exibir.
- **Sem listagem de pastas**, sem `HEAD`/`GET` em outros caminhos, e o caminho no disco é montado só a partir de `id` e `versao` já validados (sem chance de `../`).
- Limite por IP generoso (ex.: 600 pedidos por minuto) contra robôs; o cache do navegador faz a maior parte do trabalho.
- **CSP da loja:** `img-src 'self' https://img.seudominio.com.br` (troca a liberação do Cloudinary).

## 7. API interna (só a loja)

### 7.1 Operações

| Método e caminho | O que faz |
|---|---|
| `POST /interno/fotos` | Envia uma foto (corpo binário, até 8 MB). Responde o `id` e os dados da seção 4 |
| `DELETE /interno/fotos/{id}` | Apaga a foto e todas as versões. Idempotente (apagar duas vezes não dá erro) |
| `GET /interno/fotos?pagina=N` | Lista as fotos guardadas: `id`, data, tamanho, SHA-256 (para o relatório de órfãs) |
| `GET /interno/uso` | Espaço usado e livre no volume, número de fotos |
| `GET /saude` | Pronto/não pronto (volume gravável) |

### 7.2 Autenticação

Defesa em camadas, porque "está numa rede privada" sozinho não basta:

1. **Rede:** a porta interna só existe na rede Docker `interna`; o Caddy não a publica e o firewall da VPS só abre 80 e 443.
2. **Assinatura em cada requisição:** a loja envia `X-Velas-Data` (hora atual) e `X-Velas-Assinatura` = HMAC-SHA256(segredo, `método + caminho + data + sha256 do corpo`).
   - O serviço recusa assinatura errada, data com mais de 5 minutos de diferença (impede reenvio de uma requisição capturada) e corpo diferente do assinado.
   - O segredo (32 bytes aleatórios) fica em variável de ambiente nos dois contêineres, nunca no repositório, e pode ser trocado sem parar o serviço (aceita o antigo e o novo por um período).
3. **Registro:** toda operação interna gera um log com `id`, operação e resultado (sem conteúdo da imagem).

## 8. Organização e gerência

- **Estrutura no disco** (o "organizado" do serviço):

  ```
  /dados/fotos/
    originais/01/93/01933f...a1.webp      ← só no servidor
    versoes/mini/01/93/01933f...a1.webp
    versoes/p/01/93/...
    versoes/m/01/93/...
    versoes/g/01/93/...
    meta/01/93/01933f...a1.json           ← largura, altura, bytes, sha256, criado em
  ```

  As duas primeiras subpastas vêm do próprio `id`. Assim nenhuma pasta passa de alguns milhares de arquivos, o que mantém o sistema de arquivos rápido.
- **Biblioteca de fotos no painel** (`/admin/fotos`): todas as fotos, em qual vela estão, espaço usado.
- **Órfãs:** a loja compara a lista do serviço com as fotos do banco. Foto sem vela há mais de 24 h aparece como órfã, e o admin pode apagar uma ou todas. Nunca apaga sozinho.
- **Limites:** 10 fotos por vela (já existe no código) e alerta no painel quando o volume passar de 80% do espaço.

## 9. Segurança (resumo)

| Ameaça | Controle |
|---|---|
| Arquivo malicioso disfarçado de foto (script, HTML, SVG, poliglota) | Tipo pelos bytes, só JPEG/PNG/WebP de entrada, **regravação completa** em WebP, `Content-Type` fixo, `nosniff`, CSP `sandbox`, subdomínio separado |
| Falha no decodificador de imagem | Verificação prévia na loja e no serviço; limite de pixels antes de decodificar; serviço isolado: usuário sem privilégios, sistema de arquivos só leitura (menos o volume), sem acesso ao banco nem à internet, limite de memória e CPU no contêiner; biblioteca de imagem atualizada pelo Dependabot |
| "Bomba" de descompressão (arquivo pequeno que vira imagem gigante) | Dimensões lidas do cabeçalho e recusadas acima de 40 megapixels **antes** de decodificar |
| Vazamento da localização (GPS) e de dados da câmera | Metadados removidos na loja **e** regravação no serviço; o original publicado não existe, só versões regravadas |
| Acesso às operações de envio e exclusão | Porta interna fora da internet + HMAC com prazo de 5 minutos + log |
| Caminho malicioso (`../../etc/passwd`) | `id` e `versao` validados por padrão fixo antes de montar o caminho; nenhum nome vindo do usuário chega ao disco |
| Derrubar o servidor (DoS) | Versões fixas (sem processamento na hora), limite por IP, limite de tamanho no Caddy e no Kestrel, uma foto processada por vez |
| Disco cheio | Limite por vela, alerta em 80%, `/saude` falha quando não há espaço e a loja mostra o erro no painel |
| Perda das fotos | Volume persistente + backup diário fora da VPS (seção 10) |

## 10. Operação na VPS (Locaweb)

- **`docker-compose.prod.yml`** com quatro serviços: `caddy`, `loja`, `imagens`, `postgres`, e as redes `publica` e `interna`.
- **Volumes nomeados** `fotos` e `postgres`: sobrevivem a qualquer deploy ou recriação de contêiner.
- **Backup diário** com [restic](https://restic.net) (criptografado, só guarda o que mudou):
  - o quê: volume `fotos` (sem a pasta `versoes`, que é regerada) e o dump do PostgreSQL;
  - para onde: por enquanto `/backup/velas` na própria VPS (seção 13, decisão 2), trocável pela variável `RESTIC_REPOSITORY`;
  - retenção: 7 diários, 4 semanais, 6 mensais;
  - **teste de restauração** mensal: sem isso, o backup não está comprovado.
- **Monitoramento mínimo:** `/saude` checado pelo Docker e pelo Caddy; alerta de disco.
- Requisitos estimados: o serviço usa cerca de 100 MB de RAM parado e até ~300 MB enquanto processa uma foto grande. 1.000 fotos ocupam por volta de 0,5 a 1 GB com todas as versões.

## 11. Tecnologia

| Item | Escolha | Por quê |
|---|---|---|
| Linguagem | C# / .NET 10, mesma solução | Reaproveita o validador que já existe; mesma cadeia de build, testes e CodeQL |
| Biblioteca de imagem | **SkiaSharp** (MIT, mantida pela Microsoft/.NET Foundation) com `NativeAssets.Linux.NoDependencies` | Licença livre sem condições; roda na imagem Docker mínima (*chiseled*) sem instalar pacotes. ImageSharp foi descartada pela licença (paga acima de US$ 1 milhão de faturamento); libvips/ImageMagick trazem muito mais código nativo |
| Imagem Docker | `aspnet:10.0-noble-chiseled`, usuário sem privilégios, `read_only: true` | Mesmo padrão da loja |
| Testes | Unidade (validação, nomes, assinatura HMAC) + integração (envio real, arquivos maliciosos, exclusão, cabeçalhos, assinatura vencida) | Mesmo padrão dos PRs anteriores |

## 12. O que muda no que já existe

- O código da loja que validava e limpava fotos **continua** (primeira barreira).
- O envio ao Cloudinary (feito no branch de fotos, ainda não aprovado) é **trocado** por um cliente da API interna. Nenhuma conta externa.
- O campo `url` da foto no banco passa a guardar só o `id`; a loja monta as URLs das versões.
- `visao-e-arquitetura.md` e `seguranca.md` são atualizados.

## 13. Entrega em PRs

1. **Serviço de imagens:** projeto `Velas.Imagens`, API interna e pública, testes, Dockerfile, CI.
2. **Fotos no painel:** a loja usa o serviço (o branch de fotos atual, adaptado) + biblioteca de fotos e órfãs.
3. **Implantação:** `docker-compose.prod.yml`, Caddy, backup com restic e roteiro de instalação na VPS.

### Decisões tomadas (15/12/2026)

1. **Domínio:** ainda não existe. O endereço das fotos fica **configurável** (`Imagens__EnderecoPublico`); em desenvolvimento, `img.localhost`. Enquanto não houver domínio, a VPS pode servir as fotos pelo IP em `/img` no mesmo Caddy, e a troca para o subdomínio é só configuração.
2. **Backup:** numa **pasta específica da própria VPS** (`/backup/velas`, fora dos volumes Docker), com restic. O destino fica numa variável (`RESTIC_REPOSITORY`): trocar para outro computador, Locaweb ou B2 depois não muda nada no código.
   - **Limite conhecido:** backup na mesma máquina protege contra foto apagada por engano, deploy errado e arquivo corrompido, mas **não** contra perder a VPS inteira (falha do provedor, conta invadida, disco perdido). Recomendação: assim que possível, uma segunda cópia fora dela (até um HD seu via SFTP resolve).
3. **Original:** **guardado** (até 2400 px, só no servidor).
