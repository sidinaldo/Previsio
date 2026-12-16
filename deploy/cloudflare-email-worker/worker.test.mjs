// Testes do Email Worker sem o Cloudflare: node --test deploy/cloudflare-email-worker/worker.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';

import worker, { ehConfirmacaoDeEncaminhamento, urlEntrada } from './worker.mjs';

const ENV = {
  PREVISIO_URL: 'https://previsio.exemplo.com.br/',
  PREVISIO_TOKEN: 'token-de-teste',
  CAIXA_RESERVA: 'reserva@gmail.com'
};

function mensagem({ from = 'nf@alfa.com.br', to = 'notas+aaaaaaaaaa@previsio.exemplo.com.br', cabecalhoFrom = from } = {}) {
  const encaminhados = [];
  return {
    from,
    to,
    headers: new Headers({ from: cabecalhoFrom }),
    raw: new Blob(['From: ' + cabecalhoFrom + '\r\nSubject: NF-e\r\n\r\ncorpo']).stream(),
    encaminhados,
    async forward(para, cabecalhos) {
      encaminhados.push({ para, cabecalhos });
    }
  };
}

function trocarFetch(responder) {
  const chamadas = [];
  globalThis.fetch = async (url, opcoes) => {
    chamadas.push({ url, opcoes });
    return responder(url, opcoes);
  };
  return chamadas;
}

test('entrega o e-mail bruto na API com o token e o destinatário do envelope', async () => {
  const chamadas = trocarFetch(() => Response.json({ resultado: 'lido' }));
  const m = mensagem();

  await worker.email(m, ENV);

  assert.equal(chamadas.length, 1);
  assert.equal(chamadas[0].url, 'https://previsio.exemplo.com.br/api/caixa-previsio/entrada');
  assert.equal(chamadas[0].opcoes.method, 'POST');
  assert.equal(chamadas[0].opcoes.headers['X-Previsio-Token'], 'token-de-teste');
  assert.equal(chamadas[0].opcoes.headers['X-Previsio-Destinatario'], 'notas+aaaaaaaaaa@previsio.exemplo.com.br');
  assert.equal(chamadas[0].opcoes.headers['Content-Type'], 'message/rfc822');
  assert.match(new TextDecoder().decode(chamadas[0].opcoes.body), /Subject: NF-e/);
  assert.equal(m.encaminhados.length, 0);
});

test('API recusando vai para a reserva com o endereço original e o motivo', async () => {
  trocarFetch(() => new Response('', { status: 401 }));
  const m = mensagem();

  await worker.email(m, ENV);

  assert.equal(m.encaminhados.length, 1);
  assert.equal(m.encaminhados[0].para, 'reserva@gmail.com');
  assert.equal(m.encaminhados[0].cabecalhos.get('X-Original-To'), 'notas+aaaaaaaaaa@previsio.exemplo.com.br');
  assert.equal(m.encaminhados[0].cabecalhos.get('X-Previsio-Motivo'), 'HTTP 401');
});

test('API fora do ar vai para a reserva', async () => {
  trocarFetch(() => { throw new TypeError('fetch failed'); });
  const m = mensagem();

  await worker.email(m, ENV);

  assert.equal(m.encaminhados.length, 1);
  assert.equal(m.encaminhados[0].cabecalhos.get('X-Previsio-Motivo'), 'fetch failed');
});

test('sem reserva, a falha sobe para o Cloudflare responder erro temporário', async () => {
  trocarFetch(() => new Response('', { status: 503 }));
  const m = mensagem();

  await assert.rejects(worker.email(m, { ...ENV, CAIXA_RESERVA: '' }), /HTTP 503/);
  assert.equal(m.encaminhados.length, 0);
});

test('confirmação de encaminhamento do Gmail vai para a reserva, não para a API', async () => {
  const chamadas = trocarFetch(() => Response.json({ resultado: 'lido' }));
  const m = mensagem({ from: 'bounce@google.com', cabecalhoFrom: 'Equipe do Gmail <forwarding-noreply@google.com>' });

  await worker.email(m, ENV);

  assert.equal(chamadas.length, 0);
  assert.equal(m.encaminhados.length, 1);
  assert.equal(m.encaminhados[0].cabecalhos.get('X-Previsio-Motivo'), 'confirmacao-de-encaminhamento');
});

test('reconhece a confirmação pelo envelope ou pelo cabeçalho', () => {
  assert.equal(ehConfirmacaoDeEncaminhamento(mensagem({ from: 'forwarding-noreply@google.com' })), true);
  assert.equal(ehConfirmacaoDeEncaminhamento(mensagem({ from: 'nf@alfa.com.br' })), false);
});

test('PREVISIO_URL vazia é erro de configuração', () => {
  assert.throws(() => urlEntrada({}), /PREVISIO_URL/);
  assert.equal(urlEntrada({ PREVISIO_URL: ' https://a.com.br// ' }), 'https://a.com.br/api/caixa-previsio/entrada');
});
