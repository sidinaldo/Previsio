import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { classeSituacaoAssinatura, classeSituacaoFatura, MeuPlano, NovaAssinatura, Plano } from '../../core/cobranca.models';
import { CobrancaService } from '../../core/cobranca.service';
import { mensagemDaApi } from '../../core/mensagem-erro';
import { ErpService } from '../../core/erp.service';
import { CarregandoDirective } from '../carregando.directive';

/**
 * Plano, uso dos limites, assinatura e faturas da rede. O dono (gestor) só vê, com o link de
 * pagamento das faturas em aberto; o admin ("admin") também escolhe o plano, cria a assinatura no
 * Asaas e cancela. Os botões aparecem conforme as flags que a API manda.
 */
@Component({
  selector: 'app-plano-rede',
  imports: [CurrencyPipe, DatePipe, FormsModule, CarregandoDirective],
  template: `
    <div class="card">
      <div class="pv-card__cabecalho">
        <div>
          <h2 class="pv-card__titulo">Plano e cobrança</h2>
          <p class="pv-card__descricao">
            @if (dados()?.plano; as plano) {
              {{ plano.nome }} · {{ plano.precoMensal | currency:'BRL' }} por mês
            } @else if (dados()) {
              Sem plano: teste grátis, sem limites.
            }
          </p>
        </div>
        @if (dados()?.assinatura; as assinatura) {
          <span [class]="classeAssinatura(assinatura.situacao)">{{ assinatura.situacaoTexto }}</span>
        }
      </div>
      <div class="card-body">
        @if (mensagem()) {
          <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
        }
        @if (erro()) {
          <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
        }
        @if (dados(); as d) {
          <!-- O dono já vê os dois avisos na faixa do topo; o admin pode estar em outra rede -->
          @if (admin() && (d.bloqueio === 'Inadimplente' || d.bloqueio === 'Cancelada')) {
            <div class="alert alert-danger pv-plano__bloqueio" role="alert">
              <span>
                @if (d.bloqueio === 'Inadimplente') {
                  <strong>Pagamento em atraso:</strong> o Previsio parou de ler as notas e lançar no {{ erp() }}.
                } @else {
                  <strong>Assinatura cancelada:</strong> o período pago acabou e o Previsio parou de processar a rede.
                }
                Os dados continuam disponíveis para consulta até {{ d.somenteLeituraAte | date:'dd/MM/yyyy' }}.
                @if (d.exclusaoLiberada) {
                  O prazo de leitura passou: os dados podem ser excluídos manualmente, se for o caso (nada é apagado sozinho).
                }
              </span>
            </div>
          }
          @if (admin() && d.avisoLimite) {
            <div class="alert alert-warning" role="status"><span>{{ d.avisoLimite }}</span></div>
          }

          <dl class="pv-plano__uso">
            @for (item of d.uso; track item.nome) {
              <div class="pv-plano__uso-item" [class.pv-plano__uso-item--limite]="item.noLimite">
                <dt>{{ item.nome }}</dt>
                @if (item.limite !== null) {
                  <dd>{{ item.usados }} de {{ item.limite }}</dd>
                } @else {
                  <dd>{{ item.usados }} <span class="pv-tabela__auxiliar">(sem limite)</span></dd>
                }
              </div>
            }
          </dl>

          @if (d.assinatura; as assinatura) {
            <p class="pv-formulario__ajuda">
              Assinatura {{ assinatura.planoNome }} de {{ assinatura.valor | currency:'BRL' }}/mês, criada em {{ assinatura.criadaEm | date:'dd/MM/yyyy' }}.
              @if (assinatura.pagaAte) {
                Pago até {{ assinatura.pagaAte | date:'dd/MM/yyyy' }}.
              }
              @if (assinatura.canceladaEm) {
                Cancelada em {{ assinatura.canceladaEm | date:'dd/MM/yyyy' }}.
              }
              As faturas vão para {{ assinatura.pagadorEmail }}.
            </p>
          }

          <h3 class="pv-plano__subtitulo">Faturas</h3>
          @if (d.faturas.length === 0) {
            <p class="pv-formulario__ajuda">Nenhuma fatura ainda.</p>
          } @else {
            <div class="table-responsive">
              <table class="table pv-plano__faturas">
                <thead>
                  <tr>
                    <th>Vencimento</th>
                    <th class="text-right">Valor</th>
                    <th>Situação</th>
                    <th class="text-right">Pagamento</th>
                  </tr>
                </thead>
                <tbody>
                  @for (fatura of d.faturas; track fatura.id) {
                    <tr>
                      <td>{{ fatura.vencimento | date:'dd/MM/yyyy' }}</td>
                      <td class="text-right">{{ fatura.valor | currency:'BRL' }}</td>
                      <td><span [class]="classeFatura(fatura.situacao)">{{ fatura.situacaoTexto }}</span></td>
                      <td class="text-right">
                        @if (fatura.linkPagamento) {
                          <a class="btn btn-info btn-sm" [href]="fatura.linkPagamento" target="_blank" rel="noopener noreferrer">Pagar</a>
                        } @else if (fatura.pagaEm) {
                          {{ fatura.pagaEm | date:'dd/MM/yyyy' }}
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
          @if (!admin()) {
            <p class="pv-formulario__ajuda">Para mudar de plano, fale com a Soft.IO.</p>
          }

          @if (admin()) {
            <h3 class="pv-plano__subtitulo">Plano da rede</h3>
            <div class="pv-plano__acoes">
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="plano-rede">Plano</label>
                <select id="plano-rede" class="pv-campo" name="planoId" [(ngModel)]="planoId">
                  <option [ngValue]="null">Sem plano (sem limites)</option>
                  @for (plano of planos(); track plano.id) {
                    <option [ngValue]="plano.id">{{ plano.nome }} · {{ plano.precoMensal | currency:'BRL' }}</option>
                  }
                </select>
              </div>
              <button type="button" class="btn btn-secundario" [pvCarregando]="acao() === 'plano'" [disabled]="acao() !== null"
                      (click)="definirPlano()">
                Aplicar sem cobrança
              </button>
            </div>
            <p class="pv-formulario__ajuda">"Aplicar sem cobrança" troca os limites sem criar nada no Asaas (contrato fechado por fora).</p>

            @if (d.podeCriarAssinatura) {
              <form class="pv-plano__assinatura" (ngSubmit)="criarAssinatura()">
                <div class="pv-resumo__campo">
                  <label class="pv-rotulo" for="pagador-documento">CPF ou CNPJ de quem paga</label>
                  <input id="pagador-documento" class="pv-campo pv-campo--texto" name="documento" [(ngModel)]="documento" maxlength="18">
                </div>
                <div class="pv-resumo__campo">
                  <label class="pv-rotulo" for="pagador-email">E-mail das faturas</label>
                  <input id="pagador-email" type="email" class="pv-campo pv-campo--texto" name="email" [(ngModel)]="email" maxlength="200">
                </div>
                <div class="pv-resumo__campo">
                  <label class="pv-rotulo" for="primeiro-vencimento">1º vencimento</label>
                  <input id="primeiro-vencimento" type="date" class="pv-campo pv-campo--texto" name="vencimento" [(ngModel)]="vencimento">
                </div>
                <button type="submit" class="btn btn-info" [pvCarregando]="acao() === 'assinar'" [disabled]="acao() !== null || planoId === null">
                  <i class="material-icons" aria-hidden="true">credit_card</i> Criar assinatura no Asaas
                </button>
              </form>
              <p class="pv-formulario__ajuda">
                O Asaas manda a fatura por e-mail e o pagador escolhe Pix, boleto ou cartão na página dele; o Previsio não recebe dados de cartão.
                A rede vira "Contratado" quando o primeiro pagamento for confirmado.
              </p>
            } @else if (!d.gatewayConfigurado) {
              <p class="pv-formulario__ajuda">A cobrança pelo Asaas não está configurada (Administração › Configurações do SaaS).</p>
            }
            @if (d.podeCancelarAssinatura) {
              <div class="pv-formulario__acoes">
                @if (confirmandoCancelamento()) {
                  <span class="pv-formulario__ajuda">A rede segue processando até o fim do período pago. Confirma?</span>
                  <button type="button" class="btn btn-danger" [pvCarregando]="acao() === 'cancelar'" [disabled]="acao() !== null"
                          (click)="cancelarAssinatura()">Confirmar cancelamento</button>
                  <button type="button" class="btn btn-secundario" (click)="confirmandoCancelamento.set(false)">Voltar</button>
                } @else {
                  <button type="button" class="btn btn-secundario" (click)="confirmandoCancelamento.set(true)">Cancelar assinatura</button>
                }
              </div>
            }
          }
        }
      </div>
    </div>
  `
})
export class PlanoRedeComponent {
  /** Nome do ERP da rede nos textos (vem da API). */
  protected readonly erp = inject(ErpService).nome;

