import { Type, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';

import { SEM_CLIENTE_FINAL, empresasDoClienteFinal } from '../../core/bpo.service';
import { bpoDeTeste, provideBpoDeTeste } from '../../core/bpo-de-teste';
import { erpDeTeste } from '../../core/erp-de-teste';
import { parametrosDasContas } from '../../core/filtro-contas';
import { parametrosDasNotas } from '../../core/filtro-notas';
import { ClienteFinal, Empresa } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { SessaoService } from '../../core/sessao.service';
import { ContasPagarComponent } from '../../pages/contas-pagar/contas-pagar.component';
import { ContasReceberComponent } from '../../pages/contas-receber/contas-receber.component';
import { NotasRecebidasComponent } from '../../pages/notas-recebidas/notas-recebidas.component';

const CLIENTES_FINAIS = [
  { id: 10, nome: 'Auto Peças Alfa', ativo: true },
  { id: 11, nome: 'Mercado Beta', ativo: true }
] as ClienteFinal[];

const EMPRESAS = [
  { id: 1, nome: 'Alfa Matriz', clienteFinalId: 10 },
  { id: 2, nome: 'Alfa Filial', clienteFinalId: 10 },
  { id: 3, nome: 'Beta Centro', clienteFinalId: 11 },
  { id: 4, nome: 'Loja sem dono', clienteFinalId: null }
] as Empresa[];

const VAZIA = { itens: [], total: 0, pagina: 1, tamanhoPagina: 25, valorTotal: 0, sincronizadaEm: null, diasPassados: 30, diasFuturos: 90 };

function api() {
  return {
    obterContasPagar: vi.fn((_: unknown) => of(VAZIA)),
    obterContasReceber: vi.fn((_: unknown) => of(VAZIA)),
    obterNotas: vi.fn((_: unknown) => of({ itens: [], total: 0, pagina: 1, tamanhoPagina: 25 })),
    exportarContasFiltradas: vi.fn(),
    exportarContasReceber: vi.fn(),
    exportarNotas: vi.fn(),
    listarEmpresas: vi.fn(() => of(EMPRESAS))
  };
}

async function montar<T>(componente: Type<T>, ativo: boolean) {
  localStorage.clear();
  const bpo = bpoDeTeste(ativo, ativo ? CLIENTES_FINAIS : []);
  const servico = api();
  TestBed.configureTestingModule({
    imports: [componente],
    providers: [erpDeTeste(), provideRouter([]), provideBpoDeTeste(bpo),
      { provide: PrevisioService, useValue: servico },
      { provide: SessaoService, useValue: { clienteId: signal(5), ehAdmin: signal(false), somenteConsulta: signal(false), soCarteira: signal(false) } },
      { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({}) } } }
    ]
  });
  const fixture = TestBed.createComponent(componente);
  fixture.autoDetectChanges();
  await fixture.whenStable();
  return { fixture, bpo, api: servico, tela: fixture.nativeElement as HTMLElement };
}

function opcoesDeEmpresa(tela: HTMLElement): string[] {
  const select = tela.querySelector('select[name="empresa"]') as HTMLSelectElement;
  return Array.from(select.options).map(opcao => opcao.textContent!.trim());
}

describe('Filtro de cliente final do BPO nas listas', () => {
  it('empresas do cliente final: todas, só as dele, ou as ainda sem dono', () => {
    expect(empresasDoClienteFinal(EMPRESAS, null).length).toBe(4);
    expect(empresasDoClienteFinal(EMPRESAS, 10).map(e => e.id)).toEqual([1, 2]);
    expect(empresasDoClienteFinal(EMPRESAS, SEM_CLIENTE_FINAL).map(e => e.id)).toEqual([4]);
  });

  it('os parâmetros levam o cliente final só quando escolhido (0 = sem cliente final)', () => {
    expect(parametrosDasContas({ clienteFinalId: null }).has('clienteFinalId')).toBe(false);
    expect(parametrosDasContas({ clienteFinalId: 10 }).get('clienteFinalId')).toBe('10');
    expect(parametrosDasContas({ clienteFinalId: 0 }).get('clienteFinalId')).toBe('0');
    expect(parametrosDasNotas({}).has('clienteFinalId')).toBe(false);
    expect(parametrosDasNotas({ clienteFinalId: 11 }).get('clienteFinalId')).toBe('11');
  });

  const telas: [string, Type<unknown>, 'obterContasPagar' | 'obterContasReceber' | 'obterNotas'][] = [
    ['Contas a pagar', ContasPagarComponent, 'obterContasPagar'],
    ['Contas a receber', ContasReceberComponent, 'obterContasReceber'],
    ['Notas recebidas', NotasRecebidasComponent, 'obterNotas']
  ];

  for (const [nome, componente, chamada] of telas) {
    it(`${nome}: o BPO escolhe o cliente final, a lista recarrega na página 1 e a empresa de outro cliente sai do filtro`, async () => {
      const { fixture, bpo, api: servico, tela } = await montar(componente, true);
      expect(tela.querySelector('#pv-cliente-final')).not.toBeNull();
      expect((servico[chamada].mock.calls[0][0] as { clienteFinalId: number | null }).clienteFinalId).toBeNull();

      const instancia = fixture.componentInstance as { empresaId: { set(v: number | null): void; (): number | null } };
      instancia.empresaId.set(3);
      bpo.escolher(10);
      await fixture.whenStable();

      const ultima = servico[chamada].mock.calls.at(-1)![0] as { clienteFinalId: number | null; pagina: number; empresaId: number | null };
      expect(ultima.clienteFinalId).toBe(10);
      expect(ultima.pagina).toBe(1);
      expect(ultima.empresaId).toBeNull();
      expect(opcoesDeEmpresa(tela)).toEqual(['Todas', 'Alfa Matriz', 'Alfa Filial']);
    });

    it(`${nome}: rede comum não vê o seletor nem manda cliente final`, async () => {
      const { api: servico, tela } = await montar(componente, false);
      expect(tela.querySelector('#pv-cliente-final')).toBeNull();
      expect((servico[chamada].mock.calls[0][0] as { clienteFinalId: number | null }).clienteFinalId).toBeNull();
      expect(opcoesDeEmpresa(tela).length).toBe(5);
    });
  }
});
