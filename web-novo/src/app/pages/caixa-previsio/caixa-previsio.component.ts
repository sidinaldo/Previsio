import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';

import { mensagemDaApi } from '../../core/mensagem-erro';
import { CaixaPrevisioConfiguracao, DadosCaixaPrevisio, ResultadoTesteEmail } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../../shared/carregando.directive';

/**
 * Caixa do Previsio (só o admin da Soft.IO): a caixa única para onde as redes encaminham as notas. Cada
 * rede usa o próprio endereço (local+código@domínio). Os e-mails chegam pelo Email Worker do Cloudflare
 * (token gerado aqui) e/ou pela leitura IMAP (com o Worker, a caixa reserva). Senha e token entram, mas
 * nunca voltam: em branco mantêm os gravados (a senha, desde que o servidor e o usuário não mudem).
 * Enquanto a tela nunca foi salva, vale CaixaPrevisio__* do servidor; depois, vale só a tela.
 */
@Component({
  selector: 'app-caixa-previsio',
  imports: [DatePipe, FormsModule, RouterLink, CarregandoDirective],
  template: `
    <div class="main-content">
      <div class="container-fluid">
        <div class="card">
          <div class="pv-card__cabecalho">
            <div>
              <h1 class="pv-card__titulo">
                Caixa do Previsio
                @if (carregada(); as c) {
                  @if (c.configurada) {
                    <span class="badge badge-success ml-1">Ligada</span>
                  } @else {
                    <span class="badge badge-default ml-1">Desligada</span>
                  }
                }
              </h1>
              <p class="pv-card__descricao">
                A caixa única para onde as redes encaminham as notas. Cada rede encaminha para o próprio endereço
                (<span class="pv-codigo-inline">endereço+código</span>); o Email Worker do Cloudflare entrega cada e-mail
                no Previsio, e a leitura IMAP é opcional (a caixa reserva). A situação aparece em
                <a routerLink="/pages/saude">Saúde</a>.
              </p>
            </div>
          </div>
          <div class="card-body">
            @if (carregada(); as c) {
              @if (c.origem === 'Servidor') {
                <div class="alert alert-info" role="status">
                  <span>
                    Valendo a configuração do servidor (CaixaPrevisio__*). Ao salvar aqui, passa a valer só esta tela.
                    @if (c.senhaInformada) { A senha do servidor é mantida se você deixar o campo em branco. }
                  </span>
                </div>
              } @else if (c.origem === 'Nenhuma') {
                <div class="alert alert-warning" role="status">
                  <span>Caixa desligada: as notas chegam só pela SEFAZ e pelas caixas legadas das redes.</span>
                </div>
              } @else if (c.alteradaEm) {
                <p class="pv-formulario__ajuda">Salva nesta tela em {{ c.alteradaEm | date:'dd/MM/yyyy HH:mm' }}.</p>
              }
            }
            @if (mensagem()) {
              <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
            }
            @if (erro()) {
              <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
            }
            @if (teste(); as t) {
              <div class="alert" [class.alert-success]="t.conectou" [class.alert-danger]="!t.conectou" role="status">
                <span>{{ t.mensagem }}</span>
              </div>
            }

            <form (ngSubmit)="salvar()">
              <div class="pv-caixa-previsio__formulario">
                <div class="pv-resumo__campo">
                  <label class="pv-rotulo" for="caixa-endereco">Endereço da caixa</label>
                  <input id="caixa-endereco" type="email" class="pv-campo pv-campo--texto" name="endereco" autocomplete="off"
                         maxlength="200" placeholder="notas@seudominio.com.br" [(ngModel)]="endereco">
                </div>
              </div>
              @if (exemploRede(); as exemplo) {
                <p class="pv-formulario__ajuda">Endereço de cada rede: <span class="pv-codigo-inline">{{ exemplo }}</span>.</p>
              }

              <h2 class="pv-caixa-previsio__subtitulo">
                Email Worker (Cloudflare)
                @if (carregada()?.tokenEntradaInformado) {
                  <span class="badge badge-success ml-1">Token gravado</span>
                } @else {
                  <span class="badge badge-default ml-1">Sem token</span>
                }
              </h2>
              <p class="pv-formulario__ajuda">
                O Cloudflare recebe o e-mail e o Worker entrega direto no Previsio, com o código da rede do envelope (vale
                para qualquer provedor do cliente). No Worker: <span class="pv-codigo-inline">PREVISIO_URL</span> =
                <span class="pv-codigo-inline">{{ urlPrevisio }}</span> e o secret
                <span class="pv-codigo-inline">PREVISIO_TOKEN</span> = o token abaixo. Passo a passo em
                <span class="pv-codigo-inline">deploy/cloudflare-email-worker/README.md</span>.
              </p>
              <div class="pv-caixa-previsio__formulario">
                <div class="pv-resumo__campo">
                  <label class="pv-rotulo" for="caixa-token">Token do Email Worker</label>
                  <input id="caixa-token" type="text" class="pv-campo pv-campo--texto pv-caixa-previsio__token" name="tokenEntrada"
                         autocomplete="off" maxlength="200" [placeholder]="placeholderToken()" [(ngModel)]="token">
                </div>
                <button type="button" class="btn btn-secundario" (click)="gerarToken()" [disabled]="ocupado()">Gerar token</button>
              </div>
              @if (token() !== '') {
                <p class="pv-formulario__ajuda">Copie o token para o secret do Worker antes de salvar: depois ele não aparece mais.</p>
              }
              @if (carregada()?.tokenEntradaInformado) {
                <p class="pv-formulario__ajuda">
                  @if (carregada()?.ultimaEntradaEm) {
                    Último e-mail entregue pelo Worker em {{ carregada()?.ultimaEntradaEm | date:'dd/MM/yyyy HH:mm' }}.
                  } @else {
                    Nenhum e-mail entregue pelo Worker ainda.
                  }
                </p>
              }

              <h2 class="pv-caixa-previsio__subtitulo">Leitura por IMAP</h2>
              <p class="pv-formulario__ajuda">
                Opcional com o Email Worker: é a caixa reserva, para onde o Worker manda o que o Previsio não aceitou (e as
                confirmações de encaminhamento do Gmail). Servidor e usuário em branco = sem leitura IMAP.
              </p>
              <div class="pv-caixa-previsio__formulario">
                <div class="pv-resumo__campo">
                  <label class="pv-rotulo" for="caixa-host">Servidor IMAP</label>
                  <input id="caixa-host" type="text" class="pv-campo pv-campo--texto" name="host" autocomplete="off"
                         maxlength="200" placeholder="imap.gmail.com" [(ngModel)]="host">
                </div>
                <div class="pv-resumo__campo">
                  <label class="pv-rotulo" for="caixa-porta">Porta</label>
                  <input id="caixa-porta" type="number" min="1" max="65535" class="pv-campo pv-campo--texto pv-caixa-previsio__porta"
                         name="porta" [(ngModel)]="porta">
                </div>
                <label class="pv-caixa-previsio__opcao">
                  <input type="checkbox" name="ssl" [(ngModel)]="ssl"> SSL
                </label>
                <label class="pv-caixa-previsio__opcao">
                  <input id="caixa-usuario-igual" type="checkbox" name="usuarioIgual" [(ngModel)]="usuarioIgual"> Usuário igual ao endereço
                </label>
                @if (!usuarioIgual()) {
                  <div class="pv-resumo__campo">
                    <label class="pv-rotulo" for="caixa-usuario">Usuário</label>
                    <input id="caixa-usuario" type="text" class="pv-campo pv-campo--texto" name="usuario" autocomplete="off"
                           maxlength="200" [(ngModel)]="usuario">
                  </div>
                }
                <div class="pv-resumo__campo">
                  <label class="pv-rotulo" for="caixa-senha">Senha</label>
                  <input id="caixa-senha" type="password" class="pv-campo pv-campo--texto" name="senha" autocomplete="new-password"
                         [placeholder]="placeholderSenha()" [(ngModel)]="senha">
                </div>
              </div>
              <div class="pv-formulario__acoes">
                <button type="submit" class="btn btn-info" [pvCarregando]="salvando()" [disabled]="ocupado()">Salvar</button>
                <button type="button" class="btn btn-secundario" (click)="testar()" [pvCarregando]="testando()" [disabled]="ocupado()">
                  Testar conexão
                </button>
              </div>
            </form>

            @if (mudouEndereco()) {
              <div class="alert alert-warning" role="status">
                <span>
                  Mudar o endereço muda o endereço de encaminhamento de todas as redes: os clientes precisam refazer a regra
                  de encaminhamento para o endereço novo (aparece em Clientes e na Implantação).
                </span>
              </div>
            }
            @if (mudouCaixa()) {
              <p class="pv-formulario__ajuda">
                Servidor ou usuário diferente do que está valendo: informe a senha. Ao salvar, a leitura recomeça pelos
                e-mails dos últimos 30 dias da caixa nova.
              </p>
            }
            <p class="pv-formulario__ajuda">
              No Gmail: ligue a verificação em duas etapas e gere uma senha de app (Conta Google › Segurança › Senhas de app);
              servidor imap.gmail.com, porta 993, SSL. O servidor precisa entregar o endereço com "+" na mesma caixa (o Gmail
              entrega). O Previsio só lê a caixa: não marca e-mails como lidos nem apaga nada.
            </p>

            @if (carregada()?.tokenEntradaInformado && carregada()?.leImap) {
              <div class="pv-formulario__acoes">
                @if (confirmandoRemoverToken()) {
                  <span class="pv-formulario__ajuda">O Email Worker deixa de entregar; fica só a leitura IMAP. Confirma?</span>
                  <button type="button" class="btn btn-danger" [pvCarregando]="salvando()" [disabled]="ocupado()"
                          (click)="removerToken()">Confirmar: remover o token</button>
                  <button type="button" class="btn btn-secundario" (click)="confirmandoRemoverToken.set(false)">Voltar</button>
                } @else {
                  <button type="button" class="btn btn-secundario" (click)="confirmandoRemoverToken.set(true)">Remover o token do Worker</button>
                }
              </div>
            }
            @if (carregada()?.configurada) {
              <div class="pv-formulario__acoes">
                @if (confirmandoDesligar()) {
                  <span class="pv-formulario__ajuda">As redes param de receber notas por encaminhamento. Confirma?</span>
                  <button type="button" class="btn btn-danger" [pvCarregando]="salvando()" [disabled]="ocupado()"
                          (click)="desligar()">Confirmar: desligar a caixa</button>
                  <button type="button" class="btn btn-secundario" (click)="confirmandoDesligar.set(false)">Voltar</button>
                } @else {
                  <button type="button" class="btn btn-secundario" (click)="confirmandoDesligar.set(true)">Desligar a caixa</button>
                }
              </div>
            }
          </div>
        </div>
      </div>
    </div>
  `
})
export class CaixaPrevisioComponent {
  private readonly previsio = inject(PrevisioService);

