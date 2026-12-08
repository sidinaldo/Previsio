import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { PainelComponent } from './painel.component';
import { ResumoPainel, Usuario } from '../../core/previsio.models';
import { erpDeTeste } from '../../core/erp-de-teste';

function resumoVazio(): ResumoPainel {
  return {
    inicio: '2026-11-10T00:00:00', fim: '2026-12-09T00:00:00', totalPeriodo: 0, quantidadeContas: 0,
    totalSemanaAtual: 0, notasPendentes: 0, valorNotasPendentes: 0, semanas: [], empresas: []
  };
}

function porClienteFinal(): ResumoPainel {
  const resumo = resumoVazio();
  resumo.porClienteFinal = true;
  resumo.clientesFinais = [
    { clienteFinalId: 10, nome: 'Auto Peças Alfa', ativo: true, quantidadeEmpresas: 2, totalPeriodo: 303.33, quantidadeContas: 2,
      totalSemanaAtual: 303.33, totalVencidas: 0, quantidadeVencidas: 0, notasPendentes: 1, valorNotasPendentes: 101.11, totalPrecisaPagar: 303.33 },
    { clienteFinalId: 11, nome: 'Mercado Beta', ativo: true, quantidadeEmpresas: 2, totalPeriodo: 18183.03, quantidadeContas: 2,
      totalSemanaAtual: 18183.03, totalVencidas: 8080.08, quantidadeVencidas: 1, notasPendentes: 1, valorNotasPendentes: 9999.99, totalPrecisaPagar: 18183.03 }
  ];
  return resumo;
}

function doClienteFinal(): ResumoPainel {
  const resumo = resumoVazio();
  resumo.totalPeriodo = 303.33;
  resumo.quantidadeContas = 2;
  resumo.totalSemanaAtual = 303.33;
  resumo.semanas = [{ inicio: '2026-11-10T00:00:00', fim: '2026-11-16T00:00:00', valor: 303.33 }];
  resumo.empresas = [{ empresaId: 1, nome: 'Alfa Matriz', cnpj: '11111111000101', quantidadeContas: 1, valor: 101.11 } as any];
  resumo.clienteFinalId = 10;
  resumo.clienteFinalNome = 'Auto Peças Alfa';
  return resumo;
}

function entrar(usuario: Usuario): void {
  localStorage.clear();
  localStorage.setItem('previsio.sessao', JSON.stringify({ token: 't', expiraEm: '2099-01-01T00:00:00Z', usuario: usuario }));
}

function usuario(extra: Partial<Usuario>): Usuario {
  return { id: 3, clienteId: 5, nome: 'Fulana', email: 'f@x.com', perfil: 'Gestor', ativo: true, ultimoAcessoEm: null, ...extra };
}

async function montar() {
  (globalThis as any).Chartist = { Bar: function () { return { on: () => undefined }; } };
  TestBed.configureTestingModule({
    imports: [PainelComponent],
    providers: [erpDeTeste(), provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
  });
  const fixture = TestBed.createComponent(PainelComponent);
  fixture.autoDetectChanges();
  await fixture.whenStable();
  return { fixture, tela: fixture.nativeElement as HTMLElement, http: TestBed.inject(HttpTestingController) };
}

describe('PainelComponent (modo BPO)', () => {
  it('BPO sem filtro: um card por cliente final, e "Abrir o painel" pede o painel só daquele cliente', async () => {
    entrar(usuario({ redeBpo: true }));
    const { fixture, tela, http } = await montar();
    http.expectOne(r => r.url.endsWith('/clientes/5/clientes-finais')).flush([
      { id: 10, nome: 'Auto Peças Alfa', destinoAlertas: 'Bpo', ativo: true, quantidadeEmpresas: 2, quantidadeUsuarios: 1 },
      { id: 11, nome: 'Mercado Beta', destinoAlertas: 'Bpo', ativo: true, quantidadeEmpresas: 2, quantidadeUsuarios: 1 }
    ]);
    const primeiro = http.expectOne(r => r.url.endsWith('/painel'));
    expect(primeiro.request.params.has('clienteFinalId')).toBe(false);
    primeiro.flush(porClienteFinal());
    await fixture.whenStable();

    const cards = tela.querySelectorAll('.pv-carteira__cliente');
    expect(cards.length).toBe(2);
    expect(cards[0].textContent).toContain('Auto Peças Alfa');
    expect(cards[0].textContent).toContain('2 CNPJs');
    expect(cards[0].textContent).not.toContain('Mercado Beta');
    expect(tela.querySelector('.pv-kpi')).toBeNull();
    expect(tela.querySelector('#pv-cliente-final')).not.toBeNull();

    (cards[0].querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    const filtrado = http.expectOne(r => r.url.endsWith('/painel'));
    expect(filtrado.request.params.get('clienteFinalId')).toBe('10');
    filtrado.flush(doClienteFinal());
    await fixture.whenStable();
    expect(tela.querySelector('.pv-pagina__subtitulo')!.textContent).toContain('Auto Peças Alfa');
  });

  it('usuário de cliente final: sem escolha de cliente final, sem lista de clientes finais e sem atalho de configuração', async () => {
    entrar(usuario({ perfil: 'Cliente', redeBpo: true, clienteFinalId: 10, clienteFinalNome: 'Auto Peças Alfa', somenteConsulta: true }));
    const { fixture, tela, http } = await montar();
    http.expectOne(r => r.url.endsWith('/painel')).flush(doClienteFinal());
    await fixture.whenStable();

    expect(http.match(r => r.url.includes('clientes-finais')).length).toBe(0);
    expect(tela.querySelector('#pv-cliente-final')).toBeNull();
    expect(tela.querySelector('.pv-pagina__subtitulo')!.textContent).toContain('Auto Peças Alfa');
    expect(tela.querySelector('a[href*="/pages/empresas"]')).toBeNull();
  });

  it('rede comum: nada de BPO na tela', async () => {
    entrar(usuario({ perfil: 'Cliente', redeBpo: false }));
    const { fixture, tela, http } = await montar();
    http.expectOne(r => r.url.endsWith('/painel')).flush(doClienteFinal());
    await fixture.whenStable();

    expect(http.match(r => r.url.includes('clientes-finais')).length).toBe(0);
    expect(tela.querySelector('#pv-cliente-final')).toBeNull();
    expect(tela.querySelector('.pv-carteira')).toBeNull();
    expect(tela.querySelector('a[href*="/pages/empresas"]')).not.toBeNull();
  });
});
