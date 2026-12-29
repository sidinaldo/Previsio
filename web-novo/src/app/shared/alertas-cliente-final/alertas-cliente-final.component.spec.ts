import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { AlertasClienteFinal, AlteracaoAlertasClienteFinal, ClienteFinal, DestinoAlertasBpo } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { AlertasClienteFinalComponent } from './alertas-cliente-final.component';

const DADOS: AlertasClienteFinal = {
  clienteFinalId: 10, destinoAlertas: 'Ambos', whatsAppAlertaAtivo: false, whatsAppResumoAtivo: false, alertaHora: null,
  whatsAppAntecedenciaDias: null, resumoDia: null, resumoHora: null, mostrarFluxoCaixa: null,
  bpoAlertaHora: 7, bpoWhatsAppAntecedenciaDias: 3, bpoResumoDia: 1, bpoResumoHora: 8, bpoMostrarFluxoCaixa: true,
  bpoEmailAlertaAtivo: true, bpoEmailResumoAtivo: false, whatsAppDisponivel: true, whatsAppDestinatarios: 1
};

async function montar(destinoAlertas: DestinoAlertasBpo, falha = false) {
  const alterar = vi.fn((_: number, _d: AlteracaoAlertasClienteFinal) => {
    if (falha) {
      return throwError(() => new HttpErrorResponse({ status: 400, error: 'Hora inválida.' }));
    }
    return of(DADOS);
  });
  const api = { obterAlertasClienteFinal: vi.fn(() => of({ ...DADOS })), alterarAlertasClienteFinal: alterar };
  TestBed.configureTestingModule({
    imports: [AlertasClienteFinalComponent],
    providers: [{ provide: PrevisioService, useValue: api }]
  });
  const fixture = TestBed.createComponent(AlertasClienteFinalComponent);
  const clienteFinal = { id: 10, nome: 'Auto Peças Alfa', destinoAlertas } as ClienteFinal;
  fixture.componentRef.setInput('clienteFinal', clienteFinal);
  const salvo = vi.fn();
  fixture.componentInstance.salvo.subscribe(salvo);
  fixture.autoDetectChanges();
  await fixture.whenStable();
  return { fixture, alterar, salvo, tela: fixture.nativeElement as HTMLElement };
}

function escolher(tela: HTMLElement, id: string, texto: string): void {
  const campo = tela.querySelector('#' + id) as HTMLSelectElement;
  campo.selectedIndex = Array.from(campo.options).findIndex(opcao => opcao.textContent?.trim() === texto);
  campo.dispatchEvent(new Event('change'));
}

describe('AlertasClienteFinalComponent', () => {
  it('mostra os valores do BPO como padrão e grava os do cliente final', async () => {
    const { fixture, tela, alterar, salvo } = await montar('Ambos');
    const horas = tela.querySelector('#final-alerta-hora') as HTMLSelectElement;
    expect(horas.selectedOptions[0].textContent).toContain('A do BPO (07:00)');
    expect(tela.textContent).toContain('O do BPO (Segunda-feira)');
    expect(tela.textContent).toContain('1 pessoa agora');
    expect(tela.textContent).toContain('O e-mail de resumo está desligado no BPO');
    expect(tela.querySelector('.alert-warning')).toBeNull();

    (tela.querySelector('#final-whatsapp-alerta') as HTMLInputElement).click();
    escolher(tela, 'final-alerta-hora', '14:00');
    escolher(tela, 'final-resumo-dia', 'Todo dia útil');
    escolher(tela, 'final-fluxo', 'Esconder');
    await fixture.whenStable();
    (tela.querySelector('button[type=submit]') as HTMLButtonElement).click();

    expect(alterar).toHaveBeenCalledWith(10, {
      whatsAppAlertaAtivo: true, whatsAppResumoAtivo: false, alertaHora: 14, whatsAppAntecedenciaDias: null,
      resumoDia: 7, resumoHora: null, mostrarFluxoCaixa: false
    });
    expect(salvo).toHaveBeenCalled();
  });

  it('avisa quando os alertas vão só para o BPO', async () => {
    const { tela } = await montar('Bpo');
    expect(tela.querySelector('.alert-warning')?.textContent).toContain('só para o BPO');
  });

  it('mostra o erro da API e não fecha', async () => {
    const { fixture, tela, salvo } = await montar('Ambos', true);
    (tela.querySelector('button[type=submit]') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(tela.querySelector('.alert-danger')?.textContent).toContain('Hora inválida.');
    expect(salvo).not.toHaveBeenCalled();
  });
});
