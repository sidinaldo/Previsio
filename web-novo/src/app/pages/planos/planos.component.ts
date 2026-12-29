import { Component, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { DadosPlano, Plano } from '../../core/cobranca.models';
import { CobrancaService } from '../../core/cobranca.service';
import { mensagemDaApi } from '../../core/mensagem-erro';
import { CarregandoDirective } from '../../shared/carregando.directive';

/**
 * Planos vendidos pela Soft.IO (só o admin): nome, preço mensal e os limites de CNPJs, usuários e
 * clientes finais, e de acessos dos clientes finais do BPO. Limite vazio = sem limite. Baixar um limite não bloqueia o que já existe.
 */
@Component({
  selector: 'app-planos',
  imports: [CurrencyPipe, FormsModule, CarregandoDirective],
  template: `
    <div class="main-content">
      <div class="container-fluid">
        <div class="card">
          <div class="pv-card__cabecalho">
            <div>
              <h1 class="pv-card__titulo">Planos</h1>
              <p class="pv-card__descricao">
                O que cada plano permite. Limite vazio = sem limite. Quem já passou do limite continua com o que tem; só os novos cadastros são recusados.
                No BPO, o limite de usuários conta só a equipe; os usuários dos clientes finais contam em acessos.
              </p>
            </div>
          </div>
          <div class="card-body">
            @if (mensagem()) {
              <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
            }
            @if (erro()) {
              <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
            }
            <div class="table-responsive">
              <table class="table pv-planos">
                <thead>
                  <tr>
                    <th>Plano</th>
                    <th class="text-right">Preço/mês</th>
                    <th class="text-right">CNPJs</th>
                    <th class="text-right">Usuários</th>
                    <th class="text-right">Clientes finais</th>
                    <th class="text-right">Acessos de clientes finais</th>
                    <th class="text-right">Redes</th>
                    <th class="text-right">Ações</th>
                  </tr>
                </thead>
                <tbody>
                  @for (plano of planos(); track plano.id) {
                    <tr [class.pv-tabela__inativa]="!plano.ativo">
                      <td>
                        <strong>{{ plano.nome }}</strong>
                        @if (!plano.ativo) {
                          <span class="badge badge-default ml-1">Fora de venda</span>
                        }
                      </td>
                      <td class="text-right">{{ plano.precoMensal | currency:'BRL' }}</td>
                      <td class="text-right">{{ plano.limiteCnpjs ?? 'Sem limite' }}</td>
                      <td class="text-right">{{ plano.limiteUsuarios ?? 'Sem limite' }}</td>
                      <td class="text-right">{{ plano.limiteClientesFinais ?? 'Sem limite' }}</td>
                      <td class="text-right">{{ plano.limiteAcessosClientesFinais ?? 'Sem limite' }}</td>
                      <td class="text-right">{{ plano.redes }}</td>
                      <td class="text-right">
                        <button type="button" class="pv-botao-icone" title="Editar" [attr.aria-label]="'Editar ' + plano.nome"
                                (click)="editar(plano)">
                          <i class="material-icons" aria-hidden="true">edit</i>
                        </button>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>

            <h2 class="pv-plano__subtitulo">
              @if (editandoId() === null) {
                Novo plano
              } @else {
                Editar plano
              }
            </h2>
            <form class="pv-plano__formulario" (ngSubmit)="salvar()">
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="plano-nome">Nome</label>
                <input id="plano-nome" class="pv-campo pv-campo--texto" name="nome" [(ngModel)]="form.nome" maxlength="100">
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="plano-preco">Preço mensal (R$)</label>
                <input id="plano-preco" type="number" min="0" step="0.01" class="pv-campo pv-campo--texto" name="preco" [(ngModel)]="form.precoMensal">
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="plano-cnpjs">Limite de CNPJs</label>
                <input id="plano-cnpjs" type="number" min="1" class="pv-campo pv-campo--texto" name="cnpjs" [(ngModel)]="form.limiteCnpjs" placeholder="Sem limite">
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="plano-usuarios">Limite de usuários</label>
                <input id="plano-usuarios" type="number" min="1" class="pv-campo pv-campo--texto" name="usuarios" [(ngModel)]="form.limiteUsuarios" placeholder="Sem limite">
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="plano-finais">Limite de clientes finais</label>
                <input id="plano-finais" type="number" min="1" class="pv-campo pv-campo--texto" name="finais" [(ngModel)]="form.limiteClientesFinais" placeholder="Sem limite">
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="plano-acessos-finais">Limite de acessos de clientes finais</label>
                <input id="plano-acessos-finais" type="number" min="1" class="pv-campo pv-campo--texto" name="acessosFinais" [(ngModel)]="form.limiteAcessosClientesFinais" placeholder="Sem limite">
              </div>
              <label class="pv-plano__ativo">
                <input type="checkbox" name="ativo" [(ngModel)]="form.ativo"> À venda
              </label>
              <div class="pv-formulario__acoes">
                <button type="submit" class="btn btn-info" [pvCarregando]="salvando()" [disabled]="salvando()">Salvar</button>
                @if (editandoId() !== null) {
                  <button type="button" class="btn btn-secundario" (click)="limpar()">Cancelar</button>
                }
              </div>
            </form>
          </div>
        </div>
      </div>
    </div>
  `
})
export class PlanosComponent {
  private readonly cobranca = inject(CobrancaService);

  readonly planos = signal<Plano[]>([]);
  readonly editandoId = signal<number | null>(null);
  readonly salvando = signal(false);
  readonly mensagem = signal('');
  readonly erro = signal('');

  form: DadosPlano = planoVazio();

  constructor() {
    this.carregar();
  }

  editar(plano: Plano): void {
    this.editandoId.set(plano.id);
    this.form = {
      nome: plano.nome,
      precoMensal: plano.precoMensal,
      limiteCnpjs: plano.limiteCnpjs,
      limiteUsuarios: plano.limiteUsuarios,
      limiteClientesFinais: plano.limiteClientesFinais,
      limiteAcessosClientesFinais: plano.limiteAcessosClientesFinais,
      ativo: plano.ativo
    };
  }

  limpar(): void {
    this.editandoId.set(null);
    this.form = planoVazio();
  }

  salvar(): void {
    const dados: DadosPlano = {
      nome: this.form.nome,
      precoMensal: Number(this.form.precoMensal) || 0,
      limiteCnpjs: limite(this.form.limiteCnpjs),
      limiteUsuarios: limite(this.form.limiteUsuarios),
      limiteClientesFinais: limite(this.form.limiteClientesFinais),
      limiteAcessosClientesFinais: limite(this.form.limiteAcessosClientesFinais),
      ativo: this.form.ativo
    };
    const id = this.editandoId();
    this.salvando.set(true);
    this.mensagem.set('');
    this.erro.set('');
    const pedido = id === null ? this.cobranca.criarPlano(dados) : this.cobranca.alterarPlano(id, dados);
    pedido.subscribe({
      next: plano => {
        this.salvando.set(false);
        this.mensagem.set('Plano ' + plano.nome + ' salvo.');
        this.limpar();
        this.carregar();
      },
      error: erro => {
        this.salvando.set(false);
        this.erro.set(mensagemDaApi(erro, 'Não consegui salvar o plano.'));
      }
    });
  }

  private carregar(): void {
    this.cobranca.listarPlanos().subscribe({
      next: planos => this.planos.set(planos),
      error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui carregar os planos.'))
    });
  }
}

function planoVazio(): DadosPlano {
  return { nome: '', precoMensal: 0, limiteCnpjs: null, limiteUsuarios: null, limiteClientesFinais: null, limiteAcessosClientesFinais: null, ativo: true };
}

// Campo vazio (ou zero) = sem limite
function limite(valor: number | null | string): number | null {
  if (valor === null || valor === '' || Number(valor) <= 0) {
    return null;
  }
  return Number(valor);
}
