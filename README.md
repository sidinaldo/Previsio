# Previsio — MVP

Painel financeiro de **leitura** sobre o Bling (não é um ERP: pagar e dar baixa continuam no Bling).
Busca as notas fiscais (XML) emitidas contra cada empresa **na SEFAZ** (com o certificado A1) e lê as que o
cliente **encaminha para a caixa do Previsio**, lança cada parcela como **conta a pagar no Bling** da empresa
certa e mostra um **painel consolidado** de todas as empresas (CNPJs) da rede.
O cliente não configura IMAP nem passa senha de e-mail.

```
SEFAZ (certificado A1) ───────────┐
Encaminhamento (notas+código@...) ├─→ Leitura do XML ──→ Conta a pagar no Bling (CNPJ certo, sem duplicar)
Caixa IMAP do cliente (legado) ───┘
Bling ──→ Sincronização (30 min) ──→ Painel, relatórios e avisos
```

### O que o Previsio faz hoje

| Área | O que existe no código |
|---|---|
| Entrada das notas | Busca na SEFAZ por NSU com certificado A1 (principal); XML encaminhado para a caixa do Previsio (`notas+código@...`) ou lido da caixa IMAP da rede ou da empresa (legado), inclusive dentro de `.zip`; nota que chega só em PDF vira pendência e, com o certificado A1, o XML é buscado na SEFAZ pela chave |
| Lançamento no Bling | Uma conta a pagar por parcela, com fornecedor, categoria e forma de pagamento; antes de lançar, confere se a conta já foi lançada à mão (anti-duplicidade) |
| Sincronização | Contas a pagar (e, com o fluxo de caixa ligado, a receber) do Bling a cada 30 minutos (`Sincronizacao:IntervaloMinutos`) |
| Painel | Multi-CNPJ: o que vence nos próximos 30 dias (até 120, `?dias=`), vencidas, notas fora do Bling, peso de cada empresa e categoria, "precisa pagar × sai sozinho" |
| Relatórios | Dossiê financeiro (projeção de caixa 30/60/90 dias, saúde dos lançamentos, comparativo e ranking), DRE gerencial e realizado × previsto; PDF (impressão) e Excel |
| Avisos | Sininho; e-mail diário do que vence hoje e amanhã e das vencidas; resumo semanal por e-mail; alerta e resumo também por WhatsApp quando a Evolution API está configurada (`WhatsApp:*`) e o usuário cadastrou e autorizou o número |
| Modo BPO | Uma rede BPO cadastra clientes finais, liga cada CNPJ a um deles e cria usuários do cliente final, que só consultam as próprias empresas |
| Fila do dia (BPO) | Uma tela com o que precisa de alguém, em ordem: conexões paradas, contas vencidas, contas de hoje, notas para resolver, próximos vencimentos e certificado A1 perto de vencer. O item sai sozinho quando é resolvido; dá para adiar até 90 dias, com motivo (vale para a equipe toda e não muda os alertas). Cada operador vê só a carteira. Em Configurações: tipos, dias das contas (1 a 15, padrão 1), dias do certificado (1 a 90, padrão 30) e se é a tela inicial da equipe |
| Alertas por cliente final (BPO) | Em Configurações, o botão de ajustes de cada cliente final liga o WhatsApp de vencimentos e de resumo para ele (começa desligado) e troca hora, antecedência, dia do resumo e fluxo de caixa; vazio = o do BPO. Só recebe o usuário do cliente final que autorizou o próprio número (tela "Avisos no WhatsApp"), só com os dados dele, e respeita "Para quem vão os alertas". A equipe segue o horário do BPO |
| Carteira por operador | Em Usuários, o gestor escolhe quem da equipe do BPO vê todos os clientes finais (padrão) ou só os da carteira. O recorte é no banco (filtro global) e vale para telas, planilhas, alertas, avisos e resumo; cliente final fora de todas as carteiras aparece como "Sem operador" em Configurações |
| Contrato e cobrança | Teste grátis de 15 dias; planos com limite de CNPJs, usuários e clientes finais; assinatura e faturas pelo Asaas (desligada sem as chaves `Asaas:*`) |

### De onde vêm as notas

| Via | O que o cliente faz | Observação |
|---|---|---|
| **SEFAZ (principal)** | Envia o certificado A1 de cada empresa (ou só o da matriz) com a UF | Liga sozinha (`SefazBuscaAtiva`) ao salvar o certificado |
| **Encaminhamento** | Encaminha os e-mails com XML para `notas+<código>@...`, o endereço da rede mostrado no painel | Sem senha, host ou porta; a empresa sai do CNPJ do destinatário no XML |
| **Caixa IMAP própria (legado)** | Nada novo: quem já usa continua sem reconfigurar | Opcional; nenhuma tela nova pede |

A mesma nota pelas três vias vira uma nota só (chave de acesso única por rede); a segunda chegada conta como
"duplicada" e não muda a situação da nota.

**Limites da SEFAZ (mostrados na implantação):** a primeira busca pula o histórico e só traz notas dali em diante;
cada empresa consulta no máximo a cada 60 minutos; vale o certificado da própria empresa ou o da matriz (mesma raiz
de CNPJ), com UF válida; até 10 consultas por execução e 50 documentos por consulta; a recusa 656 (consumo indevido)
pausa a empresa por 1 hora.

## Estrutura

Camadas, da mais interna para a mais externa (nenhuma depende de uma que vem depois dela):