  private readonly cobranca = inject(CobrancaService);

  readonly clienteId = input.required<number>();
  /** Admin: escolhe o plano, cria e cancela a assinatura. */
  readonly admin = input(false);

  readonly dados = signal<MeuPlano | null>(null);
  readonly planos = signal<Plano[]>([]);
  readonly acao = signal<'plano' | 'assinar' | 'cancelar' | null>(null);
  readonly confirmandoCancelamento = signal(false);
  readonly mensagem = signal('');
  readonly erro = signal('');

  planoId: number | null = null;
  documento = '';
  email = '';
  vencimento = '';

  constructor() {
    effect(() => {
      const id = this.clienteId();
      const admin = this.admin();
      untracked(() => this.carregar(id, admin));
    });
  }

  classeAssinatura = classeSituacaoAssinatura;
  classeFatura = classeSituacaoFatura;

  private carregar(clienteId: number, admin: boolean): void {
    this.cobranca.meuPlano(clienteId).subscribe({
      next: dados => this.mostrar(dados),
      error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui carregar o plano da rede.'))
    });
    if (admin) {
      this.cobranca.listarPlanos().subscribe({
        next: planos => this.planos.set(planos.filter(plano => plano.ativo)),
        error: () => this.planos.set([])
      });
    }
  }

