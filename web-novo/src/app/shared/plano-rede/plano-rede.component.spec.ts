import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { MeuPlano } from '../../core/cobranca.models';
import { erpDeTeste } from '../../core/erp-de-teste';
import { PlanoRedeComponent } from './plano-rede.component';

function plano(parcial: Partial<MeuPlano>): MeuPlano {
  return {
    clienteId: 5, redeNome: 'Rede Alfa', contrato: 'Contratado', testeUltimoDia: null,
    plano: { id: 1, nome: 'Até 3 CNPJs', precoMensal: 149.9, limiteCnpjs: 3, limiteUsuarios: null, limiteClientesFinais: null, limiteAcessosClientesFinais: null, ativo: true, redes: 1 },
    bloqueio: null, bloqueadaDesde: null, somenteLeituraAte: null, exclusaoLiberada: false,
    uso: [
      { nome: 'CNPJs', usados: 3, limite: 3, acimaDoLimite: false, noLimite: true },
      { nome: 'Usuários', usados: 2, limite: null, acimaDoLimite: false, noLimite: false }
    ],
    avisoLimite: null,
    assinatura: {
      id: 9, planoNome: 'Até 3 CNPJs', valor: 149.9, situacao: 'Inadimplente', situacaoTexto: 'Inadimplente',
      inadimplenteDesde: '2026-12-11T00:00:00', pagaAte: '2026-12-11T00:00:00', criadaEm: '2026-11-11T12:00:00Z',
      canceladaEm: null, pagadorEmail: 'financeiro@alfa.com.br'
    },
    faturas: [
      { id: 2, valor: 149.9, vencimento: '2026-12-11T00:00:00', situacao: 'Vencida', situacaoTexto: 'Vencida', pagaEm: null, linkPagamento: 'https://sandbox.asaas.com/i/2' },
      { id: 1, valor: 149.9, vencimento: '2026-11-11T00:00:00', situacao: 'Paga', situacaoTexto: 'Paga', pagaEm: '2026-11-11T00:00:00', linkPagamento: null }
    ],
    gatewayConfigurado: true, podeCriarAssinatura: false, podeCancelarAssinatura: true,
    ...parcial
  };
}

async function montar(admin: boolean) {
  TestBed.configureTestingModule({
    imports: [PlanoRedeComponent],
    providers: [erpDeTeste(), provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
  });
  const fixture = TestBed.createComponent(PlanoRedeComponent);
  fixture.componentRef.setInput('clienteId', 5);
  fixture.componentRef.setInput('admin', admin);
  fixture.autoDetectChanges();
  return { fixture, http: TestBed.inject(HttpTestingController), tela: fixture.nativeElement as HTMLElement };
}

describe('PlanoRedeComponent', () => {
  it('dono vê o uso, as faturas com o link de pagamento e nenhum botão de admin', async () => {
    const { fixture, http, tela } = await montar(false);
    http.expectOne(r => r.url.endsWith('/clientes/5/plano')).flush(plano({}));
    http.expectNone(r => r.url.endsWith('/planos'));
    await fixture.whenStable();

    expect(tela.textContent).toContain('Até 3 CNPJs');
    expect(tela.querySelector('.pv-plano__uso-item--limite')?.textContent).toContain('CNPJs');
    expect(tela.querySelector('.pv-plano__uso-item--limite')?.textContent).toContain('3 de 3');
    const pagar = tela.querySelector('.pv-plano__faturas a') as HTMLAnchorElement;
    expect(pagar.href).toBe('https://sandbox.asaas.com/i/2');
    expect(tela.querySelectorAll('.pv-plano__faturas a').length).toBe(1);
    expect(tela.textContent).toContain('fale com a Soft.IO');
    expect(tela.querySelector('#plano-rede')).toBeNull();
    expect(tela.textContent).not.toContain('Cancelar assinatura');
  });

  it('admin vê o bloqueio com o prazo de leitura (o dono vê na faixa do topo)', async () => {
    const { fixture, http, tela } = await montar(true);
    http.expectOne(r => r.url.endsWith('/clientes/5/plano'))
      .flush(plano({ bloqueio: 'Inadimplente', bloqueadaDesde: '2026-12-19T12:00:00Z', somenteLeituraAte: '2027-01-18T12:00:00Z' }));
    http.expectOne(r => r.url.endsWith('/planos')).flush([]);
    await fixture.whenStable();

    const alerta = tela.querySelector('.pv-plano__bloqueio')!;
    expect(alerta.textContent).toContain('Pagamento em atraso');
    expect(alerta.textContent).toContain('até 18/01/2027');
  });

  it('admin cria a assinatura no Asaas com o plano escolhido', async () => {
    const { fixture, http, tela } = await montar(true);
    http.expectOne(r => r.url.endsWith('/clientes/5/plano'))
      .flush(plano({ assinatura: null, faturas: [], podeCriarAssinatura: true, podeCancelarAssinatura: false }));
    http.expectOne(r => r.url.endsWith('/planos')).flush([
      { id: 1, nome: 'Até 3 CNPJs', precoMensal: 149.9, limiteCnpjs: 3, limiteUsuarios: null, limiteClientesFinais: null, limiteAcessosClientesFinais: null, ativo: true, redes: 1 },
      { id: 2, nome: 'Antigo', precoMensal: 50, limiteCnpjs: 1, limiteUsuarios: null, limiteClientesFinais: null, limiteAcessosClientesFinais: null, ativo: false, redes: 0 }
    ]);
    await fixture.whenStable();
    // Plano fora de venda não aparece na escolha
    expect((tela.querySelector('#plano-rede') as HTMLSelectElement).options.length).toBe(2);

    const documento = tela.querySelector('#pagador-documento') as HTMLInputElement;
    documento.value = '11.222.333/0001-81';
    documento.dispatchEvent(new Event('input'));
    const email = tela.querySelector('#pagador-email') as HTMLInputElement;
    email.value = 'financeiro@alfa.com.br';
    email.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    (tela.querySelector('.pv-plano__assinatura button[type=submit]') as HTMLButtonElement).click();
    await fixture.whenStable();

    const criar = http.expectOne(r => r.method === 'POST' && r.url.endsWith('/clientes/5/assinatura'));
    expect(criar.request.body).toEqual({ planoId: 1, pagadorDocumento: '11.222.333/0001-81', pagadorEmail: 'financeiro@alfa.com.br', primeiroVencimento: null });
    criar.flush(plano({ faturas: [], podeCriarAssinatura: false, podeCancelarAssinatura: true }));
    await fixture.whenStable();
    expect(tela.textContent).toContain('Assinatura criada no Asaas');
    expect(tela.textContent).toContain('Cancelar assinatura');
  });

  it('admin cancela depois de confirmar', async () => {
    const { fixture, http, tela } = await montar(true);
    http.expectOne(r => r.url.endsWith('/clientes/5/plano')).flush(plano({}));
    http.expectOne(r => r.url.endsWith('/planos')).flush([]);
    await fixture.whenStable();

    const botoes = () => Array.from(tela.querySelectorAll('button')) as HTMLButtonElement[];
    botoes().find(b => b.textContent!.includes('Cancelar assinatura'))!.click();
    await fixture.whenStable();
    http.expectNone(r => r.method === 'DELETE');
    botoes().find(b => b.textContent!.includes('Confirmar cancelamento'))!.click();
    await fixture.whenStable();

    http.expectOne(r => r.method === 'DELETE' && r.url.endsWith('/clientes/5/assinatura')).flush(plano({ podeCancelarAssinatura: false }));
    await fixture.whenStable();
    expect(tela.textContent).toContain('segue processando até o fim do período pago');
  });
});