| Pasta | Conteúdo |
|---|---|
| `src/Previsio.Core` | Entidades e regras puras: leitura de NF-e (`LeitorNFe`), painel (`CalculadoraPainel`), chave de acesso, período de teste, conferência com o Bling. Interface `IRepositorio<T>`. Não depende de nada |
| `src/Previsio.Aplicacao` | Serviços por assunto (Notas, Empresas, LeituraEmail, Sincronizacao, Avisos...), DTOs e mapeamentos. As interfaces do que é externo (ERP, IMAP, SMTP, SEFAZ, Hangfire, criptografia) ficam em `Abstracoes`; o ERP é `Abstracoes/Erp/IErp`, com modelos neutros |
| `src/Previsio.Bling` | O Bling como ERP: `ErpBling` implementa `IErp` sobre o cliente da API v3 (OAuth, contatos, contas a pagar e a receber, categorias, formas de pagamento, limite de 3 req/s por conta). Outro ERP entra como outro projeto ao lado deste |
| `src/Previsio.Infra` | Implementações dessas interfaces: MailKit (IMAP e SMTP), SEFAZ (SOAP), Hangfire, Data Protection, hash de senha |
| `src/Previsio.Data` | EF Core + PostgreSQL: `PrevisioDbContext`, migrations e `Repositorio<T>` |
| `src/Previsio.Api` | Controllers, JWT e os jobs do Hangfire (só chamam o serviço da Aplicacao) |
| `tests/Previsio.Tests` | Todos os testes, com EF Core em memória; as pastas espelham as camadas (`Core/`, `Aplicacao/`, `Infra/`, `Data/`, `Bling/`, `Api/`) e `Apoio/` tem os dublês (Bling, IMAP, SMTP, SEFAZ, relógio) |
| `web-novo` | Painel Angular 21 (visual do Material Dashboard Pro), com login JWT |

Regra de onde pôr cada coisa: regra de negócio no serviço da `Aplicacao`; acesso ao banco só por `IRepositorio<T>`;
algo que fala com o mundo de fora vira uma interface em `Aplicacao/Abstracoes` implementada na `Infra`.

## Jobs (Hangfire)

Os 11 jobs recorrentes ficam em `Program.cs`, no horário de Brasília. Todos rodam rede por rede (cada rede no escopo dela).
Os que leem, lançam, sincronizam, buscam na SEFAZ e mandam alertas e resumo pulam as redes desativadas, com o teste grátis
encerrado ou bloqueadas pela cobrança (`PeriodoTeste.Processa`).

| Job | Frequência | O que faz |
|---|---|---|
| `leitura-email` | 10 min | Lê as caixas IMAP legadas de cada rede e depois a caixa do Previsio (encaminhamento, roteado pelo código do endereço), sempre pelo UID do IMAP (guarda o último UID lido; não depende de "lido/não lido"); extrai XMLs (inclusive em `.zip`), registra notas novas e as que chegaram só em PDF |
| `lancamento` | 10 min | Cria fornecedor (se preciso) e uma conta a pagar por parcela no Bling |
| `avisos` | 10 min (minuto 5) | Atualiza os avisos do sininho e manda o e-mail dos avisos novos |
| `sincronizacao` | 30 min (`Sincronizacao:IntervaloMinutos`) | Traz as contas a pagar do Bling (inclusive as lançadas à mão) e, com o fluxo de caixa ligado na rede, as contas a receber. Também atualiza as categorias e formas de pagamento do Bling (uma vez por dia; o botão **Sincronizar com o Bling** busca de novo na hora) e confere a categoria das contas aos poucos |
| `busca-xml-sefaz` | 5 min | Busca na SEFAZ, pela chave, o XML das notas que chegaram só em PDF |
| `busca-completa-sefaz` | 15 min | Busca na SEFAZ as NF-e emitidas contra o CNPJ de cada empresa com certificado (cada empresa respeita `BuscaSefaz:IntervaloMinutos`, padrão e mínimo 60) |
| `avisos-teste` | 1 h | E-mails do fim do teste grátis (3 dias antes e quando acaba) para a rede e para o admin |
| `alerta-vencimentos` | 1 h | E-mail do que vence hoje e amanhã e das vencidas, na hora escolhida por cada rede |
| `alerta-whatsapp` | 1 h | O mesmo alerta por WhatsApp, só na hora escolhida (job à parte do e-mail) |
| `resumo-semanal` | 1 h | Resumo semanal (e-mail e, se ligado, WhatsApp) das redes cujo dia e hora chegaram |
| `cobranca` | 1 h | Bloqueia a rede inadimplente além da tolerância (ou cancelada com o período pago encerrado) e desbloqueia a que voltou a ficar em dia |

Painel do Hangfire: `http://localhost:5080/hangfire` (abre só na própria máquina).

### Regras importantes

- **Sem duplicidade:** a chave de acesso da NF-e é única por cliente. A mesma nota em dois e-mails é lançada uma vez.
- **Retomada segura:** cada parcela guarda o id da conta criada no Bling. Se cair no meio, a próxima tentativa continua de onde parou.
- **Rastreio:** o Bling não tem campo para a chave da NF-e, então ela vai no `historico` da conta a pagar.
- **Nº do documento:** `48213` (parcela única) ou `48213/2` (segunda parcela).
- **Nota sem duplicatas no XML:** fica como pendente ("Sem vencimentos no XML") para lançamento manual.
- **E-mail diário de vencimentos:** em cada bloco (hoje, amanhã, vencidas) lista as contas, com fornecedor, loja,
  valor e, nas vencidas, os dias de atraso, até `AlertaVencimentos:MaximoContasPorBloco` (padrão 10; o resto vira
  "e mais N contas"). Cada bloco tem o link para Contas a pagar já filtrada (`?situacao=Abertas&de=&ate=` ou
  `?situacao=Vencidas`); quem não está logado entra e volta direto para a lista.
  Vai para os usuários da rede (o admin não recebe). **Enviar para mim agora** (Configurações → Avisos de vencimento,
  `POST /api/clientes/{id}/alertas-vencimento/teste`) manda o aviso de hoje só para quem clicou, admin inclusive, sem
  contar como o envio do dia; sem nada vencendo hoje, amanhã ou vencido, não envia e diz o motivo.
