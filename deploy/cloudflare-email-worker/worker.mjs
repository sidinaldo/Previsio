// Email Worker da caixa do Previsio (Cloudflare Email Routing).
//
// O Cloudflare recebe o e-mail mandado para notas+código@<domínio> e chama email(). O Worker entrega o
// e-mail bruto na API do Previsio (POST /api/caixa-previsio/entrada) com o token da tela
// Administração › Configurações do SaaS › Entrada de notas e o destinatário do envelope, onde está o código da rede.
//
// Se a API não aceitar (fora do ar, token errado, caixa desligada), o e-mail vai para a caixa reserva
// (CAIXA_RESERVA, um endereço verificado no Email Routing) com X-Original-To: notas+código@..., que a
// leitura IMAP do Previsio entende. Sem reserva, o erro sobe: o Cloudflare responde erro temporário (4xx)
// e o servidor de quem mandou tenta de novo mais tarde.
//
// Variáveis: PREVISIO_URL (ex.: https://previsio.softioconsultoria.com.br), CAIXA_RESERVA (opcional).
// Secret: PREVISIO_TOKEN (o mesmo token gravado na tela).

const CAMINHO_ENTRADA = '/api/caixa-previsio/entrada';
// Tempo para a API responder; passou disso, o e-mail vai para a reserva
const LIMITE_MS = 60000;
// Confirmação de encaminhamento do Gmail: traz o código que o cliente precisa digitar, então vai para
// uma pessoa (a reserva), não para a API
const REMETENTE_CONFIRMACAO_GMAIL = 'forwarding-noreply@google.com';

export default {
  async email(message, env) {
    if (ehConfirmacaoDeEncaminhamento(message)) {
      await guardarNaReserva(message, env, 'confirmacao-de-encaminhamento');
      return;
    }

    let motivo;
    try {
      const bruto = await new Response(message.raw).arrayBuffer();
      const resposta = await fetch(urlEntrada(env), {
        method: 'POST',
        headers: {
          'Content-Type': 'message/rfc822',
          'X-Previsio-Token': env.PREVISIO_TOKEN || '',
          'X-Previsio-Destinatario': message.to
        },
        body: bruto,
        signal: AbortSignal.timeout(LIMITE_MS)
      });
      if (resposta.ok) {
        console.log(`Previsio: ${message.to} entregue (${await resultado(resposta)})`);
        return;
      }
      motivo = `HTTP ${resposta.status}`;
    } catch (erro) {
      motivo = (erro && erro.message) || String(erro);
    }
    console.error(`Previsio: ${message.to} não entregue na API (${motivo})`);
    await guardarNaReserva(message, env, motivo);
  }
};

export function ehConfirmacaoDeEncaminhamento(message) {
  const envelope = (message.from || '').toLowerCase();
  const cabecalho = ((message.headers && message.headers.get('from')) || '').toLowerCase();
  return envelope === REMETENTE_CONFIRMACAO_GMAIL || cabecalho.includes(REMETENTE_CONFIRMACAO_GMAIL);
}

export function urlEntrada(env) {
  const base = (env.PREVISIO_URL || '').trim().replace(/\/+$/, '');
  if (base === '') {
    throw new Error('Configure a variável PREVISIO_URL do Worker');
  }
  return base + CAMINHO_ENTRADA;
}

async function guardarNaReserva(message, env, motivo) {
  const reserva = (env.CAIXA_RESERVA || '').trim();
  if (reserva === '') {
    // Erro temporário para quem mandou: o servidor dele tenta de novo mais tarde
    throw new Error(`Previsio não recebeu o e-mail (${motivo}) e não há CAIXA_RESERVA`);
  }
  // Só cabeçalhos X-* passam no forward; X-Original-To é lido pela leitura IMAP do Previsio
  const cabecalhos = new Headers();
  cabecalhos.set('X-Original-To', message.to);
  cabecalhos.set('X-Previsio-Motivo', motivo);
  await message.forward(reserva, cabecalhos);
}

async function resultado(resposta) {
  try {
    const corpo = await resposta.json();
    return corpo.resultado || 'ok';
  } catch {
    return 'ok';
  }
}
