import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';

import { Saude, SaudeRede } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { SaudeComponent } from './saude.component';

function rede(clienteId: number, nome: string, atencao: boolean): SaudeRede {
  return {
    clienteId: clienteId, nome: nome, atencao: atencao, avisosAbertos: atencao ? 2 : 0,
    caixa: {
      usuario: 'notas@' + clienteId + '.com.br', ultimaLeituraEm: '2026-11-11T13:00:00Z',
      ultimaFalhaEm: atencao ? '2026-11-11T14:00:00Z' : null,
      ultimoErro: atencao ? 'Usuário ou senha recusados' : null, falhando: atencao
    },
    whatsApp: atencao
      ? { ultimoDia: '2026-11-11T00:00:00', enviados: 0, falhas: 2, ultimaFalhaEm: '2026-11-11T12:05:00Z',
          ultimoErro: 'Número sem WhatsApp', falhando: true }
      : null,
    enderecoNotas: 'notas+codigo' + clienteId + '@previsio.com.br',
    notasAguardando: 1, notasComProblema: atencao ? 3 : 0, ultimaNotaEm: '2026-11-11T12:00:00Z',
    empresas: [{
      id: clienteId * 10, nome: 'Loja ' + nome, cnpj: '11222333000181', erpConectado: !atencao,
      tokenValidoAte: atencao ? null : '2026-11-11T18:00:00Z', ultimaSincronizacaoEm: null, caixa: null,
      sefaz: {
        buscaAtiva: true, certificado: 'Proprio', certificadoDe: 'Loja ' + nome,
        certificadoValidoAte: atencao ? '2026-10-01T00:00:00Z' : '2027-10-01T00:00:00Z', uf: 'SP', iniciada: true,
        ultimoNsu: '000000000001234', ultimaBuscaEm: '2026-11-11T14:00:00Z', proximaBuscaEm: '2026-11-11T15:00:00Z',
        situacao: atencao ? null : 'Nenhuma nota nova na SEFAZ.',
        problema: atencao ? 'CertificadoVencido' : null,
        problemaMensagem: atencao ? 'O certificado A1 venceu em 01/10/2026. Envie o certificado novo em Empresas.' : null,
        falhando: atencao
      },
      notasAguardando: 1, notasComProblema: atencao ? 3 : 0, avisosAbertos: atencao ? 2 : 0
    }]
  };
}

const SAUDE: Saude = {
  geradoEm: '2026-11-11T15:00:00Z',
  redesComAtencao: 1,
  jobs: [
    { id: 'leitura-email', nome: 'Leitura dos e-mails', situacao: 'Falhou', ultimaExecucaoEm: '2026-11-11T14:50:00Z',
      proximaExecucaoEm: '2026-11-11T15:00:00Z', erro: 'Banco fora do ar' },
    { id: 'lancamento', nome: 'Lançamento no Bling', situacao: 'Ok', ultimaExecucaoEm: '2026-11-11T14:50:00Z',
      proximaExecucaoEm: '2026-11-11T15:00:00Z', erro: null }
  ],
  redes: [rede(2, 'Rede Auto Center', true), rede(1, 'Autopeças Piloto', false)],
  caixaPrevisio: {
    configurada: true, leImap: true, recebePeloWorker: true, endereco: 'notas@previsio.com.br',
    ultimaEntradaEm: '2026-11-11T14:58:00Z', ultimaLeituraEm: '2026-11-11T14:55:00Z',
    ultimaFalhaEm: null, ultimoErro: null, falhando: false,
    emailsSemCodigo: 3, ultimoSemCodigoEm: '2026-11-11T10:00:00Z', emailsRedeParada: 0, ultimoRedeParadaEm: null
  }
};

async function montar() {
  const api = { obterSaude: vi.fn(() => of(SAUDE)), obterEmailsIgnorados: vi.fn(() => of([])) };
  TestBed.configureTestingModule({
    imports: [SaudeComponent],
    providers: [provideRouter([]), { provide: PrevisioService, useValue: api }]
  });
  const fixture = TestBed.createComponent(SaudeComponent);
  fixture.autoDetectChanges();
  await fixture.whenStable();
  return { fixture, api, tela: fixture.nativeElement as HTMLElement };
}