- **Relatórios (Dossiê financeiro):** aba **Dossiê** da tela **Relatórios** (as outras são **DRE** e **Realizado × previsto**),
  com três blocos, feita para levar a sócios ou ao banco.
  1) Projeção de caixa de 30, 60 ou 90 dias por semana (entradas × saídas em aberto, saldo acumulado a partir do saldo
  inicial das empresas que o informaram; sem ele, a partir de zero, com aviso);
  semana crítica = pico de desembolso, saídas a partir de `Relatorios:FatorSemanaCritica` × a média semanal (padrão 1,5),
  e a semana em que o saldo fica negativo. 2) Saúde dos lançamentos: contas do período com categoria (por valor, só as
  já conferidas), notas recebidas no período já lançadas e contas a pagar em dia, num índice de 0 a 100
  (`Relatorios:PesoCategorias`, `PesoNotasLancadas`, `PesoContasEmDia`; faixas `ConformidadeVerde` 90 e
  `ConformidadeAmarela` 70). 3) Comparativo do período (contas pagas e em aberto que vencem nele) por empresa e o
  ranking dos fornecedores e categorias (`Relatorios:TamanhoRanking`, padrão 10). **Exportar PDF** é a impressão do
  navegador (A4, até 2 páginas, sem menu); **Exportar Excel** baixa uma aba por bloco e as contas do período.
- **Busca completa na SEFAZ:** com o certificado A1 da empresa (ou da matriz, mesma raiz de CNPJ), o Previsio lê a
  distribuição de NF-e por NSU e pega a nota que o fornecedor não mandou por e-mail. A primeira busca pula o histórico
  (só notas de agora em diante); resumo de nota recebe a Ciência da Operação e o XML completo chega na busca seguinte,
  virando nota pelo mesmo caminho do e-mail (a chave de acesso evita duplicar). Nota cancelada pelo emitente antes de
  ir para o Bling fica "Cancelada na SEFAZ". Liga e desliga por empresa em **Empresas → Certificado digital A1 e busca
  na SEFAZ**. Sem nada novo, consultar de novo antes de 1 hora faz a SEFAZ bloquear o CNPJ por 1 hora (656).
  Teste real: `dotnet run --project tools/Previsio.SondagemSefaz -- <empresaId>` (uma consulta, só leitura).
  A **Saúde** mostra, por empresa, o certificado (próprio ou da matriz), a UF, a última busca, o último NSU e a
  situação; certificado vencido, falta de UF, certificado que não abre, recusa da SEFAZ e a pausa do 656 abrem o
  aviso "Busca na SEFAZ parada" (tipo `SefazFalhando`), que fecha sozinho quando a busca volta.
- **Caixa do Previsio (encaminhamento):** uma caixa única da Soft.IO, configurada pelo admin na seção **Entrada de notas** de
  **Administração → Configurações do SaaS** (endereço, token do Email Worker e, opcional com o Worker, servidor IMAP,
  porta, SSL, usuário e senha; chaves `CaixaPrevisio:*` da tabela `configuracoes_saas`, lidas só pela caixa e fora da
  sobreposição do appsettings; a tabela `caixa_previsio` guarda só o controle da leitura; senha e token protegidos e nunca devolvidos; "Testar conexão" entra na caixa sem
  gravar nada). Os e-mails chegam de dois jeitos, juntos ou não: o **Email Worker do Cloudflare**
  (`deploy/cloudflare-email-worker`) entrega cada e-mail bruto em `POST /api/caixa-previsio/entrada` com o token
  (`X-Previsio-Token`) e o destinatário do envelope (`X-Previsio-Destinatario`), e a **leitura IMAP** lê a caixa (com o
  Worker, é a caixa reserva, para onde vai o que a API não aceitou). `CaixaPrevisio:*` do servidor só vale enquanto essa seção
  nunca foi salva; depois vale só a tela, inclusive para desligar. Trocar o servidor ou o usuário exige a senha e
  recomeça a leitura pelos últimos 30 dias; mudar o endereço muda o de todas as redes. Cada rede ganha um código
  aleatório e o endereço `notas+<código>@<domínio>` (Clientes, Implantação e Saúde mostram). O código é lido do
  destinatário do envelope (Worker) ou dos cabeçalhos de entrega (`Delivered-To`, `X-Original-To`, `Envelope-To`,
  `X-Forwarded-To`) e depois do Para/Cc.
  E-mail sem código conhecido **não é processado** (o Previsio nunca adivinha a rede) e entra na contagem
  "sem código" da Saúde; e-mail de rede parada (teste vencido ou inadimplência) também só é contado.
  Requisito da leitura IMAP: o servidor aceitar o `+` no endereço (plus-addressing) e entregar na mesma caixa; no
  Cloudflare, ligar o Subaddressing do Email Routing.
- **Configurações do SaaS:** em **Administração → Configurações do SaaS** o admin configura a entrada de notas (a caixa do Previsio, acima), o e-mail de saída
  (`Smtp:*`), a cobrança pelo Asaas (sandbox ou produção, chave da API e token do webhook; a tela mostra o endereço do
  webhook, montado com `Front:Url`), os prazos da cobrança (`Cobranca:*`) e o WhatsApp (`WhatsApp:*`). Cada seção é
  salva sozinha na tabela `configuracoes_saas` (senhas e chaves protegidas e nunca devolvidas; em branco mantém a
  gravada) e passa a valer **na hora, por cima** do appsettings e das variáveis de ambiente, inclusive para desligar;
  seção nunca salva continua com a configuração do servidor. Testes sem gravar nada: e-mail de teste para o admin
  logado, consulta só leitura no Asaas com a chave e estado da instância na Evolution. Banco, `Jwt`, `DataProtection`,
  `AdminInicial`, `Front:Url` e o Bling continuam só no servidor.