  definirPlano(): void {
    this.iniciar('plano');
    this.cobranca.definirPlano(this.clienteId(), this.planoId).subscribe({
      next: dados => this.concluir(dados, 'Plano da rede atualizado.'),
      error: erro => this.falhar(erro, 'Não consegui trocar o plano.')
    });
  }

  criarAssinatura(): void {
    if (this.planoId === null) {
      return;
    }
    const dados: NovaAssinatura = {
      planoId: this.planoId,
      pagadorDocumento: this.documento,
      pagadorEmail: this.email,
      primeiroVencimento: this.vencimento === '' ? null : this.vencimento
    };
    this.iniciar('assinar');
    this.cobranca.criarAssinatura(this.clienteId(), dados).subscribe({
      next: resposta => this.concluir(resposta, 'Assinatura criada no Asaas. A primeira fatura vai para ' + this.email + '.'),
      error: erro => this.falhar(erro, 'Não consegui criar a assinatura.')
    });
  }

  cancelarAssinatura(): void {
    this.iniciar('cancelar');
    this.cobranca.cancelarAssinatura(this.clienteId()).subscribe({
      next: dados => this.concluir(dados, 'Assinatura cancelada. A rede segue processando até o fim do período pago.'),
      error: erro => this.falhar(erro, 'Não consegui cancelar a assinatura.')
    });
  }

  private mostrar(dados: MeuPlano): void {
    this.dados.set(dados);
    this.planoId = dados.plano?.id ?? null;
  }

  private iniciar(acao: 'plano' | 'assinar' | 'cancelar'): void {
    this.acao.set(acao);
    this.mensagem.set('');
    this.erro.set('');
  }

  private concluir(dados: MeuPlano, texto: string): void {
    this.acao.set(null);
    this.confirmandoCancelamento.set(false);
    this.mostrar(dados);
    this.mensagem.set(texto);
  }

  private falhar(erro: unknown, padrao: string): void {
    this.acao.set(null);
    this.erro.set(mensagemDaApi(erro, padrao));
  }
}