  readonly carregada = signal<CaixaPrevisioConfiguracao | null>(null);
  readonly endereco = signal('');
  readonly host = signal('');
  readonly porta = signal<number | null>(993);
  readonly ssl = signal(true);
  readonly usuarioIgual = signal(true);
  readonly usuario = signal('');
  readonly senha = signal('');
  readonly token = signal('');

  /** O que vai na variável PREVISIO_URL do Worker: o endereço do Previsio, sem o caminho da API. */
  readonly urlPrevisio: string;

  readonly salvando = signal(false);
  readonly testando = signal(false);
  readonly confirmandoDesligar = signal(false);
  readonly confirmandoRemoverToken = signal(false);
  readonly mensagem = signal('');
  readonly erro = signal('');
  readonly teste = signal<ResultadoTesteEmail | null>(null);

  readonly ocupado = computed(() => this.salvando() || this.testando());

  /**
   * Usuário que vai para a API: o próprio endereço quando "igual ao endereço" está marcado, a não ser que
   * o servidor IMAP esteja em branco (sem leitura IMAP, só o Email Worker).
   */
  readonly usuarioEfetivo = computed(() => {
    if (this.usuarioIgual()) {
      if (this.host().trim() === '') {
        return '';
      }
      return this.endereco().trim();
    }
    return this.usuario().trim();
  });