- **Categoria da conta:** regra do cliente final para o fornecedor (só no BPO) → senão a regra geral da rede (pelo nome da
  categoria) → senão a categoria da última conta desse fornecedor no Bling → senão a padrão do cliente final (só no BPO) →
  senão a categoria padrão da rede → senão a automática (`Categorias:PadraoAutomatico`,
  padrão "Compras de Mercadorias"; vazio desliga) → senão vai sem categoria.
  Se a categoria da regra não existe no Bling da empresa, vale o próximo passo. Configurado na seção **Categorias** em
  Configurações; no BPO, a escolha "Configurar para" separa o geral do BPO de cada cliente final.
- **Forma de pagamento da conta:** regra do cliente final para o fornecedor (só no BPO) → senão a regra geral da rede (pelo nome da forma) → senão a forma da última conta
  desse fornecedor no Bling → senão o meio de pagamento do XML (`<pag><detPag><tPag>`, o de maior valor; 90 e 99 não
  contam), pela forma do Bling com o mesmo tipo (débito automático nunca é escolhido pelo XML) → senão a padrão do cliente final (só no BPO) → senão a forma padrão da
  rede → senão a automática (`FormasPagamento:PadraoAutomatico`, padrão "Boleto"; vazio desliga) → senão vai sem forma.
  Só valem formas ativas no Bling da empresa; se um passo não acha a forma lá, tenta o seguinte. Configurado na seção
  **Formas de pagamento** em Configurações. A lista de formas de cada empresa é renovada uma vez por dia (e no
  "Sincronizar com o Bling"); a forma de cada conta vem na própria lista de contas do Bling.
- **Precisa pagar × sai sozinho:** cada forma do Bling cai num grupo pelo tipo (boleto, Pix, transferência/depósito,
  cartão, dinheiro, outras). Débito automático vem do nome: contém um dos `FormasPagamento:TermosDebitoAutomatico`
  (padrão "debito automatico" e "debito em conta", sem acento). Os grupos de `FormasPagamento:GruposSaiSozinho` (padrão
  só `debito-automatico`) contam como "sai sozinho da conta"; o resto, como "precisa pagar". Aparece no card **Como as
  contas saem** do painel, no filtro e na coluna Forma de Contas a pagar (`?forma=boleto`, `sem`, `precisa-pagar`,
  `sai-sozinho`...), na planilha e no e-mail de vencimentos.
- **Categoria das contas do Bling:** a lista de contas do Bling não traz a categoria, só o detalhe de cada conta. Por isso a
  sincronização busca o detalhe aos poucos: primeiro as contas novas ou que mudaram, depois as conferidas há mais tempo,
  até `Sincronizacao:MaximoDetalhesPorExecucao` contas por empresa a cada execução (padrão 50). Conta já conferida é
  conferida de novo depois de `Sincronizacao:DiasReconferirCategoria` dias (padrão 1, de 1 a 30), para quem troca a
  categoria à mão no Bling. No painel, as que ainda não foram conferidas aparecem como "A conferir" e as que têm uma
  categoria fora da lista da empresa (falta o escopo ou a lista está desatualizada) como "Categoria não identificada".

---

## 1. Pré-requisitos

- .NET 8 SDK
- Docker (para o PostgreSQL) ou um PostgreSQL 14+
- Ferramenta do EF: `dotnet tool install --global dotnet-ef`

## 2. Banco de dados

```bash
docker compose up -d
```

Se a porta 5432 já for de um PostgreSQL instalado na máquina, use ele: crie o usuário e o banco `previsio`
e informe a conexão em `ConnectionStrings:Previsio` no `appsettings.Development.json`.

## 3. Aplicativo no Bling

1. Acesse a **Área do integrador** em https://developer.bling.com.br e cadastre um aplicativo.
2. Em **Link de redirecionamento**, informe: `http://localhost:5080/api/bling/callback`
3. Escopos usados hoje: **Contatos** e **Contas a pagar** (leitura e escrita), **Contas a receber** (leitura, para o fluxo de caixa),
   **Categorias de receitas e despesas** e **Formas de pagamento** (leitura). Nenhum outro módulo do Bling é usado pelo Previsio.
   > Mudar os escopos do aplicativo derruba a conexão de todas as empresas (o Bling revoga o token e o refresh token):
   > cada empresa precisa clicar em **Conectar Bling** de novo. Junte as mudanças de escopo numa vez só.
4. Copie o **Client ID** e o **Client Secret**.

## 4. Configuração

Crie `src/Previsio.Api/appsettings.Development.json` (fica fora do Git):

```json
{
  "Bling": {
    "ClientId": "SEU_CLIENT_ID",
    "ClientSecret": "SEU_CLIENT_SECRET",
    "RedirectUri": "http://localhost:5080/api/bling/callback"
  },
  "Jwt": { "Chave": "COLE_AQUI_UMA_CHAVE_ALEATORIA_LONGA" },
  "AdminInicial": {
    "Nome": "Seu nome",
    "Email": "voce@softioconsultoria.com.br",
    "Senha": "uma-senha-forte-provisoria"
  },
  "Front": { "Url": "http://localhost:4200/#" }
}
```

> `Jwt:Chave` assina os tokens de login: precisa ter **pelo menos 32 caracteres** e a API não sobe sem ela.
> Gere uma com `openssl rand -base64 48` (Git Bash). Trocar a chave derruba todos os logins abertos.

> `AdminInicial` cria o primeiro administrador quando o banco ainda não tem nenhum.
> Depois do primeiro login, troque a senha em `POST /api/auth/trocar-senha` e **apague** `AdminInicial:Senha` do arquivo.

> `Front:Url` termina com `/#` porque o painel usa rotas com hash: é para lá que a API devolve quem volta do OAuth do Bling.
> Para o CORS a API usa só a origem (`http://localhost:4200`).

> A pasta `chaves-dataprotection` guarda as chaves que criptografam tokens e senhas.
> **Não apague** — se ela sumir, será preciso reconectar o Bling e recadastrar a senha do IMAP, a da caixa do Previsio
> e as senhas e chaves de **Configurações do SaaS**.

> E-mail de saída (`Smtp`), Asaas, prazos da cobrança e WhatsApp podem ficar fora do arquivo: o admin configura em
> **Administração → Configurações do SaaS**. O que estiver no arquivo só vale enquanto a seção nunca foi salva na tela.

