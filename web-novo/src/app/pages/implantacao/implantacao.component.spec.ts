import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';

import { ImplantacaoComponent } from './implantacao.component';
import { Cliente, Empresa } from '../../core/previsio.models';
import { erpDeTeste } from '../../core/erp-de-teste';

const CLIENTE: Cliente = {
  id: 7, nome: 'Rede Alfa', imapHost: 'imap.gmail.com', imapPorta: 993, imapSsl: true,
  imapUsuario: 'notas@alfa.com.br', erpClientId: null, erpClientSecretCadastrado: false, erpNome: 'Bling', ativo: true
};

function empresa(id: number, conectada: boolean): Empresa {
  return {
    id: id, nome: 'Loja ' + id, cnpj: '1122233300018' + id, erpConectado: conectada, erpClientId: null,
    erpClientSecretCadastrado: false, erpNome: 'Bling', origemAplicativoErp: 'Padrao', emailProprio: false, imapHost: '',
    imapPorta: 993, imapSsl: true, imapUsuario: '', imapSenhaCadastrada: false, ultimaSincronizacaoEm: null, ativo: true
  };
}

function montar(id: string | null) {
  TestBed.configureTestingModule({
    imports: [ImplantacaoComponent],
    providers: [erpDeTeste(), 
      provideRouter([]),
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap(id === null ? {} : { id: id }) } } }
    ]
  });
  const fixture = TestBed.createComponent(ImplantacaoComponent);
  fixture.autoDetectChanges();
  return { fixture, http: TestBed.inject(HttpTestingController), tela: fixture.nativeElement as HTMLElement };
}

describe('ImplantacaoComponent', () => {
  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem('previsio.sessao', JSON.stringify({
      token: 't', expiraEm: '2099-01-01T00:00:00Z',
      usuario: { id: 1, clienteId: null, nome: 'Admin', email: 'a@b.c', perfil: 'Admin', ativo: true, ultimoAcessoEm: null }
    }));
  });

  it('cliente novo: abre na rede, com as outras etapas fechadas e o cadastro liberado sem caixa de e-mail', async () => {
    const { fixture, tela } = montar(null);
    await fixture.whenStable();

    const botoes = tela.querySelectorAll<HTMLButtonElement>('.pv-etapas__botao');
    expect(botoes.length).toBe(5);
    expect(botoes[0].disabled).toBe(false);
    expect(botoes[1].disabled).toBe(true);
    expect(tela.querySelector('.pv-card__titulo')!.textContent).toContain('1. Rede');

    // Sem IMAP: as notas chegam pela SEFAZ e pelo encaminhamento
    const cadastrar = tela.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    expect(cadastrar.textContent).toContain('Cadastrar rede e continuar');
    expect(cadastrar.disabled).toBe(false);
    expect(tela.querySelector('details summary')!.textContent).toContain('legado, opcional');
  });

  it('cliente novo com caixa própria (legado): o cadastro trava até testar a caixa', async () => {
    const { fixture, tela } = montar(null);
    await fixture.whenStable();

    const usuario = tela.querySelector<HTMLInputElement>('input[name="imapUsuario"]')!;
    usuario.value = 'notas@rede.com.br';
    usuario.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    expect(tela.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(true);
  });

  it('empresa cadastrada só com nome e CNPJ: pede o certificado A1 e deixa pular', async () => {
    const { fixture, http, tela } = montar('7');
    const semImap: Cliente = { ...CLIENTE, imapHost: '', imapUsuario: '', enderecoNotas: 'notas+k7m2q9xr2a@previsio.com.br' };
    http.expectOne(r => r.url.endsWith('/clientes/7')).flush(semImap);
    http.expectOne(r => r.url.endsWith('/clientes/7/empresas')).flush([]);
    http.expectOne(r => r.url.endsWith('/usuarios')).flush([]);
    http.expectOne(r => r.url.endsWith('/clientes/7/notas')).flush({ itens: [], total: 0, pagina: 1, tamanhoPagina: 20 });
    await fixture.whenStable();
    expect(tela.querySelector('.pv-card__titulo')!.textContent).toContain('2.');

    const preencher = (nome: string, valor: string) => {
      const campo = tela.querySelector<HTMLInputElement>('input[name="' + nome + '"]')!;
      campo.value = valor;
      campo.dispatchEvent(new Event('input'));
    };
    preencher('nome', 'Loja Centro');
    preencher('cnpj', '11.222.333/0001-81');
    await fixture.whenStable();
    tela.querySelector<HTMLButtonElement>('form button[type="submit"]')!.click();
    await fixture.whenStable();

    const criacao = http.expectOne(r => r.method === 'POST' && r.url.endsWith('/clientes/7/empresas'));
    // Sem caixa própria: a empresa vai só com nome e CNPJ
    expect(criacao.request.body).toEqual({ nome: 'Loja Centro', cnpj: '11222333000181' });
    criacao.flush({ ...empresa(1, false), nome: 'Loja Centro' });
    await fixture.whenStable();
    http.match(() => true).forEach(pedido => pedido.flush([]));
    await fixture.whenStable();

    const bloco = tela.querySelector('.pv-implantacao__certificado');
    expect(bloco?.textContent).toContain('Certificado A1 de Loja Centro');
    const pular = Array.from(bloco!.querySelectorAll('button')).find(b => b.textContent!.includes('Pular e enviar depois'))!;
    pular.click();
    await fixture.whenStable();
    expect(tela.querySelector('.pv-implantacao__certificado')).toBeNull();
    expect(tela.textContent).toContain('as notas dela chegam pelo encaminhamento');
  });

  it('retomando: vai direto para a primeira etapa que falta (Bling com uma loja desconectada)', async () => {
    const { fixture, http, tela } = montar('7');
    http.expectOne(r => r.url.endsWith('/clientes/7')).flush(CLIENTE);
    http.expectOne(r => r.url.endsWith('/clientes/7/empresas')).flush([empresa(1, true), empresa(2, false)]);
    http.expectOne(r => r.url.endsWith('/usuarios')).flush([]);
    http.expectOne(r => r.url.endsWith('/clientes/7/notas')).flush({ itens: [], total: 0, pagina: 1, tamanhoPagina: 20 });
    await fixture.whenStable();

    expect(tela.querySelector('.pv-card__titulo')!.textContent).toContain('3. Conectar o Bling');
    expect(tela.querySelector('.pv-card__descricao')!.textContent).toContain('Falta conectar 1 empresa');
    expect(tela.querySelectorAll('.pv-etapas__item--concluida').length).toBe(2);
    // Só a loja desconectada tem o botão
    expect(tela.querySelectorAll('tbody button').length).toBe(1);
  });
});
