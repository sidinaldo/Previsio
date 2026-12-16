import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { ConfiguracoesSaasComponent } from './configuracoes-saas.component';
import { CaixaPrevisioConfiguracao, ConfiguracoesSaas } from '../../core/previsio.models';

const CAIXA: CaixaPrevisioConfiguracao = {
  endereco: 'notas@previsio.softioconsultoria.com.br', host: '', porta: 993, ssl: true, usuario: '',
  senhaInformada: false, configurada: true, leImap: false, tokenEntradaInformado: true, ultimaEntradaEm: null,
  origem: 'Tela', alteradaEm: '2026-12-16T12:00:00Z'
};

function doServidor(): ConfiguracoesSaas {
  return {
    smtp: {
      origem: 'Servidor', alteradaEm: null, configurada: true,
      host: 'smtp.gmail.com', porta: 587, ssl: false, usuario: 'softio.consultoria@gmail.com', senhaInformada: true,
      remetente: 'softio.consultoria@gmail.com', nomeRemetente: 'Previsio'
    },
    asaas: {
      origem: 'Nenhuma', alteradaEm: null, configurada: false,
      baseUrl: 'https://api-sandbox.asaas.com', producao: false, apiKeyInformada: false, webhookTokenInformado: false,
      urlWebhook: 'https://previsio.softio.com.br/api/cobranca/webhook/asaas'
    },
    cobranca: {
      origem: 'Servidor', alteradaEm: null, configurada: true, diasToleranciaInadimplencia: 7, diasSomenteLeitura: 30
    },
    whatsApp: {
      origem: 'Tela', alteradaEm: '2026-12-15T20:00:00Z', configurada: true,
      baseUrl: 'http://evolution:8080', apiKeyInformada: true, instancia: 'previsio'
    }
  };
}