## 5. Execução

```bash
dotnet test
dotnet run --project src/Previsio.Api
```

A API aplica as migrations ao subir (a `Inicial` já está em `src/Previsio.Data/Migrations`) e abre o Swagger em `http://localhost:5080/swagger`.

## Autenticação

Todas as rotas `/api` exigem login, menos `POST /api/auth/login`, `POST /api/auth/esqueci-senha`,
`POST /api/auth/redefinir-senha`, o callback do Bling e o webhook do Asaas (que confere o próprio token).

1. `POST /api/auth/login` com `{ "email": "...", "senha": "..." }` devolve `token`, `expiraEm` e os dados do usuário.
2. Envie o token em todas as chamadas: `Authorization: Bearer {token}`. No Swagger, use o botão **Authorize**.
3. O token vale 8 horas (`Jwt:ValidadeMinutos`). Depois disso, faça login de novo.

| Perfil | Acesso |
|---|---|
| `Admin` (Soft.IO) | Tudo: todas as redes, cadastro de clientes, planos, contrato e cobrança, saúde, execução manual dos jobs |
| `Gestor` | A própria rede, e também cadastra os usuários dela, o saldo inicial das empresas e vê o plano e as faturas |
| `Cliente` | Só os dados da própria rede (painel, contas, notas, empresas, relatórios, configurações) |
| Usuário com "Só a carteira" (BPO) | O mesmo do Usuário, mas só dos clientes finais da carteira dele; não muda as configurações gerais do BPO nem cadastra empresa |
| Usuário de cliente final (BPO) | Só consulta: painel, contas, notas e relatórios das empresas do cliente final dele |

Pedido de dado de outra rede responde `403` ou `404` (o `404` não revela se o id existe). Além das checagens de cada
rota, o banco tem um filtro global por rede (`HasQueryFilter`): uma consulta só enxerga a rede do usuário logado.

- **Senhas:** guardadas com hash PBKDF2 (ASP.NET Core Identity). Mínimo de 8 caracteres.
- **Revogação na hora:** desativar o usuário ou o cliente, trocar ou redefinir a senha invalida os tokens já emitidos.
- **Tentativas de login:** 10 por minuto por IP (`Login:TentativasPorMinuto`); acima disso a API responde `429`.
  Atrás de um proxy reverso todos os acessos chegam com o IP do proxy: configure os *forwarded headers* antes de publicar.

## 6. Cadastrar o cliente piloto

**Notas:** a rede é cadastrada só com o nome e ganha o endereço de encaminhamento (`enderecoNotas`, ex.:
`notas+k7m2q9xr2a@previsio.softioconsultoria.com.br`). No Gmail do cliente, um filtro
`filename:xml OR filename:zip` encaminha as notas para esse endereço. Cada empresa recebe o certificado A1
(pedido na implantação, dá para pular e enviar depois) e a busca na SEFAZ liga sozinha.

Entre no painel com o administrador e cadastre o cliente (a rede) na tela **Clientes**. A caixa IMAP própria da
rede é **legado e opcional**: só preencha para quem já usa.
Enquanto não houver nenhum cliente, o painel mostra só o botão **Cadastrar cliente**.
Pela API:

```http
POST /api/clientes
Authorization: Bearer TOKEN_DO_ADMIN
Content-Type: application/json

{
  "nome": "Autopeças (piloto)"
}
```

Caixa IMAP legada (opcional, só para quem já usa): acrescente `imapHost`, `imapPorta`, `imapSsl`, `imapUsuario` e
`imapSenha` (servidor e e-mail juntos, ou os dois em branco).

Crie o usuário do cliente na tela **Usuários** do painel, ou pela API (use o `id` do cliente):

```http
POST /api/usuarios
Authorization: Bearer TOKEN_DO_ADMIN
Content-Type: application/json

{
  "nome": "Financeiro Autopeças",
  "email": "financeiro@autopecas.com.br",
  "senha": "senha-provisoria",
  "perfil": "Cliente",
  "clienteId": 1
}
```

Passe a senha provisória ao cliente e peça para ele trocá-la em `POST /api/auth/trocar-senha`.

Os dados do cliente (inclusive a caixa IMAP legada) podem ser corrigidos depois em **Clientes → Editar**:
senha em branco mantém a atual.

Depois, cadastre os 5 CNPJs pela tela **Empresas** do painel e clique em **Conectar Bling** em cada um
(o cliente faz login na conta Bling daquela empresa e autoriza).

## 7. Painel Angular

A pasta `web-novo` é o painel em Angular 21 com o visual do Material Dashboard Pro
(detalhes em `web-novo/README.md`). Precisa de Node 22.13 ou superior.

1. Confira a URL da API em `web-novo/src/app/core/previsio.config.ts` (padrão `http://localhost:5080/api`).
2. Rode o painel:

```bash
cd web-novo
npm install
npm start
```

3. Acesse `http://localhost:4200/#/pages/painel` e entre com o e-mail e a senha de um usuário.
   O admin escolhe na barra do topo qual cliente quer ver; o usuário de um cliente vê só o dele.

> A API só aceita chamadas do endereço configurado em `Front:Url` (padrão `http://localhost:4200/#`).
> Se o painel rodar em outra porta ou domínio, ajuste `Front:Url`, senão o navegador barra as chamadas (CORS).

## Produção (VPS da Nexora)

O Previsio roda na mesma VPS da Nexora, num projeto Docker Compose próprio em `/opt/previsio`,
com Postgres próprio. Nenhuma porta é aberta: a entrada é o Cloudflare Tunnel da Nexora, e o
contêiner `previsio-web` entra na rede `nexora_borda` para o Tunnel alcançá-lo.

```
Cloudflare ─► cloudflared (Nexora) ─► previsio-web (nginx: painel + /api) ─► previsio-api ─► previsio-db
                                                                              previsio-backup ─► R2
```

