import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { SecaoEntradaNotasComponent, exemploEnderecoRede } from './secao-entrada-notas.component';
import { CaixaPrevisioConfiguracao } from '../../core/previsio.models';

const DO_SERVIDOR: CaixaPrevisioConfiguracao = {
  endereco: 'softio.consultoria@gmail.com',
  host: 'imap.gmail.com',
  porta: 993,
  ssl: true,
  usuario: 'softio.consultoria@gmail.com',
  senhaInformada: true,
  configurada: true,
  leImap: true,
  tokenEntradaInformado: false,
  ultimaEntradaEm: null,
  origem: 'Servidor',
  alteradaEm: null
};

const SO_WORKER: CaixaPrevisioConfiguracao = {
  endereco: 'notas@previsio.softioconsultoria.com.br',
  host: '',
  porta: 993,
  ssl: true,
  usuario: '',
  senhaInformada: false,
  configurada: true,
  leImap: false,
  tokenEntradaInformado: true,
  ultimaEntradaEm: '2026-12-16T13:00:00Z',
  origem: 'Tela',
  alteradaEm: '2026-12-16T12:00:00Z'
};

describe('SecaoEntradaNotasComponent', () => {
  async function abrir(caixa: CaixaPrevisioConfiguracao) {
    TestBed.configureTestingModule({
      imports: [SecaoEntradaNotasComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])]
    });
    const fixture = TestBed.createComponent(SecaoEntradaNotasComponent);
    fixture.autoDetectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.method === 'GET' && r.url.endsWith('/configuracoes-saas/caixa-previsio')).flush(caixa);
    await fixture.whenStable();
    const tela = fixture.nativeElement as HTMLElement;
    const digitar = async (seletor: string, valor: string) => {
      const campo = tela.querySelector(seletor) as HTMLInputElement;
      campo.value = valor;
      campo.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    return { fixture, http, tela, digitar };
  }

  it('mostra que vale a configuração do servidor e o endereço de cada rede, sem a senha', async () => {
    const { tela } = await abrir(DO_SERVIDOR);

    expect(tela.textContent).toContain('Valendo a configuração do servidor');
    expect(tela.textContent).toContain('softio.consultoria+código@gmail.com');
    expect((tela.querySelector('#caixa-endereco') as HTMLInputElement).value).toBe('softio.consultoria@gmail.com');
    // Usuário igual ao endereço: o campo do usuário fica escondido
    expect(tela.querySelector('#caixa-usuario')).toBeNull();
    const senha = tela.querySelector('#caixa-senha') as HTMLInputElement;
    expect(senha.value).toBe('');
    expect(senha.placeholder).toContain('mantém a gravada');
  });

  it('salva com o usuário igual ao endereço e sem mandar a senha em branco', async () => {
    const { http, tela, digitar } = await abrir(DO_SERVIDOR);
    await digitar('#caixa-porta', '993');

    (tela.querySelector('form button[type=submit]') as HTMLButtonElement).click();

    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/caixa-previsio'));
    expect(salvar.request.body).toEqual({
      endereco: 'softio.consultoria@gmail.com',
      host: 'imap.gmail.com',
      porta: 993,
      ssl: true,
      usuario: 'softio.consultoria@gmail.com'
    });
    salvar.flush({ ...DO_SERVIDOR, origem: 'Tela', alteradaEm: '2026-12-15T20:00:00Z' });
    await new Promise(r => setTimeout(r));
    expect(tela.textContent).toContain('Caixa do Previsio salva.');
    expect(tela.textContent).not.toContain('Valendo a configuração do servidor');
  });

  it('trocar de conta avisa que precisa da senha e testa com os dados digitados', async () => {
    const { http, tela, digitar } = await abrir({ ...DO_SERVIDOR, origem: 'Tela', alteradaEm: '2026-12-15T20:00:00Z' });
    await digitar('#caixa-endereco', 'teste.previsio@gmail.com');
    await digitar('#caixa-senha', 'abcd efgh ijkl mnop');

    expect(tela.textContent).toContain('informe a senha');
    expect(tela.textContent).toContain('muda o endereço de encaminhamento de todas as redes');

    const botaoTestar = Array.from(tela.querySelectorAll('button')).find(b => b.textContent!.includes('Testar conexão'))!;
    botaoTestar.click();
    const testar = http.expectOne(r => r.method === 'POST' && r.url.endsWith('/configuracoes-saas/caixa-previsio/testar'));
    expect(testar.request.body).toEqual({
      endereco: 'teste.previsio@gmail.com',
      host: 'imap.gmail.com',
      porta: 993,
      ssl: true,
      usuario: 'teste.previsio@gmail.com',
      senha: 'abcd efgh ijkl mnop'
    });
    testar.flush({ conectou: true, mensagem: 'Conectado. O Previsio conseguiu entrar na caixa teste.previsio@gmail.com.' });
    await new Promise(r => setTimeout(r));
    expect(tela.textContent).toContain('Conectado.');
  });

  it('desligar pede confirmação e manda tudo vazio', async () => {
    const { http, tela } = await abrir({ ...DO_SERVIDOR, origem: 'Tela', alteradaEm: '2026-12-15T20:00:00Z' });
    const botao = (texto: string) => Array.from(tela.querySelectorAll('button')).find(b => b.textContent!.includes(texto))!;

    botao('Desligar a caixa').click();
    await new Promise(r => setTimeout(r));
    http.expectNone(r => r.method === 'PUT');
    botao('Confirmar: desligar a caixa').click();

    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/caixa-previsio'));
    expect(salvar.request.body).toEqual({ endereco: '', host: '', porta: 993, ssl: true, usuario: '' });
    salvar.flush({
      endereco: '', host: '', porta: 993, ssl: true, usuario: '', senhaInformada: false, configurada: false,
      origem: 'Tela', alteradaEm: '2026-12-15T20:05:00Z'
    });
    await new Promise(r => setTimeout(r));
    expect(tela.textContent).toContain('Caixa do Previsio desligada.');
    expect(tela.textContent).toContain('Desligada');
  });

  it('gera o token do Worker e salva só com o endereço, sem leitura IMAP', async () => {
    const { http, tela, digitar } = await abrir({ ...SO_WORKER, tokenEntradaInformado: false, configurada: false, origem: 'Nenhuma' });
    await digitar('#caixa-endereco', 'notas@previsio.softioconsultoria.com.br');
    const botao = (texto: string) => Array.from(tela.querySelectorAll('button')).find(b => b.textContent!.includes(texto))!;

    botao('Gerar token').click();
    await new Promise(r => setTimeout(r));
    const token = (tela.querySelector('#caixa-token') as HTMLInputElement).value;
    expect(token).toMatch(/^[0-9a-f]{48}$/);
    expect(tela.textContent).toContain('Copie o token para o secret do Worker antes de salvar');
    // A URL que vai no PREVISIO_URL do Worker, sem o caminho da API
    expect(tela.textContent).not.toContain('/api/caixa-previsio/entrada');

    (tela.querySelector('form button[type=submit]') as HTMLButtonElement).click();
    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/caixa-previsio'));
    // Servidor em branco: o usuário "igual ao endereço" não vai, senão a API pediria o servidor IMAP
    expect(salvar.request.body).toEqual({
      endereco: 'notas@previsio.softioconsultoria.com.br',
      host: '',
      porta: 993,
      ssl: true,
      usuario: '',
      tokenEntrada: token
    });
    salvar.flush({ ...SO_WORKER, ultimaEntradaEm: null });
    await new Promise(r => setTimeout(r));
    expect((tela.querySelector('#caixa-token') as HTMLInputElement).value).toBe('');
    expect((tela.querySelector('#caixa-token') as HTMLInputElement).placeholder).toContain('mantém o gravado');
    expect(tela.textContent).toContain('Token gravado');
    expect(tela.textContent).toContain('Nenhum e-mail entregue pelo Worker ainda.');
  });

  it('com o token gravado mostra a última entrega e salvar não manda o token de novo', async () => {
    const { http, tela } = await abrir(SO_WORKER);

    expect(tela.textContent).toContain('Último e-mail entregue pelo Worker em 16/12/2026');
    // Só com o Worker não há o que remover: para parar, desliga a caixa
    expect(tela.textContent).not.toContain('Remover o token do Worker');

    (tela.querySelector('form button[type=submit]') as HTMLButtonElement).click();
    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/caixa-previsio'));
    expect(salvar.request.body.tokenEntrada).toBeUndefined();
    expect(salvar.request.body.usuario).toBe('');
  });

  it('remover o token pede confirmação e manda a caixa gravada, não o que foi digitado', async () => {
    const { http, tela, digitar } = await abrir({ ...DO_SERVIDOR, tokenEntradaInformado: true, origem: 'Tela' });
    await digitar('#caixa-host', 'outro.servidor.com.br');
    const botao = (texto: string) => Array.from(tela.querySelectorAll('button')).find(b => b.textContent!.includes(texto))!;

    botao('Remover o token do Worker').click();
    await new Promise(r => setTimeout(r));
    http.expectNone(r => r.method === 'PUT');
    botao('Confirmar: remover o token').click();

    const salvar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/configuracoes-saas/caixa-previsio'));
    expect(salvar.request.body).toEqual({
      endereco: 'softio.consultoria@gmail.com',
      host: 'imap.gmail.com',
      porta: 993,
      ssl: true,
      usuario: 'softio.consultoria@gmail.com',
      removerTokenEntrada: true
    });
    salvar.flush({ ...DO_SERVIDOR, origem: 'Tela' });
    await new Promise(r => setTimeout(r));
    expect(tela.textContent).toContain('Token do Email Worker removido.');
    expect(tela.textContent).toContain('Sem token');
  });

  it('monta o exemplo do endereço da rede só com um endereço completo', () => {
    expect(exemploEnderecoRede(' Notas@Previsio.com.br ')).toBe('notas+código@previsio.com.br');
    expect(exemploEnderecoRede('notas')).toBeNull();
    expect(exemploEnderecoRede('@previsio.com.br')).toBeNull();
    expect(exemploEnderecoRede('notas@')).toBeNull();
  });
});