describe('ConfiguracoesSaasComponent', () => {
  async function abrir(configuracoes: ConfiguracoesSaas) {
    TestBed.configureTestingModule({
      imports: [ConfiguracoesSaasComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])]
    });
    const fixture = TestBed.createComponent(ConfiguracoesSaasComponent);
    fixture.autoDetectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.method === 'GET' && r.url.endsWith('/configuracoes-saas')).flush(configuracoes);
    http.expectOne(r => r.method === 'GET' && r.url.endsWith('/configuracoes-saas/caixa-previsio')).flush(CAIXA);
    await fixture.whenStable();
    const tela = fixture.nativeElement as HTMLElement;
    const campo = (seletor: string) => tela.querySelector(seletor) as HTMLInputElement;
    const digitar = async (seletor: string, valor: string) => {
      campo(seletor).value = valor;
      campo(seletor).dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    const botao = (secao: string, texto: string) =>
      Array.from(tela.querySelectorAll(`#secao-${secao} button`)).find(b => b.textContent!.includes(texto)) as HTMLButtonElement;
    const secao = (nome: string) => tela.querySelector(`#secao-${nome}`)!.textContent!;
    return { fixture, http, tela, campo, digitar, botao, secao };
  }

  it('mostra de onde vem cada seção, sem senhas nem chaves', async () => {
    const { campo, secao, tela } = await abrir(doServidor());

    // A caixa do Previsio é a primeira seção da tela (não tem mais tela própria)
    const secoes = Array.from(tela.querySelectorAll('section.pv-secao')).map(s => s.id);
    expect(secoes[0]).toBe('secao-entrada-notas');
    expect(secao('entrada-notas')).toContain('Entrada de notas');
    expect(secao('entrada-notas')).toContain('Ligada');

    expect(secao('smtp')).toContain('Valendo a configuração do servidor (Smtp__*');
    expect(secao('asaas')).toContain('Desligada');
    expect(secao('whatsapp')).toContain('Salva nesta tela em 15/12/2026');
    expect(campo('#smtp-host').value).toBe('smtp.gmail.com');
    expect(campo('#smtp-senha').value).toBe('');
    expect(campo('#smtp-senha').placeholder).toContain('mantém a gravada');
    expect(campo('#whatsapp-chave').value).toBe('');
    expect(campo('#whatsapp-chave').placeholder).toContain('mantém a gravada');
    expect(campo('#asaas-chave').placeholder).toBe('');
    expect(secao('asaas')).toContain('https://previsio.softio.com.br/api/cobranca/webhook/asaas');
    // As instruções ficam recolhidas em "Como preencher"
    const ajuda = tela.querySelector('#secao-smtp details') as HTMLDetailsElement;
    expect(ajuda.open).toBe(false);
    expect(ajuda.querySelector('summary')!.textContent).toContain('Como preencher');
    // Desligada não tem o que desligar
    expect(tela.querySelector('#secao-asaas .pv-configuracoes-saas__desligar')).toBeNull();
    expect(tela.querySelector('#secao-smtp .pv-configuracoes-saas__desligar')).not.toBeNull();
  });

  it('salva o e-mail sem mandar a senha em branco e não mexe no que foi digitado nos outros cartões', async () => {
    const { http, digitar, botao, campo, secao } = await abrir(doServidor());
    await digitar('#whatsapp-instancia', 'outra');
    await digitar('#smtp-porta', '465');
    campo('#smtp-ssl').click();

    botao('smtp', 'Salvar').click();

    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/smtp'));
    expect(salvar.request.body).toEqual({
      host: 'smtp.gmail.com',
      porta: 465,
      ssl: true,
      usuario: 'softio.consultoria@gmail.com',
      remetente: 'softio.consultoria@gmail.com',
      nomeRemetente: 'Previsio'
    });
    const salvo = doServidor();
    salvo.smtp = { ...salvo.smtp, origem: 'Tela', alteradaEm: '2026-12-15T21:00:00Z', porta: 465, ssl: true };
    salvo.whatsApp = { ...salvo.whatsApp, instancia: 'previsio' };
    salvar.flush(salvo);
    await new Promise(r => setTimeout(r));

    expect(secao('smtp')).toContain('E-mail de saída salvo.');
    expect(secao('smtp')).not.toContain('Valendo a configuração do servidor');
    expect(campo('#whatsapp-instancia').value).toBe('outra');
  });

  it('trocar o usuário do e-mail pede a senha e o teste manda os dados digitados', async () => {
    const { http, digitar, botao, campo, secao } = await abrir(doServidor());
    await digitar('#smtp-usuario', 'outra.conta@gmail.com');

    expect(secao('smtp')).toContain('informe a senha');
    expect(campo('#smtp-senha').placeholder).toBe('');

    await digitar('#smtp-senha', 'abcd efgh ijkl mnop');
    botao('smtp', 'Enviar e-mail de teste').click();
    const testar = http.expectOne(r => r.method === 'POST' && r.url.endsWith('/configuracoes-saas/smtp/testar'));
    expect(testar.request.body.usuario).toBe('outra.conta@gmail.com');
    expect(testar.request.body.senha).toBe('abcd efgh ijkl mnop');
    testar.flush({ conectou: false, mensagem: 'O servidor recusou o usuário ou a senha.' });
    await new Promise(r => setTimeout(r));
    expect(secao('smtp')).toContain('O servidor recusou o usuário ou a senha.');
  });

  it('Asaas: produção com a chave e o token gerado, e o aviso de troca de ambiente', async () => {
    const comSandbox = doServidor();
    comSandbox.asaas = {
      ...comSandbox.asaas, origem: 'Tela', alteradaEm: '2026-12-15T20:00:00Z', configurada: true,
      apiKeyInformada: true, webhookTokenInformado: true
    };
    const { http, digitar, botao, campo, secao } = await abrir(comSandbox);
    expect(campo('#asaas-chave').placeholder).toContain('mantém a gravada');

    campo('#asaas-producao').click();
    await new Promise(r => setTimeout(r));
    expect(secao('asaas')).toContain('Trocar de ambiente exige a chave do ambiente novo');
    expect(campo('#asaas-chave').placeholder).toBe('');

    await digitar('#asaas-chave', ' $aact_producao ');
    botao('asaas', 'Gerar token').click();
    await new Promise(r => setTimeout(r));
    const token = campo('#asaas-token').value;
    expect(token).toMatch(/^[0-9a-f]{48}$/);

    botao('asaas', 'Salvar').click();
    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/asaas'));
    expect(salvar.request.body).toEqual({ producao: true, apiKey: '$aact_producao', webhookToken: token });
    salvar.flush({ ...comSandbox, asaas: { ...comSandbox.asaas, producao: true, baseUrl: 'https://api.asaas.com' } });
    await new Promise(r => setTimeout(r));
    expect(campo('#asaas-chave').value).toBe('');
    expect(campo('#asaas-token').value).toBe('');
    expect(secao('asaas')).toContain('Produção');
  });

  it('desligar o WhatsApp pede confirmação', async () => {
    const { http, botao, secao } = await abrir(doServidor());

    botao('whatsapp', 'Desligar o WhatsApp').click();
    await new Promise(r => setTimeout(r));
    http.expectNone(r => r.method === 'PUT');
    botao('whatsapp', 'Confirmar: desligar o WhatsApp').click();

    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/whatsapp'));
    expect(salvar.request.body).toEqual({ baseUrl: '', instancia: '', desligar: true });
    const desligado = doServidor();
    desligado.whatsApp = { ...desligado.whatsApp, configurada: false, apiKeyInformada: false };
    salvar.flush(desligado);
    await new Promise(r => setTimeout(r));
    expect(secao('whatsapp')).toContain('WhatsApp desligado.');
    expect(secao('whatsapp')).toContain('Desligado');
  });

  it('prazos da cobrança: a recusa da API aparece no cartão', async () => {
    const { http, digitar, botao, secao } = await abrir(doServidor());
    await digitar('#cobranca-tolerancia', '90');

    botao('cobranca', 'Salvar').click();

    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/cobranca'));
    expect(salvar.request.body).toEqual({ diasToleranciaInadimplencia: 90, diasSomenteLeitura: 30 });
    salvar.flush('A tolerância da inadimplência vai de 1 a 60 dias.', { status: 400, statusText: 'Bad Request' });
    await new Promise(r => setTimeout(r));
    expect(secao('cobranca')).toContain('A tolerância da inadimplência vai de 1 a 60 dias.');
  });
});