**Primeira vez**

1. `git clone https://github.com/sidinaldo/Previsio.git /opt/previsio`
2. `cp /opt/previsio/deploy/.env.example /opt/previsio/deploy/.env` e preencher
   (`openssl rand -base64 48` para senhas e chaves; guarde `BACKUP_SENHA` fora da VPS).
3. No painel da Cloudflare (Zero Trust → Tunnels → o tunnel da Nexora → Public Hostname):
   `previsio.softioconsultoria.com.br` → `HTTP` → `previsio-web:80`.
4. No app do Bling, URL de redirecionamento:
   `https://previsio.softioconsultoria.com.br/api/bling/callback`.
5. `/opt/previsio/deploy/deploy.sh`
6. Caixa do Previsio: Email Routing e Email Worker no Cloudflare, passo a passo em
   `deploy/cloudflare-email-worker/README.md`.

**Atualizar:** `cd /opt/previsio && git pull && deploy/deploy.sh`. As migrations rodam sozinhas
quando a API sobe.

**Por dentro, nunca pela internet:** `/health` e o painel do Hangfire (`/hangfire`) não passam
pelo nginx, e o Hangfire só abre de dentro do próprio contêiner da API. Para acompanhar os jobs,
use as telas Saúde e Falhas do painel ou `docker compose --env-file .env logs api`.

**Backup:** a cada 6 h (minuto 25), banco + chaves do Data Protection, cifrados, em
`R2_BUCKET_BACKUP/previsio/AAAA/MM/`. Os dois andam juntos: o banco sem as chaves deixa tokens do
Bling, senhas de IMAP e certificados A1 ilegíveis. Restauração: `deploy/backup/restore.sh`
(instruções no topo do arquivo). `deploy/verificar-backup.sh` confere que o arquivo chegou no R2.

**Primeira coisa depois do deploy: a SEFAZ.** O contêiner é Linux, e a cadeia ICP-Brasil dos
servidores da SEFAZ pode não ser reconhecida nele. Rode a sondagem de uma empresa com
certificado e veja se a conexão TLS fecha antes de ligar o job.

## Endpoints

Ids nas rotas: `{id}` do cliente (rede) ou da empresa, conforme o caminho. Sem indicação, a rota vale para o admin e para
os usuários da própria rede; "consulta" = também para o usuário de cliente final do BPO.

**Autenticação e conta**

| Método | Rota | Uso |
|---|---|---|
| POST | `/api/auth/login` | Login: devolve o token (sem login) |
| POST | `/api/auth/esqueci-senha` | Manda o link de redefinição por e-mail (sem login; resposta igual exista ou não o e-mail) |
| POST | `/api/auth/redefinir-senha` | Nova senha pelo token do link (sem login) |
| GET | `/api/auth/eu` | Dados do usuário logado |
| POST | `/api/auth/trocar-senha` | Trocar a própria senha (devolve um token novo) |
| GET/PUT | `/api/auth/whatsapp` | Número de WhatsApp do próprio usuário e o consentimento para receber alertas (consulta) |

**Clientes (redes), empresas e usuários**

| Método | Rota | Uso |
|---|---|---|
| GET/POST | `/api/clientes` | Listar / cadastrar cliente só com o nome; caixa IMAP legada opcional (só admin). Devolve `enderecoNotas` |
| GET/PUT | `/api/clientes/{id}` | Ver (consulta) / alterar, ativar, desativar e ligar o modo BPO (só admin; `imapSenha` vazia mantém a atual) |
| POST | `/api/clientes/{id}/contratar` | Marca a rede como contratada (só admin) |
| POST | `/api/clientes/{id}/prorrogar-teste` | Mais dias de teste grátis (só admin) |
| GET/POST | `/api/clientes/{id}/empresas` | Listar (consulta) / cadastrar CNPJs |
| PUT | `/api/empresas/{id}` | Nome, ativar/desativar, aplicativo próprio do Bling (o CNPJ não muda) |
| PUT/DELETE | `/api/empresas/{id}/saldo-inicial` | Saldo bancário inicial da projeção (admin e gestor) |
| POST/DELETE | `/api/empresas/{id}/certificado` | Cadastrar (`.pfx`, senha e UF) / remover o certificado A1 |
| PUT | `/api/empresas/{id}/sefaz` | Liga ou desliga a busca completa na SEFAZ da empresa |
| GET | `/api/empresas/{id}/bling/conectar` | URL de autorização do Bling |
| DELETE | `/api/empresas/{id}/bling` | Desconectar do Bling (apaga os tokens) |
| GET | `/api/bling/callback` | Retorno do OAuth (sem login) |
| GET/POST | `/api/usuarios` | Listar (`?clienteId=`) / cadastrar usuários (admin: todos; gestor: os da própria rede) |
| PUT | `/api/usuarios/{id}` | Nome, e-mail, perfil, ativar/desativar, redefinir senha, carteira do operador (`soCarteira` e `carteira`, só BPO) (admin e gestor) |
| POST | `/api/email/testar` | Testa a conexão com uma caixa IMAP, sem ler nada (só admin) |

**Modo BPO**

| Método | Rota | Uso |
|---|---|---|
| GET/POST | `/api/clientes/{id}/clientes-finais` | Listar / cadastrar clientes finais (cadastro: admin e gestor) |
| PUT | `/api/clientes/{id}/clientes-finais/{clienteFinalId}` | Nome, destino dos alertas, ativar/desativar |
| GET/PUT | `/api/clientes/{id}/clientes-finais/{clienteFinalId}/alertas` | WhatsApp, horários, antecedência e fluxo de caixa do cliente final; nulo = o do BPO (admin e gestor) |
| PUT | `/api/empresas/{id}/cliente-final` | Liga o CNPJ a um cliente final (ou tira) |
| GET | `/api/clientes/{id}/fila` | Fila do dia do BPO e os itens adiados (`?clienteFinalId=`) |
| POST | `/api/clientes/{id}/fila/adiar` | Adia itens (`chaves`, `ate`, `motivo`) |
| POST | `/api/clientes/{id}/fila/retomar` | Devolve itens adiados para a fila (`chaves`) |
| GET/PUT | `/api/clientes/{id}/fila/configuracao` | Tipos, dias e tela inicial da fila (admin e gestor) |
| GET | `/api/clientes/{id}/bpo/uso` | Clientes finais e CNPJs ativos |

