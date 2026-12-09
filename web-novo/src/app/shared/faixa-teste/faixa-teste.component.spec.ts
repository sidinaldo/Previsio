import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';

import { ClientesService } from '../../core/clientes.service';
import { Cliente, seloContrato } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { SessaoService } from '../../core/sessao.service';
import { FaixaTesteComponent } from './faixa-teste.component';
import { erpDeTeste } from '../../core/erp-de-teste';

function rede(parcial: Partial<Cliente>): Cliente {
  return {
    id: 7, nome: 'Rede Auto Center', imapHost: '', imapPorta: 993, imapSsl: true, imapUsuario: '',
    erpClientId: null, erpClientSecretCadastrado: false, erpNome: 'Bling', ativo: true, contrato: 'Contratado', ...parcial
  };
}

async function montar(admin: boolean, cliente: Cliente) {
  const api = { obterCliente: vi.fn(() => of(cliente)) };
  TestBed.configureTestingModule({
    imports: [FaixaTesteComponent],
    providers: [erpDeTeste(), 
      provideRouter([]),
      { provide: PrevisioService, useValue: api },
      { provide: SessaoService, useValue: { ehAdmin: signal(admin), gereUsuarios: signal(true), clienteId: signal(7) } },
      { provide: ClientesService, useValue: { lista: signal([cliente]) } }
    ]
  });
  const fixture = TestBed.createComponent(FaixaTesteComponent);
  fixture.autoDetectChanges();
  await fixture.whenStable();
  return { tela: fixture.nativeElement as HTMLElement, api };
}

describe('FaixaTesteComponent', () => {
  it('rede contratada não mostra faixa', async () => {
    const { tela } = await montar(false, rede({}));
    expect(tela.querySelector('.pv-faixa-teste')).toBeNull();
  });

  it('usuário do cliente vê os dias que faltam e o aviso de que vai parar', async () => {
    const { tela, api } = await montar(false, rede({ contrato: 'EmTeste', diasRestantesTeste: 5, testeUltimoDia: '2026-11-15T00:00:00' }));
    expect(api.obterCliente).toHaveBeenCalledWith(7);
    const faixa = tela.querySelector('.pv-faixa-teste')!;
    expect(faixa.textContent).toContain('Teste grátis: faltam 5 dias');
    expect(faixa.textContent).toContain('até 15/11/2026');
    expect(faixa.textContent).toContain('fale com a Soft.IO');
    expect(faixa.classList.contains('pv-faixa-teste--fim')).toBe(false);
  });

  it('admin vê a faixa do cliente escolhido com o link para contratar, sem buscar na API', async () => {
    const { tela, api } = await montar(true, rede({ contrato: 'TesteEncerrado', diasRestantesTeste: 0, testeUltimoDia: '2026-11-10T00:00:00' }));
    expect(api.obterCliente).not.toHaveBeenCalled();
    const faixa = tela.querySelector('.pv-faixa-teste--encerrado')!;
    expect(faixa.textContent).toContain('O teste grátis acabou em 10/11/2026');
    expect(faixa.querySelector('a')?.textContent).toContain('Contratar ou prorrogar');
  });

  it('selo do contrato', () => {
    expect(seloContrato('EmTeste', 1).texto).toBe('Teste · último dia');
    expect(seloContrato('EmTeste', 9)).toEqual({ texto: 'Teste · faltam 9 dias', classe: 'badge badge-info' });
    expect(seloContrato('TesteEncerrado', 0).classe).toBe('badge badge-danger');
    expect(seloContrato(undefined, null).texto).toBe('Contratado');
  });

  it('rede inadimplente vê que parou, até quando lê os dados e o link para as faturas', async () => {
    const { tela } = await montar(false, rede({
      contrato: 'Contratado', bloqueio: 'Inadimplente', bloqueadaDesde: '2026-12-19T12:00:00Z', somenteLeituraAte: '2027-01-18T12:00:00Z'
    }));
    const faixa = tela.querySelector('.pv-faixa-teste--encerrado')!;
    expect(faixa.textContent).toContain('Pagamento em atraso');
    expect(faixa.textContent).toContain('parou de ler as notas');
    expect(faixa.textContent).toContain('consulta até 18/01/2027');
    expect(faixa.querySelector('a')?.getAttribute('href')).toBe('/pages/meu-plano');
  });

  it('admin é avisado quando o prazo de leitura passou, sem nada ser apagado', async () => {
    const { tela } = await montar(true, rede({
      contrato: 'Contratado', bloqueio: 'Cancelada', somenteLeituraAte: '2026-10-01T12:00:00Z', exclusaoLiberada: true
    }));
    const faixa = tela.querySelector('.pv-faixa-teste--encerrado')!;
    expect(faixa.textContent).toContain('Assinatura cancelada');
    expect(faixa.textContent).toContain('exclusão manual está liberada');
    expect(faixa.querySelector('a')?.textContent).toContain('Ver cobrança');
  });

  it('uso acima do limite do plano mostra o aviso que vem da API', async () => {
    const { tela } = await montar(false, rede({ avisoLimite: 'A rede tem mais do que o plano Até 3 CNPJs permite (4 CNPJs para até 3).' }));
    const faixa = tela.querySelector('.pv-faixa-teste--limite')!;
    expect(faixa.textContent).toContain('4 CNPJs para até 3');
  });
});
