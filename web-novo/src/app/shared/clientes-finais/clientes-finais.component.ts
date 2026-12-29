import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { BpoService } from '../../core/bpo.service';
import { mensagemDaApi } from '../../core/mensagem-erro';
import { ClienteFinal, DESCRICAO_DESTINO_ALERTAS, DestinoAlertasBpo, UsoBpo } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { AlertasClienteFinalComponent } from '../alertas-cliente-final/alertas-cliente-final.component';
import { CarregandoDirective } from '../carregando.directive';

/**
 * Modo BPO: os clientes finais da rede, para quem vão os alertas de cada um e o uso (clientes
 * finais e CNPJs ativos, a base da cobrança). Só aparece para o BPO (Admin e Gestor); o vínculo de
 * cada CNPJ fica na tela Empresas e os usuários do cliente final, na tela Usuários.
 */
@Component({
  selector: 'app-clientes-finais',
  imports: [FormsModule, CarregandoDirective, AlertasClienteFinalComponent],
  template: `
    <section class="pv-secao">
      <div class="pv-secao__cabecalho">
        <h2 class="pv-card__titulo">Clientes finais</h2>
        <p class="pv-card__descricao">
          Os clientes que o BPO atende. Cada um vê só os próprios CNPJs; o painel do BPO mostra um total por cliente final.
        </p>
      </div>
      <div class="card pv-secao__card">
        <div class="card-body">
          @if (mensagem()) {
            <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
          }
          @if (erro()) {
            <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
          }
          @if (uso(); as u) {
            <p class="pv-formulario__ajuda pv-clientes-finais__uso">
              {{ u.clientesFinaisAtivos }} {{ u.clientesFinaisAtivos === 1 ? 'cliente final ativo' : 'clientes finais ativos' }}
              · {{ u.cnpjsDeClientesFinais }} {{ u.cnpjsDeClientesFinais === 1 ? 'CNPJ' : 'CNPJs' }} deles
              · {{ u.cnpjsSemClienteFinal }} sem cliente final
            </p>
          }

          @if (lista().length === 0) {
            <p class="pv-formulario__ajuda">Nenhum cliente final ainda. Cadastre o primeiro abaixo.</p>
          } @else {
            <div class="table-responsive">
              <table class="table pv-clientes-finais">
                <thead>
                  <tr>
                    <th>Cliente final</th>
                    <th class="text-right">CNPJs</th>
                    <th class="text-right">Usuários</th>
                    <th>Alertas e resumo</th>
                    <th class="text-right">Ações</th>
                  </tr>
                </thead>
                <tbody>
                  @for (clienteFinal of lista(); track clienteFinal.id) {
                    <tr [class.pv-tabela__inativa]="!clienteFinal.ativo">
                      <td>
                        @if (renomeandoId() === clienteFinal.id) {
                          <input class="pv-campo pv-campo--texto" name="novoNome" [attr.aria-label]="'Novo nome de ' + clienteFinal.nome"
                                 [(ngModel)]="novoNome" maxlength="200">
                        } @else {
                          <strong>{{ clienteFinal.nome }}</strong>
                          @if (!clienteFinal.ativo) {
                            <span class="badge badge-default ml-1">Desativado</span>
                          }
                          @if (clienteFinal.semOperador) {
                            <div><span class="badge badge-warning">Sem operador</span></div>
                          } @else if (clienteFinal.operadores?.length) {
                            <span class="pv-tabela__auxiliar pv-clientes-finais__operadores">Carteira de {{ clienteFinal.operadores!.join(', ') }}</span>
                          }
                        }
                      </td>
                      <td class="text-right">{{ clienteFinal.quantidadeEmpresas }}</td>
                      <td class="text-right">{{ clienteFinal.quantidadeUsuarios }}</td>
                      <td>
                        <select class="pv-campo" [attr.aria-label]="'Para quem vão os alertas de ' + clienteFinal.nome"
                                [ngModel]="clienteFinal.destinoAlertas" (ngModelChange)="mudarDestino(clienteFinal, $event)"
                                [disabled]="ocupadoId() === clienteFinal.id">
                          @for (opcao of destinos; track opcao) {
                            <option [ngValue]="opcao">{{ descricaoDestino[opcao] }}</option>
                          }
                        </select>
                      </td>
                      <td class="text-right">
                        <div class="pv-acoes-linha">
                          @if (renomeandoId() === clienteFinal.id) {
                            <button type="button" class="btn btn-info btn-sm" (click)="salvarNome(clienteFinal)"
                                    [pvCarregando]="ocupadoId() === clienteFinal.id">Salvar</button>
                            <button type="button" class="btn btn-secundario btn-sm" (click)="renomeandoId.set(null)">Cancelar</button>
                          } @else {
                            <button type="button" class="pv-botao-icone" title="WhatsApp, horários e fluxo de caixa"
                                    [attr.aria-label]="'Configurar ' + clienteFinal.nome" [attr.aria-expanded]="configurandoId() === clienteFinal.id"
                                    (click)="configurar(clienteFinal)">
                              <i class="material-icons" aria-hidden="true">tune</i>
                            </button>
                            <button type="button" class="pv-botao-icone" title="Renomear" [attr.aria-label]="'Renomear ' + clienteFinal.nome"
                                    (click)="renomear(clienteFinal)">
                              <i class="material-icons" aria-hidden="true">edit</i>
                            </button>
                            <button type="button" class="btn btn-secundario btn-sm" (click)="alternarAtivo(clienteFinal)"
                                    [pvCarregando]="ocupadoId() === clienteFinal.id" [disabled]="ocupadoId() === clienteFinal.id">
                              {{ clienteFinal.ativo ? 'Desativar' : 'Reativar' }}
                            </button>
                          }
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            @if (configurando(); as atual) {
              <app-alertas-cliente-final [clienteFinal]="atual" (fechar)="configurandoId.set(null)" (salvo)="configurado(atual)" />
            }
          }

          <form class="pv-clientes-finais__novo" (ngSubmit)="criar()">
            <div class="pv-resumo__campo">
              <label class="pv-rotulo" for="cliente-final-nome">Novo cliente final</label>
              <input id="cliente-final-nome" class="pv-campo pv-campo--texto" name="nome" [(ngModel)]="nome" maxlength="200"
                     placeholder="Nome do cliente">
            </div>
            <div class="pv-resumo__campo">
              <label class="pv-rotulo" for="cliente-final-destino">Alertas e resumo</label>
              <select id="cliente-final-destino" class="pv-campo" name="destino" [(ngModel)]="destino">
                @for (opcao of destinos; track opcao) {
                  <option [ngValue]="opcao">{{ descricaoDestino[opcao] }}</option>
                }
              </select>
            </div>
            <button type="submit" class="btn btn-info" [pvCarregando]="criando()" [disabled]="criando()">
              <i class="material-icons" aria-hidden="true">add</i> Cadastrar
            </button>
          </form>
          <p class="pv-formulario__ajuda">
            Ligue cada CNPJ ao cliente final na tela Empresas e crie os usuários dele em Usuários.
            "Sem operador" é o cliente final que não está na carteira de ninguém da equipe (veja em Usuários).
            Desativar tira o acesso dos usuários do cliente final na hora; os CNPJs continuam com o BPO.
          </p>
        </div>
      </div>
    </section>
  `
})
export class ClientesFinaisComponent {
  private readonly previsio = inject(PrevisioService);
  private readonly bpo = inject(BpoService);