  /** Como fica o endereço de uma rede (local+código@domínio). */
  readonly exemploRede = computed(() => exemploEnderecoRede(this.endereco()));

  /** O endereço base mudou em relação ao que está valendo (muda o de todas as redes). */
  readonly mudouEndereco = computed(() => {
    const atual = this.carregada();
    if (!atual || !atual.configurada) {
      return false;
    }
    const novo = this.endereco().trim().toLowerCase();
    return novo !== '' && novo !== atual.endereco.trim().toLowerCase();
  });

  /** Servidor ou usuário diferente do que está valendo: a senha gravada não serve. */
  readonly mudouCaixa = computed(() => {
    const atual = this.carregada();
    if (!atual || !atual.configurada) {
      return false;
    }
    const host = this.host().trim().toLowerCase();
    const usuario = this.usuarioEfetivo().toLowerCase();
    if (host === '' && usuario === '') {
      return false;
    }
    return host !== atual.host.trim().toLowerCase() || usuario !== atual.usuario.trim().toLowerCase();
  });

  readonly placeholderSenha = computed(() => {
    const atual = this.carregada();
    if (atual && atual.senhaInformada && !this.mudouCaixa()) {
      return 'Em branco = mantém a gravada';
    }
    return '';
  });

  readonly placeholderToken = computed(() => {
    if (this.carregada()?.tokenEntradaInformado) {
      return 'Em branco = mantém o gravado';
    }
    return 'Use Gerar token';
  });