**Painel, contas e notas**

| Método | Rota | Uso |
|---|---|---|
| GET | `/api/clientes/{id}/painel?dias=30` | Painel consolidado (até 120 dias; `clienteFinalId` no BPO) |
| GET | `/api/empresas/{id}/vencimentos?dias=30` | Vencimentos por dia de uma empresa |
| GET | `/api/clientes/{id}/contas-pagar` | Contas a pagar sincronizadas, com filtros (consulta) |
| GET | `/api/clientes/{id}/contas-receber` | Contas a receber sincronizadas, com filtros (consulta) |
| GET/PUT | `/api/clientes/{id}/fluxo-caixa` | Liga ou desliga o fluxo de caixa (contas a receber) da rede; no BPO, cada cliente final pode ter a própria escolha (leitura também na consulta) |
| POST/GET | `/api/clientes/{id}/sincronizacao` | "Sincronizar com o Bling" só da rede (`409` se sincronizou há menos de 2 minutos) / situação |
| GET | `/api/clientes/{id}/notas` | Todas as notas lidas, com as parcelas (`?empresaId=&situacao=&de=&ate=&pagina=&tamanho=`; `situacao` aceita o nome da situação ou `Pendentes`; 25 por página por padrão, até 100) (consulta) |
| GET | `/api/clientes/{id}/notas/pendentes` | Notas fora do Bling (consulta) |
| GET | `/api/clientes/{id}/notas/pendentes/total` | Quantas notas estão fora do Bling (consulta) |
| POST | `/api/notas/{id}/reprocessar` | Tentar lançar de novo |
| POST | `/api/notas/{id}/lancada-manualmente` | Marca a nota como lançada à mão no Bling |
| GET | `/api/clientes/{id}/notas-so-pdf` | Notas que chegaram só em PDF, sem o XML |
| GET | `/api/notas-so-pdf/{id}/pdf` | O PDF que chegou no e-mail |
| POST | `/api/notas-so-pdf/{id}/xml` | Anexar o XML da nota |
| POST | `/api/notas-so-pdf/{id}/chave` | Informar a chave de acesso (para buscar o XML na SEFAZ) |
| POST | `/api/notas-so-pdf/{id}/pedir-xml` | Responde ao remetente pedindo o XML (a resposta volta para a caixa das notas; precisa de SMTP) |
| POST | `/api/notas-so-pdf/{id}/lancada-manualmente` | Marca como lançada à mão |
| GET | `/api/clientes/{id}/falhas` | Histórico das falhas de leitura e lançamento (filtros: empresa, nota, etapa, período) |
| GET | `/api/clientes/{id}/notas/exportar` | Excel das notas (uma linha por parcela) |
| GET | `/api/clientes/{id}/contas-pagar/exportar` | Excel das contas a pagar (os filtros da tela, ou `dias` = as do painel) |
| GET | `/api/clientes/{id}/contas-receber/exportar` | Excel das contas a receber |

**Relatórios** (consulta)

| Método | Rota | Uso |
|---|---|---|
| GET | `/api/clientes/{id}/dossie?dias=30&de=&ate=` | Dossiê financeiro (projeção 30/60/90, saúde dos lançamentos e comparativo do período; sem datas, o mês atual) |
| GET | `/api/clientes/{id}/dossie/exportar` | Planilha do dossiê (uma aba por bloco e as contas do período) |
| GET | `/api/clientes/{id}/dre` e `/dre/exportar` | DRE gerencial pelo vencimento, e a planilha |
| GET | `/api/clientes/{id}/realizado-previsto` e `/realizado-previsto/exportar` | Realizado × previsto por mês, e a planilha |
| GET/PUT | `/api/clientes/{id}/realizado-previsto/limite` | Desvio que destaca a linha (alteração: admin e gestor) |

**Configurações da rede**

| Método | Rota | Uso |
|---|---|---|
| GET | `/api/clientes/{id}/categorias` | Seção Categorias: padrão, opções do Bling, regras por fornecedor e avisos |
| PUT | `/api/clientes/{id}/categorias/padrao` | Categoria padrão da rede pelo nome (`{ "categoria": "" }` tira) |
| POST/DELETE | `/api/clientes/{id}/categorias/regras[/{regraId}]` | Criar (ou trocar a categoria) / remover a regra de um fornecedor |
| GET | `/api/clientes/{id}/formas-pagamento` | Seção Formas de pagamento: padrão, formas do Bling com o grupo, regras e avisos |
| PUT | `/api/clientes/{id}/formas-pagamento/padrao` | Forma padrão da rede pelo nome (`{ "forma": "" }` volta para a automática) |
| POST/DELETE | `/api/clientes/{id}/formas-pagamento/regras[/{regraId}]` | Criar (ou trocar a forma) / remover a regra de um fornecedor |
| GET/PUT | `/api/clientes/{id}/conferencia-bling` | Conferência com o Bling antes de lançar (critério e tolerâncias) |
| GET/PUT | `/api/clientes/{id}/alertas-vencimento` | Tolerância das vencidas, e-mail diário (ligado e hora) e WhatsApp |
| POST | `/api/clientes/{id}/alertas-vencimento/teste` | Manda o aviso de hoje agora, só para quem clicou |
| POST | `/api/clientes/{id}/alertas-vencimento/whatsapp/teste` | O mesmo pelo WhatsApp de quem clicou |
| GET/PUT | `/api/clientes/{id}/resumo-semanal` | Resumo semanal da rede: ligado, dia, hora e WhatsApp |
| POST | `/api/clientes/{id}/resumo-semanal/teste` | Manda o resumo agora, só para quem clicou |