  readonly destinos: DestinoAlertasBpo[] = ['Bpo', 'ClienteFinal', 'Ambos'];
  readonly descricaoDestino = DESCRICAO_DESTINO_ALERTAS;

  readonly lista = signal<ClienteFinal[]>([]);
  readonly uso = signal<UsoBpo | null>(null);
  readonly mensagem = signal('');
  readonly erro = signal('');
  readonly criando = signal(false);
  readonly ocupadoId = signal<number | null>(null);
  readonly renomeandoId = signal<number | null>(null);
  readonly configurandoId = signal<number | null>(null);
  readonly configurando = computed(() => this.lista().find(item => item.id === this.configurandoId()) ?? null);

  readonly nome = signal('');
  readonly destino = signal<DestinoAlertasBpo>('Bpo');
  readonly novoNome = signal('');

  constructor() {
    this.carregar();
  }

  carregar(): void {
    this.previsio.listarClientesFinais().subscribe({
      next: lista => this.lista.set(lista),
      error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui carregar os clientes finais.'))
    });
    this.previsio.obterUsoBpo().subscribe({
      next: uso => this.uso.set(uso),
      error: () => this.uso.set(null)
    });
  }

  criar(): void {
    this.limparMensagens();
    this.criando.set(true);
    this.previsio.criarClienteFinal({ nome: this.nome(), destinoAlertas: this.destino() }).subscribe({
      next: criado => {
        this.criando.set(false);
        this.nome.set('');
        this.mensagem.set('Cliente final ' + criado.nome + ' cadastrado.');
        this.depoisDeAlterar();
      },
      error: erro => {
        this.criando.set(false);
        this.erro.set(mensagemDaApi(erro, 'Não consegui cadastrar o cliente final.'));
      }
    });
  }