  constructor() {
    this.urlPrevisio = this.previsio.urlEntradaCaixaPrevisio().replace(/\/api\/caixa-previsio\/entrada$/, '');
    this.carregar();
  }

  /** 48 caracteres hexadecimais aleatórios, gerados no navegador. */
  gerarToken(): void {
    const bytes = new Uint8Array(24);
    crypto.getRandomValues(bytes);
    this.token.set(Array.from(bytes, b => b.toString(16).padStart(2, '0')).join(''));
  }

  /** Apaga só o token: manda a caixa como está gravada, sem o que foi digitado no formulário. */
  removerToken(): void {
    const atual = this.carregada();
    if (!atual) {
      return;
    }
    const dados: DadosCaixaPrevisio = {
      endereco: atual.endereco,
      host: atual.host,
      porta: atual.porta,
      ssl: atual.ssl,
      usuario: atual.usuario,
      removerTokenEntrada: true
    };
    this.gravar(dados, 'Token do Email Worker removido. A caixa segue só com a leitura IMAP.');
  }

  testar(): void {
    this.limparAvisos();
    this.testando.set(true);
    this.previsio.testarCaixaPrevisio(this.dados()).subscribe({
      next: resultado => {
        this.testando.set(false);
        this.teste.set(resultado);
      },
      error: resposta => {
        this.testando.set(false);
        this.erro.set(mensagemDaApi(resposta, 'Não foi possível testar a caixa.'));
      }
    });
  }

  salvar(): void {
    this.gravar(this.dados(), 'Caixa do Previsio salva. Já vale para o Email Worker e para a próxima leitura.');
  }

  desligar(): void {
    const vazio: DadosCaixaPrevisio = { endereco: '', host: '', porta: 993, ssl: true, usuario: '' };
    this.gravar(vazio, 'Caixa do Previsio desligada.');
  }

  private gravar(dados: DadosCaixaPrevisio, texto: string): void {
    this.limparAvisos();
    this.salvando.set(true);
    this.previsio.salvarCaixaPrevisio(dados).subscribe({
      next: caixa => {
        this.salvando.set(false);
        this.confirmandoDesligar.set(false);
        this.confirmandoRemoverToken.set(false);
        this.preencher(caixa);
        this.mensagem.set(texto);
      },
      error: resposta => {
        this.salvando.set(false);
        this.erro.set(mensagemDaApi(resposta, 'Não foi possível salvar a caixa do Previsio.'));
      }
    });
  }

  private dados(): DadosCaixaPrevisio {
    const dados: DadosCaixaPrevisio = {
      endereco: this.endereco().trim(),
      host: this.host().trim(),
      porta: Number(this.porta()) || 0,
      ssl: this.ssl(),
      usuario: this.usuarioEfetivo()
    };
    if (this.senha() !== '') {
      dados.senha = this.senha();
    }
    if (this.token().trim() !== '') {
      dados.tokenEntrada = this.token().trim();
    }
    return dados;
  }

  private carregar(): void {
    this.previsio.obterCaixaPrevisio().subscribe({
      next: caixa => this.preencher(caixa),
      error: resposta => this.erro.set(mensagemDaApi(resposta, 'Não foi possível carregar a caixa do Previsio.'))
    });
  }

  private preencher(caixa: CaixaPrevisioConfiguracao): void {
    this.carregada.set(caixa);
    this.endereco.set(caixa.endereco);
    this.host.set(caixa.host);
    this.porta.set(caixa.porta);
    this.ssl.set(caixa.ssl);
    this.usuario.set(caixa.usuario);
    this.usuarioIgual.set(caixa.usuario === '' || caixa.usuario.toLowerCase() === caixa.endereco.toLowerCase());
    this.senha.set('');
    this.token.set('');
  }

  private limparAvisos(): void {
    this.mensagem.set('');
    this.erro.set('');
    this.teste.set(null);
  }
}

/** local+código@domínio, como o Previsio monta para cada rede; nulo sem um endereço com @. */
export function exemploEnderecoRede(endereco: string): string | null {
  const texto = endereco.trim().toLowerCase();
  const arroba = texto.indexOf('@');
  if (arroba <= 0 || arroba === texto.length - 1) {
    return null;
  }
  return texto.substring(0, arroba) + '+código' + texto.substring(arroba);
}
