import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of } from 'rxjs';

import { TotalEmpresa } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { SessaoService } from '../../core/sessao.service';
import { SaldoInicialComponent } from './saldo-inicial.component';

const semSaldo: TotalEmpresa = {
  empresaId: 3, nome: 'Centro', cnpj: '11222333000181', quantidadeContas: 1, valor: 12000, notasPendentes: 0,
  valorNotasPendentes: 0, proximoVencimento: null, valorProximoVencimento: 0, ultimaSincronizacaoEm: null,
  saldoInicial: null, saldoInicialData: null, saldoInicialInformado: false,
  avisoSaldoInicial: 'Saldo inicial não informado — projeção parte de zero', saldoAcumulado: -12000
};

const comSaldo: TotalEmpresa = {
  ...semSaldo, saldoInicial: 10000, saldoInicialData: '2026-12-01T00:00:00', saldoInicialInformado: true,
  avisoSaldoInicial: null, saldoAcumulado: -2000
};

describe('SaldoInicialComponent', () => {
  async function montar(empresa: TotalEmpresa, podeAlterar: boolean) {
    const api = {
      alterarSaldoInicial: vi.fn(() => of({})),
      removerSaldoInicial: vi.fn(() => of({}))
    };
    const sessao = { usuario: signal({ perfil: podeAlterar ? 'Gestor' : 'Cliente', podeAlterarSaldoInicial: podeAlterar }) };
    TestBed.configureTestingModule({
      imports: [SaldoInicialComponent],
      providers: [{ provide: PrevisioService, useValue: api }, { provide: SessaoService, useValue: sessao }]
    });
    const fixture = TestBed.createComponent(SaldoInicialComponent);
    fixture.componentRef.setInput('empresa', empresa);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, api, tela: fixture.nativeElement as HTMLElement };
  }

  it('sem saldo: mostra o aviso e o projetado a partir de zero', async () => {
    const { tela } = await montar(semSaldo, false);
    expect(tela.textContent).toContain('Saldo inicial não informado — projeção parte de zero');
    expect(tela.textContent).toContain('-R$12,000.00');
  });

  it('com saldo: mostra valor, data e o projetado já com ele', async () => {
    const { tela } = await montar(comSaldo, false);
    expect(tela.querySelector('.pv-saldo-inicial__valor')?.textContent).toContain('R$10,000.00');
    expect(tela.textContent).toContain('Saldo inicial em 01/12/2026');
    expect(tela.textContent).toContain('-R$2,000.00');
    expect(tela.textContent).not.toContain('não informado');
  });

  it('Cliente só vê: sem botão de alterar', async () => {
    const { tela } = await montar(comSaldo, false);
    expect(tela.querySelectorAll('button').length).toBe(0);
  });

  it('Gestor informa um saldo negativo com a data e a tela recarrega', async () => {
    const { fixture, api, tela } = await montar(semSaldo, true);
    const alterado = vi.fn();
    fixture.componentInstance.alterado.subscribe(alterado);

    (tela.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    const valor = tela.querySelector('#saldo-inicial-valor') as HTMLInputElement;
    valor.value = '-1500.50';
    valor.dispatchEvent(new Event('input'));
    const data = tela.querySelector('#saldo-inicial-data') as HTMLInputElement;
    data.value = '2026-12-01';
    data.dispatchEvent(new Event('input'));
    (tela.querySelector('.btn-info') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(api.alterarSaldoInicial).toHaveBeenCalledWith(3, { valor: -1500.5, data: '2026-12-01' });
    expect(alterado).toHaveBeenCalled();
    expect(tela.querySelector('.alert-success')?.textContent).toContain('salvo');
  });

  it('não manda saldo vazio', async () => {
    const { fixture, api, tela } = await montar(semSaldo, true);
    (tela.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    (tela.querySelector('.btn-info') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(api.alterarSaldoInicial).not.toHaveBeenCalled();
    expect(tela.querySelector('.alert-danger')?.textContent).toContain('Informe o saldo inicial');
  });
});