  mudarDestino(clienteFinal: ClienteFinal, destino: DestinoAlertasBpo): void {
    this.alterar(clienteFinal, { destinoAlertas: destino }, 'Alertas de ' + clienteFinal.nome + ' atualizados.');
  }

  alternarAtivo(clienteFinal: ClienteFinal): void {
    let texto = clienteFinal.nome + ' reativado.';
    if (clienteFinal.ativo) {
      texto = clienteFinal.nome + ' desativado: os usuários dele não entram mais.';
    }
    this.alterar(clienteFinal, { ativo: !clienteFinal.ativo }, texto);
  }

  /** Abre a configuração do cliente final (ou fecha, se já é a aberta). */
  configurar(clienteFinal: ClienteFinal): void {
    this.limparMensagens();
    if (this.configurandoId() === clienteFinal.id) {
      this.configurandoId.set(null);
      return;
    }
    this.configurandoId.set(clienteFinal.id);
  }

  configurado(clienteFinal: ClienteFinal): void {
    this.configurandoId.set(null);
    this.mensagem.set('Configuração de ' + clienteFinal.nome + ' salva.');
  }

  renomear(clienteFinal: ClienteFinal): void {
    this.novoNome.set(clienteFinal.nome);
    this.renomeandoId.set(clienteFinal.id);
  }

  salvarNome(clienteFinal: ClienteFinal): void {
    this.alterar(clienteFinal, { nome: this.novoNome() }, 'Nome atualizado.');
  }

  private alterar(clienteFinal: ClienteFinal, dados: { nome?: string; destinoAlertas?: DestinoAlertasBpo; ativo?: boolean }, texto: string): void {
    this.limparMensagens();
    this.ocupadoId.set(clienteFinal.id);
    this.previsio.alterarClienteFinal(clienteFinal.id, dados).subscribe({
      next: () => {
        this.ocupadoId.set(null);
        this.renomeandoId.set(null);
        this.mensagem.set(texto);
        this.depoisDeAlterar();
      },
      error: erro => {
        this.ocupadoId.set(null);
        this.erro.set(mensagemDaApi(erro, 'Não consegui alterar o cliente final.'));
        this.carregar();
      }
    });
  }

  private depoisDeAlterar(): void {
    this.carregar();
    this.bpo.carregar();
  }

  private limparMensagens(): void {
    this.mensagem.set('');
    this.erro.set('');
  }
}
