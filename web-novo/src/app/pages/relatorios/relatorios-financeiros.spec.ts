import { HttpResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';

import { Dre, LinhaDre, RealizadoPrevisto } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { erpDeTeste } from '../../core/erp-de-teste';
import { DreComponent } from './dre/dre.component';
import { RealizadoPrevistoComponent } from './realizado-previsto/realizado-previsto.component';
import { RelatoriosComponent } from './relatorios.component';

function linha(nome: string, total: number, tipo = 'categoria'): LinhaDre {
  return { nome, tipo, total, quantidade: 1, porMes: [total] };
}

function dre(mostrarReceitas: boolean): Dre {
  const receitas = mostrarReceitas ? [linha('Recebimentos', 5000, 'recebimentos')] : [];
  const totalReceitas = linha('Total de receitas', mostrarReceitas ? 5000 : 0, 'total');
  const bloco = {
    receitas, totalReceitas,
    despesas: [linha('Mercadorias', 3000), linha('Sem categoria', 100, 'sem')],
    totalDespesas: linha('Total de despesas', 3100, 'total'),
    resultado: linha('Resultado', mostrarReceitas ? 1900 : -3100, 'total')
  };
  return {
    redeNome: 'Rede Autopeças', geradoEm: '2026-10-31T10:00:00', de: '2026-10-01', ate: '2026-10-31', meses: ['2026-10-01T00:00:00'],
    mostrarReceitas, consolidado: bloco,
    empresas: [
      { empresaId: 1, nome: 'Matriz', cnpj: '1', dre: bloco },
      { empresaId: 2, nome: 'Filial', cnpj: '2', dre: bloco }
    ]
  };
}

function realizado(): RealizadoPrevisto {
  const mes = {
    mes: null,
    saidas: [
      { nome: 'Mercadorias', tipo: 'categoria', previsto: 10000, realizado: 12000, diferenca: 2000, percentual: 20, destaque: true },
      { nome: 'Aluguel', tipo: 'categoria', previsto: 3000, realizado: 3000, diferenca: 0, percentual: 0, destaque: false }
    ],
    totalSaidas: { nome: 'Total de saídas', tipo: 'total', previsto: 13000, realizado: 15000, diferenca: 2000, percentual: 15.4, destaque: true },
    entradas: null
  };
  return {
    redeNome: 'Rede Autopeças', geradoEm: '2026-10-31T10:00:00', de: '2026-10-01', ate: '2026-10-31', limitePercentual: 10,
    mostrarEntradas: false, meses: [{ ...mes, mes: '2026-10-01T00:00:00' }], periodo: mes
  };
}

function api(comReceitas = true) {
  return {
    listarEmpresas: vi.fn(() => of([])),
    obterDre: vi.fn(() => of(dre(comReceitas))),
    exportarDre: vi.fn(() => of(new HttpResponse<Blob>({ body: new Blob() }))),
    obterRealizadoPrevisto: vi.fn(() => of(realizado())),
    exportarRealizadoPrevisto: vi.fn(() => of(new HttpResponse<Blob>({ body: new Blob() }))),
    obterDossie: vi.fn(() => of(null as any)),
    exportarDossie: vi.fn(() => of(new HttpResponse<Blob>({ body: new Blob() })))
  };
}

async function montar<T>(componente: new (...args: any[]) => T, servico: ReturnType<typeof api>) {
  TestBed.configureTestingModule({
    imports: [componente],
    providers: [erpDeTeste(), provideRouter([]), { provide: PrevisioService, useValue: servico }]
  });
  const fixture = TestBed.createComponent(componente);
  fixture.autoDetectChanges();
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Relatórios: DRE e realizado × previsto', () => {
  beforeEach(() => localStorage.clear());

  it('DRE: receitas, despesas por categoria, resultado e o resumo por empresa', async () => {
    const servico = api();
    const tela = await montar(DreComponent, servico);

    const texto = tela.querySelector('.pv-dre')!.textContent!;
    expect(texto).toContain('Receitas');
    expect(texto).toContain('Recebimentos');
    expect(texto).toContain('Mercadorias');
    expect(texto).toContain('Resultado');
    expect(tela.querySelectorAll('.pv-dre-empresas tbody tr').length).toBe(2);
    expect(servico.obterDre).toHaveBeenCalledWith(expect.stringMatching(/^\d{4}-\d{2}-01$/), expect.any(String), null, null);
  });

  it('DRE de rede sem contas a receber: só o lado das despesas, sem erro', async () => {
    const tela = await montar(DreComponent, api(false));

    const texto = tela.querySelector('.pv-dre')!.textContent!;
    expect(texto).not.toContain('Recebimentos');
    expect(tela.querySelector('.pv-dre__grupo')!.textContent).toContain('Despesas');
    expect(tela.textContent).toContain('fluxo de caixa desligado');
    expect(tela.querySelector('.alert-danger')).toBeNull();
    expect(tela.querySelector('.pv-dre-empresas thead')!.textContent).not.toContain('Receitas');
  });

  it('Realizado × previsto: +R$ 2.000 / +20% e destaque vindo da API', async () => {
    const tela = await montar(RealizadoPrevistoComponent, api());

    const linhas = tela.querySelectorAll('.pv-realizado tbody tr');
    expect(linhas[0].textContent).toContain('Mercadorias');
    expect(linhas[0].textContent).toContain('+R$2,000.00');
    expect(linhas[0].textContent).toContain('+20.0%');
    expect(linhas[0].classList.contains('pv-realizado__destaque')).toBe(true);
    expect(linhas[1].classList.contains('pv-realizado__destaque')).toBe(false);
    expect(tela.textContent).toContain('desvio acima de 10%');
    expect(tela.textContent).not.toContain('Entradas (');
  });

  it('a tela de relatórios abre no dossiê e troca para as abas novas', async () => {
    const servico = api();
    const tela = await montar(RelatoriosComponent, servico);

    const abas = Array.from(tela.querySelectorAll('.pv-abas__aba')) as HTMLButtonElement[];
    expect(abas.map(a => a.textContent!.trim())).toEqual(['Dossiê', 'DRE', 'Realizado × previsto']);
    expect(servico.obterDossie).toHaveBeenCalled();
    expect(tela.querySelector('app-dre')).toBeNull();

    abas[1].click();
    await new Promise(resolve => setTimeout(resolve));
    expect(tela.querySelector('app-dre')).not.toBeNull();
    expect(servico.obterDre).toHaveBeenCalled();

    abas[2].click();
    await new Promise(resolve => setTimeout(resolve));
    expect(tela.querySelector('app-realizado-previsto')).not.toBeNull();
    expect(servico.obterRealizadoPrevisto).toHaveBeenCalled();
  });
});