describe('SaudeComponent', () => {
  it('mostra os jobs com a situação em português e o erro da falha', async () => {
    const { tela, api } = await montar();
    expect(api.obterSaude).toHaveBeenCalledTimes(1);
    const linhas = tela.querySelectorAll('.card:not(.pv-saude__caixa-previsio)')[0].querySelectorAll('tbody tr');
    expect(linhas.length).toBe(2);
    expect(linhas[0].textContent).toContain('Falhou');
    expect(linhas[0].textContent).toContain('Banco fora do ar');
    expect(linhas[0].querySelector('.badge')?.classList.contains('badge-danger')).toBe(true);
    expect(linhas[1].textContent).toContain('Em dia');
    expect(tela.querySelector('.pv-saude__resumo')?.textContent).toContain('1 de 2');
  });

  it('cada rede mostra a caixa, o Bling das empresas e se pede atenção', async () => {
    const { tela } = await montar();
    const redes = tela.querySelectorAll('.pv-saude__rede');
    expect(redes.length).toBe(2);
    expect(redes[0].textContent).toContain('Rede Auto Center');
    expect(redes[0].textContent).toContain('Atenção · 2 avisos');
    expect(redes[0].textContent).toContain('Usuário ou senha recusados');
    expect(redes[0].textContent).toContain('Desconectado');
    expect(redes[1].textContent).toContain('Em dia');
    expect(redes[1].textContent).toContain('Conectado');
    expect(redes[1].textContent).toContain('11.222.333/0001-81');
  });

  it('mostra o WhatsApp falhando só na rede que usa WhatsApp', async () => {
    const { tela } = await montar();
    const redes = tela.querySelectorAll('.pv-saude__rede');
    const whatsApp = redes[0].querySelector('.pv-saude__whatsapp');
    expect(whatsApp?.classList.contains('pv-saude__caixa--falhando')).toBe(true);
    expect(whatsApp?.textContent).toContain('Em 11/11/2026: 0 enviadas · 2 com falha');
    expect(whatsApp?.textContent).toContain('Falhando');
    expect(whatsApp?.textContent).toContain('continuam indo por e-mail');
    expect(whatsApp?.textContent).toContain('Número sem WhatsApp');
    expect(redes[1].querySelector('.pv-saude__whatsapp')).toBeNull();
  });

  it('filtra por nome e só as que pedem atenção', async () => {
    const { fixture, tela } = await montar();
    fixture.componentInstance.mudarBusca('piloto');
    await fixture.whenStable();
    expect(tela.querySelectorAll('.pv-saude__rede').length).toBe(1);
    expect(tela.querySelector('.pv-saude__rede')?.textContent).toContain('Autopeças Piloto');

    fixture.componentInstance.mudarBusca('');
    fixture.componentInstance.mudarSoAtencao(true);
    await fixture.whenStable();
    expect(tela.querySelectorAll('.pv-saude__rede').length).toBe(1);
    expect(tela.querySelector('.pv-saude__rede')?.textContent).toContain('Rede Auto Center');
  });

  it('mostra a caixa do Previsio com os e-mails sem código', async () => {
    const { tela } = await montar();
    const caixa = tela.querySelector('.pv-saude__caixa-previsio');
    expect(caixa?.textContent).toContain('Caixa do Previsio');
    expect(caixa?.textContent).toContain('Em dia');
    expect(caixa?.textContent).toContain('notas@previsio.com.br');
    expect(caixa?.textContent).toContain('Chega pelo Email Worker, com a leitura IMAP da caixa reserva.');
    expect(caixa?.querySelector('.pv-resumo')?.textContent).toContain('3');
    expect(caixa?.querySelector('.pv-resumo')?.textContent).toContain('Última entrega pelo Worker');
    expect(caixa?.querySelector('.pv-resumo')?.textContent).toContain('Última leitura IMAP');
  });

  it('cada rede mostra o endereço de encaminhamento e esconde a caixa legada vazia', async () => {
    const { tela } = await montar();
    const redes = tela.querySelectorAll('.pv-saude__rede');
    expect(redes[0].textContent).toContain('notas+codigo2@previsio.com.br');
    expect(redes[0].textContent).toContain('Caixa da rede (legado)');
  });

  it('a empresa mostra a busca na SEFAZ e o certificado vencido', async () => {
    const { tela } = await montar();
    const redes = tela.querySelectorAll('.pv-saude__rede');
    const comProblema = redes[0].querySelector('.pv-saude__sefaz');
    expect(comProblema?.querySelector('.badge')?.classList.contains('badge-danger')).toBe(true);
    expect(comProblema?.textContent).toContain('venceu em 01/10/2026');
    expect(comProblema?.textContent).toContain('NSU 000000000001234');
    const emDia = redes[1].querySelector('.pv-saude__sefaz');
    expect(emDia?.textContent).toContain('Ligada');
    expect(emDia?.textContent).toContain('UF SP');
    expect(emDia?.textContent).toContain('Última busca 11/11/2026');
    expect(emDia?.textContent).toContain('Nenhuma nota nova na SEFAZ.');
  });

  it('Atualizar consulta a API de novo', async () => {
    const { fixture, api, tela } = await montar();
    (tela.querySelector('.pv-pagina__acoes button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(api.obterSaude).toHaveBeenCalledTimes(2);
  });
});