**Avisos, saúde e jobs**

| Método | Rota | Uso |
|---|---|---|
| GET | `/api/avisos` | Sininho: o que precisa de ação nas redes que o usuário enxerga |
| POST | `/api/avisos/vistos` | Zera o número de avisos novos |
| GET | `/api/saude` | Saúde das integrações de todas as redes (só admin) |
| GET | `/api/saude/emails-ignorados` | E-mails com anexo que não viraram nota (1 a 30 dias; só admin) |
| GET | `/api/saude/emails-ignorados/{id}/pdf` | O PDF do e-mail ignorado (só admin) |
| POST | `/api/saude/emails-ignorados/{id}/tratar-como-nota` | Transforma o e-mail ignorado em nota pendente (só admin) |
| POST | `/api/jobs/{leitura-email\|lancamento\|sincronizacao}/executar` | Rodar um job agora (só admin) |
| GET | `/api/jobs/{leitura-email\|lancamento\|sincronizacao}/situacao` | Se o job ainda está na fila ou rodando (só admin) |

**Planos e cobrança**

Planos de lançamento, criados pela migration `PlanosLancamento` (preço e limites podem ser mudados na tela Planos):

| Plano | Público | CNPJs | Usuários | Clientes finais | Acessos de clientes finais | Preço/mês |
|---|---|---|---|---|---|---|
| Essencial | Rede | até 3 | até 3 | — | — | R$ 149 |
| Rede | Rede | até 10 | até 10 | — | — | R$ 349 |
| Rede Plus | Rede | sem limite | sem limite | — | — | R$ 699 |
| BPO Start | BPO | até 15 | até 5 | até 5 | sem limite | R$ 299 |
| BPO Pro | BPO | até 60 | até 20 | até 20 | sem limite | R$ 790 |
| BPO Escala | BPO | sem limite | sem limite | sem limite | sem limite | R$ 1.490 |

No BPO, "Usuários" conta só a equipe; os usuários dos clientes finais contam em "Acessos de clientes finais".

Rede sem plano continua no teste grátis de 15 dias, sem limites.

| Método | Rota | Uso |
|---|---|---|
| GET/POST | `/api/planos` | Listar / cadastrar planos (só admin) |
| PUT | `/api/planos/{planoId}` | Alterar nome, preço, limites e se está à venda (só admin) |
| GET | `/api/clientes/{id}/plano` | Plano, uso dos limites, assinatura e faturas (admin e gestor) |
| PUT | `/api/clientes/{id}/plano` | Plano sem cobrança no Asaas (só admin) |
| POST/DELETE | `/api/clientes/{id}/assinatura` | Criar / cancelar a assinatura no Asaas (só admin) |
| POST | `/api/cobranca/webhook/asaas` | Webhook do Asaas (sem login; token no cabeçalho `asaas-access-token`) |

**Configurações da Soft.IO (só admin)**

| Método | Rota | Uso |
|---|---|---|
| GET/PUT | `/api/configuracoes-saas/caixa-previsio` | Entrada de notas (caixa do Previsio): endereço, token do Email Worker e servidor IMAP (senha e token entram, mas nunca saem; tudo vazio desliga) |
| POST | `/api/configuracoes-saas/caixa-previsio/testar` | Entra na caixa com os dados digitados, sem gravar |
| POST | `/api/caixa-previsio/entrada` | E-mail bruto entregue pelo Email Worker do Cloudflare (sem login; token em `X-Previsio-Token`) |
| GET | `/api/configuracoes-saas` | E-mail de saída, Asaas, prazos da cobrança e WhatsApp, com a origem de cada um (tela, servidor ou nenhuma) |
| PUT | `/api/configuracoes-saas/{smtp\|asaas\|cobranca\|whatsapp}` | Grava a seção; vale na hora. `desligar: true` apaga as chaves |
| POST | `/api/configuracoes-saas/smtp/testar` | Manda um e-mail de teste para o admin logado, sem gravar |
| POST | `/api/configuracoes-saas/{asaas\|whatsapp}/testar` | Confere a chave do Asaas / a chave e a instância da Evolution, sem gravar |

## Primeiro teste recomendado

1. Conecte **uma** empresa à sua conta Bling de teste.
2. Encaminhe para o endereço da rede (`notas+<código>@...`) um e-mail com um XML real cujo destinatário seja o CNPJ
   cadastrado, ou envie o certificado A1 da empresa e espere a busca na SEFAZ.
3. `POST /api/jobs/leitura-email/executar` e depois `POST /api/jobs/lancamento/executar`.
4. Confira no Bling: fornecedor criado e uma conta a pagar por parcela, com a chave no histórico.
5. Se der erro, a mensagem completa do Bling aparece em **Notas pendentes**.

## Próximos passos para venda

Itens **ainda não implementados**: nada nesta tabela existe no código hoje.

| Item | Situação | Por quê |
|---|---|---|
| Troca da própria senha no painel | Não implementado: hoje só pela API (`POST /api/auth/trocar-senha`); o painel tem só "Esqueci minha senha" | Autonomia do usuário |
| OAuth Gmail/Outlook | Não implementado: hoje as notas chegam pela SEFAZ, pelo encaminhamento e pelo IMAP legado | Ler a caixa do próprio cliente sem senha de app (autorização pelo Google/Microsoft), para quem não quer encaminhar |
| Leitura de PDF com IA | Não implementado: não há IA no repositório. Hoje a nota que chega só em PDF vira pendência e o XML é buscado na SEFAZ pela chave ou anexado à mão | Notas que chegam sem XML e sem certificado |

Já entregues e fora desta lista: busca de notas na SEFAZ (`BuscaCompletaSefazService`) e o resumo semanal por WhatsApp
(`ResumoSemanalService`, com a Evolution API configurada).
