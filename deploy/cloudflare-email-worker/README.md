# Email Worker da caixa do Previsio

O Cloudflare recebe os e-mails mandados para `notas+<código>@previsio.softioconsultoria.com.br` e este
Worker os entrega direto na API do Previsio (`POST /api/caixa-previsio/entrada`), sem Gmail e sem IMAP no
caminho principal. O código da rede vem do **destinatário do envelope**, que o Worker sempre recebe, mesmo
quando o cliente encaminha por regra do Outlook ou de outro provedor.

```
cliente encaminha ──► Cloudflare Email Routing ──► Worker ──► API do Previsio ──► nota na rede do código
                                                     │
                                                     └─ API não aceitou ──► caixa reserva (Gmail)
                                                                            └─ lida por IMAP pelo Previsio
```

- **API respondeu 2xx:** pronto. `lido` virou nota; `sem-codigo` e `rede-parada` só contam na Saúde.
- **API não aceitou** (fora do ar, token errado, caixa desligada): o e-mail vai para `CAIXA_RESERVA` com
  `X-Original-To: notas+<código>@...`. Se a tela também tiver o IMAP dessa caixa, o Previsio lê de lá
  sozinho. A chave da nota evita duplicar.
- **Sem `CAIXA_RESERVA`:** o Worker devolve erro temporário e o servidor de quem mandou tenta de novo mais tarde.
- **Confirmação de encaminhamento do Gmail** (`forwarding-noreply@google.com`): vai para a reserva, não
  para a API. Alguém da Soft.IO abre a reserva e passa o código ao cliente.

## Configuração (uma vez)

### 1. Token no Previsio
Em **Administração › Configurações do SaaS › Entrada de notas**:

1. Preencha o endereço `notas@previsio.softioconsultoria.com.br`.
2. Clique em **Gerar token** e copie o token antes de salvar. Depois de salvo, ele não aparece mais.
3. Se for usar a caixa reserva por IMAP, preencha também servidor, usuário e senha de app da Gmail reserva.
4. Clique em **Salvar**.

Gere de novo e atualize o secret do Worker quando quiser trocar o token.

### 2. Email Routing no Cloudflare
No painel do Cloudflare, abra a zona `softioconsultoria.com.br` e vá em **Email › Email Routing** (no painel
novo, **Compute & AI › Email Service › Email Routing**).

1. **Settings:** adicione o subdomínio `previsio`. O Cloudflare cria os registros MX e SPF do subdomínio, e o
   site continua igual.
2. **Settings:** ligue **Subaddressing**. Sem ele, `notas+código@` não bate com a regra de `notas@`.
3. **Destination addresses:** cadastre a Gmail reserva e confirme pelo link que chega nela.

### 3. O Worker
**Pelo painel:** em **Email Routing › Email Workers**, clique em **Create**, dê o nome `previsio-caixa` e cole o
conteúdo de `worker.mjs`. Em **Settings › Variables and Secrets** do Worker, cadastre:

| Nome | Tipo | Valor |
|---|---|---|
| `PREVISIO_URL` | Text | `https://previsio.softioconsultoria.com.br` |
| `CAIXA_RESERVA` | Text | a Gmail reserva (verificada no passo 2.3) |
| `PREVISIO_TOKEN` | **Secret** | o token gerado na tela |

**Ou pela linha de comando**, nesta pasta: ajuste `CAIXA_RESERVA` no `wrangler.toml` e rode:

```
npx wrangler deploy
npx wrangler secret put PREVISIO_TOKEN
```

### 4. A regra
Em **Email Routing › Routing rules › Custom addresses**, crie `notas@previsio.softioconsultoria.com.br` com a
ação **Send to a Worker** › `previsio-caixa`.

## Conferir

1. Mande um e-mail com um XML de NF-e para `notas+<código de uma rede>@previsio.softioconsultoria.com.br`.
   O código aparece em Clientes, na Implantação e na Saúde.
2. Em **Saúde › Caixa do Previsio**, "Última entrega pelo Worker" mostra a hora, e a nota aparece na rede.
3. Os logs do Worker (**Workers › previsio-caixa › Logs**) mostram `entregue (lido)` ou o motivo da falha.

**Se aparecer `HTTP 401`**, o token do Worker não é o da tela: gere outro, salve e atualize o secret.
**Se aparecer `HTTP 403`** com uma página do Cloudflare, o WAF ou o Bot Fight Mode da zona está barrando o Worker.
Libere o caminho `/api/caixa-previsio/entrada`.

## Testes

```
node --test deploy/cloudflare-email-worker/worker.test.mjs
```
