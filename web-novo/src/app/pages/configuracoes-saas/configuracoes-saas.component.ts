import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';

import { mensagemDaApi } from '../../core/mensagem-erro';
import {
  ConfiguracoesSaas,
  DadosAsaas,
  DadosSmtp,
  DadosWhatsApp,
  ResultadoTesteEmail
} from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../../shared/carregando.directive';
import { SecaoEntradaNotasComponent } from './secao-entrada-notas.component';

type Secao = 'smtp' | 'asaas' | 'cobranca' | 'whatsApp';

const MANTEM_A_GRAVADA = 'Em branco = mantém a gravada';

/** Situação de um cartão da tela: gravando, testando, avisos e a confirmação de desligar. */
export class EstadoSecao {
  readonly salvando = signal(false);
  readonly testando = signal(false);
  readonly confirmandoDesligar = signal(false);
  readonly mensagem = signal('');
  readonly erro = signal('');
  readonly teste = signal<ResultadoTesteEmail | null>(null);
  readonly ocupado = computed(() => this.salvando() || this.testando());

  limpar(): void {
    this.mensagem.set('');
    this.erro.set('');
    this.teste.set(null);
  }
}

/**
 * Configurações do SaaS (só o admin da Soft.IO): entrada de notas (caixa do Previsio e Email Worker),
 * e-mail de saída, cobrança pelo Asaas, prazos do bloqueio e WhatsApp. Cada cartão salva sozinho e vale na hora, por cima do appsettings e das
 * variáveis de ambiente; cartão nunca salvo continua com a configuração do servidor.
 * Senhas e chaves entram, mas nunca voltam: em branco mantém a gravada.
 */
@Component({
  selector: 'app-configuracoes-saas',
  imports: [DatePipe, NgTemplateOutlet, FormsModule, CarregandoDirective, SecaoEntradaNotasComponent],
  template: `
    <ng-template #origem let-secao let-variaveis="variaveis">
      @if (secao.origem === 'Servidor') {
        <p class="pv-configuracoes-saas__origem" title="Ao salvar aqui, passa a valer esta tela.">
          <i class="material-icons" aria-hidden="true">dns</i>
          Valendo a configuração do servidor ({{ variaveis }})
        </p>
      } @else if (secao.origem === 'Tela' && secao.alteradaEm) {
        <p class="pv-configuracoes-saas__origem">
          <i class="material-icons" aria-hidden="true">history</i>
          Salva nesta tela em {{ secao.alteradaEm | date:'dd/MM/yyyy HH:mm' }}
        </p>
      }
    </ng-template>

    <ng-template #avisos let-estado>
      @if (estado.mensagem()) {
        <div class="alert alert-success" role="status"><span>{{ estado.mensagem() }}</span></div>
      }
      @if (estado.erro()) {
        <div class="alert alert-danger" role="alert"><span>{{ estado.erro() }}</span></div>
      }
      @if (estado.teste(); as t) {
        <div class="alert" [class.alert-success]="t.conectou" [class.alert-danger]="!t.conectou" role="status">
          <span>{{ t.mensagem }}</span>
        </div>
      }
    </ng-template>

    <div class="main-content">
      <div class="container-fluid">
        <div class="pv-config">
          <div class="pv-pagina__cabecalho">
            <div>
              <h1 class="pv-pagina__titulo">Configurações do SaaS</h1>
              <p class="pv-pagina__subtitulo">Serviços que o Previsio usa para todas as redes. Cada seção salva sozinha e vale na hora.</p>
            </div>
          </div>
          @if (erroCarga()) {
            <div class="alert alert-danger" role="alert"><span>{{ erroCarga() }}</span></div>
          }
          <!-- Entrada de notas: carrega e salva sozinha (a caixa do Previsio) -->
          <app-secao-entrada-notas />
          @if (carregadas(); as c) {
            <!-- E-mail de saída -->
            <section class="pv-secao" id="secao-smtp">
              <div class="pv-secao__cabecalho">
                <h2 class="pv-card__titulo">
                  E-mail de saída
                  <span class="badge ml-1" [class.badge-success]="c.smtp.configurada" [class.badge-default]="!c.smtp.configurada">
                    {{ c.smtp.configurada ? 'Ligado' : 'Desligado' }}
                  </span>
                </h2>
                <p class="pv-card__descricao">Convites, troca de senha, resumos semanais e alertas por e-mail.</p>
                <ng-container *ngTemplateOutlet="origem; context: { $implicit: c.smtp, variaveis: 'Smtp__*' }"></ng-container>
              </div>
              <div class="card pv-secao__card">
                <form (ngSubmit)="salvarSmtp()">
                  <div class="card-body">
                    <ng-container *ngTemplateOutlet="avisos; context: { $implicit: smtp }"></ng-container>
                    <div class="pv-configuracoes-saas__campos">
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="smtp-host">Servidor SMTP</label>
                        <input id="smtp-host" type="text" class="pv-campo pv-campo--texto" name="host" autocomplete="off"
                               maxlength="200" placeholder="smtp.gmail.com" [(ngModel)]="smtpHost">
                      </div>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="smtp-porta">Porta</label>
                        <div class="pv-configuracoes-saas__linha">
                          <input id="smtp-porta" type="number" min="1" max="65535"
                                 class="pv-campo pv-campo--texto pv-configuracoes-saas__numero" name="porta" [(ngModel)]="smtpPorta">
                          <label class="pv-configuracoes-saas__opcao">
                            <input id="smtp-ssl" type="checkbox" name="ssl" [(ngModel)]="smtpSsl"> SSL (porta 465)
                          </label>
                        </div>
                      </div>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="smtp-usuario">Usuário</label>
                        <input id="smtp-usuario" type="text" class="pv-campo pv-campo--texto" name="usuario" autocomplete="off"
                               maxlength="200" [(ngModel)]="smtpUsuario">
                      </div>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="smtp-senha">Senha</label>
                        <input id="smtp-senha" type="password" class="pv-campo pv-campo--texto" name="senha" autocomplete="new-password"
                               [placeholder]="smtpPlaceholderSenha()" [(ngModel)]="smtpSenha">
                      </div>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="smtp-remetente">E-mail do remetente</label>
                        <input id="smtp-remetente" type="email" class="pv-campo pv-campo--texto" name="remetente" autocomplete="off"
                               maxlength="200" [(ngModel)]="smtpRemetente">
                      </div>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="smtp-nome">Nome do remetente</label>
                        <input id="smtp-nome" type="text" class="pv-campo pv-campo--texto" name="nomeRemetente" autocomplete="off"
                               maxlength="100" placeholder="Previsio" [(ngModel)]="smtpNome">
                      </div>
                    </div>
                    @if (smtpMudouConta()) {
                      <p class="pv-configuracoes-saas__aviso">Servidor ou usuário diferente do gravado: informe a senha.</p>
                    }
                    <details class="pv-configuracoes-saas__ajuda">
                      <summary>Como preencher</summary>
                      <p>
                        No Gmail: servidor smtp.gmail.com, porta 587 sem SSL (STARTTLS) ou 465 com SSL, usuário e remetente iguais
                        à conta, e uma senha de app (Conta Google › Segurança › Senhas de app).
                      </p>
                      <p>O e-mail de teste vai para o seu e-mail de login, com os dados digitados (nada é gravado no teste).</p>
                    </details>
                  </div>
                  <div class="pv-formulario__acoes">
                    @if (smtp.confirmandoDesligar()) {
                      <span class="pv-configuracoes-saas__confirmar">Convites, troca de senha e resumos deixam de ser enviados. Confirma?</span>
                      <button type="button" class="btn btn-link" (click)="smtp.confirmandoDesligar.set(false)">Voltar</button>
                      <button type="button" class="btn btn-danger" [pvCarregando]="smtp.salvando()" [disabled]="smtp.ocupado()"
                              (click)="desligarSmtp()">Confirmar: desligar o e-mail</button>
                    } @else {
                      @if (c.smtp.configurada) {
                        <button type="button" class="btn btn-link pv-configuracoes-saas__desligar"
                                (click)="smtp.confirmandoDesligar.set(true)">Desligar o e-mail</button>
                      }
                      <button type="button" class="btn btn-secundario" (click)="testarSmtp()" [pvCarregando]="smtp.testando()"
                              [disabled]="smtp.ocupado()">Enviar e-mail de teste</button>
                      <button type="submit" class="btn btn-info" [pvCarregando]="smtp.salvando()" [disabled]="smtp.ocupado()">Salvar</button>
                    }
                  </div>
                </form>
              </div>
            </section>

            <!-- Asaas -->
            <section class="pv-secao" id="secao-asaas">
              <div class="pv-secao__cabecalho">
                <h2 class="pv-card__titulo">
                  Cobrança pelo Asaas
                  <span class="badge ml-1" [class.badge-success]="c.asaas.configurada" [class.badge-default]="!c.asaas.configurada">
                    {{ c.asaas.configurada ? (c.asaas.producao ? 'Produção' : 'Sandbox') : 'Desligada' }}
                  </span>
                </h2>
                <p class="pv-card__descricao">Assinatura mensal de cada rede: o Asaas manda a fatura e avisa quando ela é paga.</p>
                <ng-container *ngTemplateOutlet="origem; context: { $implicit: c.asaas, variaveis: 'Asaas__*' }"></ng-container>
              </div>
              <div class="card pv-secao__card">
                <form (ngSubmit)="salvarAsaas()">
                  <div class="card-body">
                    <ng-container *ngTemplateOutlet="avisos; context: { $implicit: asaas }"></ng-container>
                    <div class="pv-configuracoes-saas__campos">
                      <fieldset class="pv-configuracoes-saas__ambiente pv-configuracoes-saas__campo--largo">
                        <legend class="pv-rotulo">Ambiente</legend>
                        <label class="pv-configuracoes-saas__opcao">
                          <input id="asaas-sandbox" type="radio" name="ambiente" [value]="false" [(ngModel)]="asaasProducao"> Sandbox (testes)
                        </label>
                        <label class="pv-configuracoes-saas__opcao">
                          <input id="asaas-producao" type="radio" name="ambiente" [value]="true" [(ngModel)]="asaasProducao"> Produção
                        </label>
                      </fieldset>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="asaas-chave">Chave da API</label>
                        <input id="asaas-chave" type="password" class="pv-campo pv-campo--texto" name="apiKey" autocomplete="new-password"
                               [placeholder]="asaasPlaceholderChave()" [(ngModel)]="asaasApiKey">
                      </div>
                      <div class="pv-resumo__campo">
                        <div class="pv-configuracoes-saas__rotulo">
                          <label class="pv-rotulo" for="asaas-token">Token do webhook</label>
                          <button type="button" class="pv-configuracoes-saas__gerar" (click)="gerarToken()"
                                  [disabled]="asaas.ocupado()">Gerar token</button>
                        </div>
                        <input id="asaas-token" type="text" class="pv-campo pv-campo--texto" name="webhookToken" autocomplete="off"
                               maxlength="255" [placeholder]="asaasPlaceholderToken()" [(ngModel)]="asaasToken">
                      </div>
                      @if (c.asaas.urlWebhook; as url) {
                        <div class="pv-resumo__campo pv-configuracoes-saas__campo--largo">
                          <span class="pv-rotulo">Endereço do webhook</span>
                          <code class="pv-configuracoes-saas__url">{{ url }}</code>
                        </div>
                      }
                    </div>
                    @if (asaasMudouAmbiente()) {
                      <p class="pv-configuracoes-saas__aviso">
                        Trocar de ambiente exige a chave do ambiente novo: a chave do sandbox não serve na produção.
                      </p>
                    }
                    <details class="pv-configuracoes-saas__ajuda">
                      <summary>Como preencher</summary>
                      <p>A chave fica em Integrações › Chave de API no painel do Asaas. O teste só consulta (não cria nada).</p>
                      @if (c.asaas.urlWebhook) {
                        <p>
                          Em Integrações › Webhooks, cadastre o endereço do webhook com o mesmo token deste campo, para os eventos de
                          cobrança. Sem o webhook, os pagamentos não chegam ao Previsio.
                        </p>
                      } @else {
                        <p>Configure o endereço do site (Front__Url) no servidor para ver aqui o endereço do webhook.</p>
                      }
                    </details>
                  </div>
                  <div class="pv-formulario__acoes">
                    @if (asaas.confirmandoDesligar()) {
                      <span class="pv-configuracoes-saas__confirmar">Novas assinaturas não são criadas e o webhook passa a ser recusado. Confirma?</span>
                      <button type="button" class="btn btn-link" (click)="asaas.confirmandoDesligar.set(false)">Voltar</button>
                      <button type="button" class="btn btn-danger" [pvCarregando]="asaas.salvando()" [disabled]="asaas.ocupado()"
                              (click)="desligarAsaas()">Confirmar: desligar a cobrança</button>
                    } @else {
                      @if (c.asaas.configurada) {
                        <button type="button" class="btn btn-link pv-configuracoes-saas__desligar"
                                (click)="asaas.confirmandoDesligar.set(true)">Desligar a cobrança</button>
                      }
                      <button type="button" class="btn btn-secundario" (click)="testarAsaas()" [pvCarregando]="asaas.testando()"
                              [disabled]="asaas.ocupado()">Testar a chave</button>
                      <button type="submit" class="btn btn-info" [pvCarregando]="asaas.salvando()" [disabled]="asaas.ocupado()">Salvar</button>
                    }
                  </div>
                </form>
              </div>
            </section>

            <!-- Prazos da cobrança -->
            <section class="pv-secao" id="secao-cobranca">
              <div class="pv-secao__cabecalho">
                <h2 class="pv-card__titulo">Prazos da cobrança</h2>
                <p class="pv-card__descricao">Quando a rede com fatura vencida para de ser processada, e até quando ainda consulta.</p>
                <ng-container *ngTemplateOutlet="origem; context: { $implicit: c.cobranca, variaveis: 'Cobranca__*' }"></ng-container>
              </div>
              <div class="card pv-secao__card">
                <form (ngSubmit)="salvarCobranca()">
                  <div class="card-body">
                    <ng-container *ngTemplateOutlet="avisos; context: { $implicit: cobranca }"></ng-container>
                    <div class="pv-configuracoes-saas__campos">
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="cobranca-tolerancia">Tolerância (dias)</label>
                        <input id="cobranca-tolerancia" type="number" min="1" max="60"
                               class="pv-campo pv-campo--texto pv-configuracoes-saas__numero" name="tolerancia" [(ngModel)]="diasTolerancia">
                        <span class="pv-configuracoes-saas__dica">Com fatura vencida, antes de parar (1 a 60)</span>
                      </div>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="cobranca-leitura">Somente leitura (dias)</label>
                        <input id="cobranca-leitura" type="number" min="1" max="365"
                               class="pv-campo pv-campo--texto pv-configuracoes-saas__numero" name="somenteLeitura" [(ngModel)]="diasSomenteLeitura">
                        <span class="pv-configuracoes-saas__dica">Bloqueada, ainda entra para consultar (1 a 365)</span>
                      </div>
                    </div>
                    <details class="pv-configuracoes-saas__ajuda">
                      <summary>Como funciona</summary>
                      <p>
                        Tolerância: dias com fatura vencida antes de a rede sair da leitura de notas e do lançamento no Bling.
                        Somente leitura: dias em que a rede bloqueada ainda entra para consultar; depois disso, você é avisado.
                      </p>
                    </details>
                  </div>
                  <div class="pv-formulario__acoes">
                    <button type="submit" class="btn btn-info" [pvCarregando]="cobranca.salvando()" [disabled]="cobranca.ocupado()">Salvar</button>
                  </div>
                </form>
              </div>
            </section>

            <!-- WhatsApp -->
            <section class="pv-secao" id="secao-whatsapp">
              <div class="pv-secao__cabecalho">
                <h2 class="pv-card__titulo">
                  WhatsApp
                  <span class="badge ml-1" [class.badge-success]="c.whatsApp.configurada" [class.badge-default]="!c.whatsApp.configurada">
                    {{ c.whatsApp.configurada ? 'Ligado' : 'Desligado' }}
                  </span>
                </h2>
                <p class="pv-card__descricao">Alertas de vencimento pelo WhatsApp do Previsio (Evolution API).</p>
                <ng-container *ngTemplateOutlet="origem; context: { $implicit: c.whatsApp, variaveis: 'WhatsApp__*' }"></ng-container>
              </div>
              <div class="card pv-secao__card">
                <form (ngSubmit)="salvarWhatsApp()">
                  <div class="card-body">
                    <ng-container *ngTemplateOutlet="avisos; context: { $implicit: whatsApp }"></ng-container>
                    <div class="pv-configuracoes-saas__campos">
                      <div class="pv-resumo__campo pv-configuracoes-saas__campo--largo">
                        <label class="pv-rotulo" for="whatsapp-url">Endereço da Evolution API</label>
                        <input id="whatsapp-url" type="url" class="pv-campo pv-campo--texto" name="baseUrl" autocomplete="off"
                               maxlength="200" placeholder="http://evolution:8080" [(ngModel)]="whatsAppUrl">
                      </div>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="whatsapp-chave">Chave (AUTHENTICATION_API_KEY)</label>
                        <input id="whatsapp-chave" type="password" class="pv-campo pv-campo--texto" name="apiKey" autocomplete="new-password"
                               [placeholder]="whatsAppPlaceholderChave()" [(ngModel)]="whatsAppApiKey">
                      </div>
                      <div class="pv-resumo__campo">
                        <label class="pv-rotulo" for="whatsapp-instancia">Instância</label>
                        <input id="whatsapp-instancia" type="text" class="pv-campo pv-campo--texto" name="instancia" autocomplete="off"
                               maxlength="100" [(ngModel)]="whatsAppInstancia">
                      </div>
                    </div>
                    @if (whatsAppMudouUrl()) {
                      <p class="pv-configuracoes-saas__aviso">Endereço diferente do gravado: informe a chave.</p>
                    }
                    <details class="pv-configuracoes-saas__ajuda">
                      <summary>Como preencher</summary>
                      <p>
                        Na mesma VPS, use o endereço pela rede interna (ex.: http://evolution:8080). A instância é a que está
                        conectada ao número do Previsio; o teste confere a chave e se o WhatsApp dela está conectado.
                      </p>
                    </details>
                  </div>
                  <div class="pv-formulario__acoes">
                    @if (whatsApp.confirmandoDesligar()) {
                      <span class="pv-configuracoes-saas__confirmar">Os alertas por WhatsApp param; o e-mail segue. Confirma?</span>
                      <button type="button" class="btn btn-link" (click)="whatsApp.confirmandoDesligar.set(false)">Voltar</button>
                      <button type="button" class="btn btn-danger" [pvCarregando]="whatsApp.salvando()" [disabled]="whatsApp.ocupado()"
                              (click)="desligarWhatsApp()">Confirmar: desligar o WhatsApp</button>
                    } @else {
                      @if (c.whatsApp.configurada) {
                        <button type="button" class="btn btn-link pv-configuracoes-saas__desligar"
                                (click)="whatsApp.confirmandoDesligar.set(true)">Desligar o WhatsApp</button>
                      }
                      <button type="button" class="btn btn-secundario" (click)="testarWhatsApp()" [pvCarregando]="whatsApp.testando()"
                              [disabled]="whatsApp.ocupado()">Testar conexão</button>
                      <button type="submit" class="btn btn-info" [pvCarregando]="whatsApp.salvando()" [disabled]="whatsApp.ocupado()">Salvar</button>
                    }
                  </div>
                </form>
              </div>
            </section>
          }
        </div>
      </div>
    </div>
  `
})
export class ConfiguracoesSaasComponent {
  private readonly previsio = inject(PrevisioService);

  readonly carregadas = signal<ConfiguracoesSaas | null>(null);
  readonly erroCarga = signal('');

  // E-mail de saída
  readonly smtp = new EstadoSecao();
  readonly smtpHost = signal('');
  readonly smtpPorta = signal<number | null>(587);
  readonly smtpSsl = signal(false);
  readonly smtpUsuario = signal('');
  readonly smtpSenha = signal('');
  readonly smtpRemetente = signal('');
  readonly smtpNome = signal('Previsio');

  /** Servidor ou usuário diferente do gravado: a senha gravada não serve. */
  readonly smtpMudouConta = computed(() => {
    const atual = this.carregadas()?.smtp;
    if (!atual || !atual.senhaInformada) {
      return false;
    }
    return !igual(this.smtpHost(), atual.host) || !igual(this.smtpUsuario(), atual.usuario);
  });

  readonly smtpPlaceholderSenha = computed(() => {
    const atual = this.carregadas()?.smtp;
    if (atual && atual.senhaInformada && !this.smtpMudouConta()) {
      return MANTEM_A_GRAVADA;
    }
    return '';
  });

  // Asaas
  readonly asaas = new EstadoSecao();
  readonly asaasProducao = signal(false);
  readonly asaasApiKey = signal('');
  readonly asaasToken = signal('');

  /** A chave gravada é de outro ambiente: precisa da chave nova. */
  readonly asaasMudouAmbiente = computed(() => {
    const atual = this.carregadas()?.asaas;
    if (!atual || !atual.apiKeyInformada) {
      return false;
    }
    return atual.producao !== this.asaasProducao();
  });

  readonly asaasPlaceholderChave = computed(() => {
    const atual = this.carregadas()?.asaas;
    if (atual && atual.apiKeyInformada && !this.asaasMudouAmbiente()) {
      return MANTEM_A_GRAVADA;
    }
    return '';
  });

  readonly asaasPlaceholderToken = computed(() => {
    const atual = this.carregadas()?.asaas;
    if (atual && atual.webhookTokenInformado) {
      return MANTEM_A_GRAVADA;
    }
    return '';
  });

  // Prazos da cobrança
  readonly cobranca = new EstadoSecao();
  readonly diasTolerancia = signal<number | null>(7);
  readonly diasSomenteLeitura = signal<number | null>(30);

  // WhatsApp
  readonly whatsApp = new EstadoSecao();
  readonly whatsAppUrl = signal('');
  readonly whatsAppApiKey = signal('');
  readonly whatsAppInstancia = signal('');

  /** Endereço diferente do gravado: a chave gravada não serve. */
  readonly whatsAppMudouUrl = computed(() => {
    const atual = this.carregadas()?.whatsApp;
    if (!atual || !atual.apiKeyInformada) {
      return false;
    }
    return !igual(semBarraNoFim(this.whatsAppUrl()), semBarraNoFim(atual.baseUrl));
  });

  readonly whatsAppPlaceholderChave = computed(() => {
    const atual = this.carregadas()?.whatsApp;
    if (atual && atual.apiKeyInformada && !this.whatsAppMudouUrl()) {
      return MANTEM_A_GRAVADA;
    }
    return '';
  });

  constructor() {
    this.previsio.obterConfiguracoesSaas().subscribe({
      next: configuracoes => {
        this.carregadas.set(configuracoes);
        this.preencher('smtp', configuracoes);
        this.preencher('asaas', configuracoes);
        this.preencher('cobranca', configuracoes);
        this.preencher('whatsApp', configuracoes);
      },
      error: resposta => this.erroCarga.set(mensagemDaApi(resposta, 'Não foi possível carregar as configurações do SaaS.'))
    });
  }

  // ---------- E-mail de saída ----------

  salvarSmtp(): void {
    this.gravar(this.smtp, this.previsio.salvarConfiguracaoSmtp(this.dadosSmtp()), 'smtp',
      'E-mail de saída salvo. Já vale para os próximos envios.');
  }

  testarSmtp(): void {
    this.testar(this.smtp, this.previsio.testarConfiguracaoSmtp(this.dadosSmtp()), 'Não foi possível testar o e-mail de saída.');
  }

  desligarSmtp(): void {
    const dados: DadosSmtp = {
      host: '', porta: 587, ssl: false, usuario: '', remetente: '', nomeRemetente: 'Previsio', desligar: true
    };
    this.gravar(this.smtp, this.previsio.salvarConfiguracaoSmtp(dados), 'smtp', 'E-mail de saída desligado.');
  }

  // ---------- Asaas ----------

  salvarAsaas(): void {
    this.gravar(this.asaas, this.previsio.salvarConfiguracaoAsaas(this.dadosAsaas()), 'asaas',
      'Cobrança pelo Asaas salva. Já vale para as próximas assinaturas e para o webhook.');
  }

  testarAsaas(): void {
    this.testar(this.asaas, this.previsio.testarConfiguracaoAsaas(this.dadosAsaas()), 'Não foi possível testar a chave do Asaas.');
  }

  desligarAsaas(): void {
    const dados: DadosAsaas = { producao: this.asaasProducao(), desligar: true };
    this.gravar(this.asaas, this.previsio.salvarConfiguracaoAsaas(dados), 'asaas', 'Cobrança pelo Asaas desligada.');
  }

  /** Token aleatório para o webhook: o mesmo vai no painel do Asaas. */
  gerarToken(): void {
    const bytes = new Uint8Array(24);
    crypto.getRandomValues(bytes);
    this.asaasToken.set(Array.from(bytes, b => b.toString(16).padStart(2, '0')).join(''));
  }

  // ---------- Prazos da cobrança ----------

  salvarCobranca(): void {
    const dados = {
      diasToleranciaInadimplencia: Number(this.diasTolerancia()) || 0,
      diasSomenteLeitura: Number(this.diasSomenteLeitura()) || 0
    };
    this.gravar(this.cobranca, this.previsio.salvarConfiguracaoCobranca(dados), 'cobranca',
      'Prazos da cobrança salvos. Valem a partir da próxima verificação.');
  }

  // ---------- WhatsApp ----------

  salvarWhatsApp(): void {
    this.gravar(this.whatsApp, this.previsio.salvarConfiguracaoWhatsApp(this.dadosWhatsApp()), 'whatsApp',
      'WhatsApp salvo. Já vale para os próximos alertas.');
  }

  testarWhatsApp(): void {
    this.testar(this.whatsApp, this.previsio.testarConfiguracaoWhatsApp(this.dadosWhatsApp()), 'Não foi possível testar o WhatsApp.');
  }

  desligarWhatsApp(): void {
    const dados: DadosWhatsApp = { baseUrl: '', instancia: '', desligar: true };
    this.gravar(this.whatsApp, this.previsio.salvarConfiguracaoWhatsApp(dados), 'whatsApp', 'WhatsApp desligado.');
  }

  // ---------- Apoio ----------

  // Grava um cartão; só os campos dele voltam do servidor (os outros cartões guardam o que foi digitado)
  private gravar(estado: EstadoSecao, pedido: Observable<ConfiguracoesSaas>, secao: Secao, texto: string): void {
    estado.limpar();
    estado.salvando.set(true);
    pedido.subscribe({
      next: configuracoes => {
        estado.salvando.set(false);
        estado.confirmandoDesligar.set(false);
        this.carregadas.set(configuracoes);
        this.preencher(secao, configuracoes);
        estado.mensagem.set(texto);
      },
      error: resposta => {
        estado.salvando.set(false);
        estado.erro.set(mensagemDaApi(resposta, 'Não foi possível salvar.'));
      }
    });
  }

  private testar(estado: EstadoSecao, pedido: Observable<ResultadoTesteEmail>, padrao: string): void {
    estado.limpar();
    estado.testando.set(true);
    pedido.subscribe({
      next: resultado => {
        estado.testando.set(false);
        estado.teste.set(resultado);
      },
      error: resposta => {
        estado.testando.set(false);
        estado.erro.set(mensagemDaApi(resposta, padrao));
      }
    });
  }

  private dadosSmtp(): DadosSmtp {
    const dados: DadosSmtp = {
      host: this.smtpHost().trim(),
      porta: Number(this.smtpPorta()) || 0,
      ssl: this.smtpSsl(),
      usuario: this.smtpUsuario().trim(),
      remetente: this.smtpRemetente().trim(),
      nomeRemetente: this.smtpNome().trim()
    };
    if (this.smtpSenha() !== '') {
      dados.senha = this.smtpSenha();
    }
    return dados;
  }

  private dadosAsaas(): DadosAsaas {
    const dados: DadosAsaas = { producao: this.asaasProducao() };
    if (this.asaasApiKey().trim() !== '') {
      dados.apiKey = this.asaasApiKey().trim();
    }
    if (this.asaasToken().trim() !== '') {
      dados.webhookToken = this.asaasToken().trim();
    }
    return dados;
  }

  private dadosWhatsApp(): DadosWhatsApp {
    const dados: DadosWhatsApp = {
      baseUrl: this.whatsAppUrl().trim(),
      instancia: this.whatsAppInstancia().trim()
    };
    if (this.whatsAppApiKey().trim() !== '') {
      dados.apiKey = this.whatsAppApiKey().trim();
    }
    return dados;
  }

  private preencher(secao: Secao, c: ConfiguracoesSaas): void {
    if (secao === 'smtp') {
      this.smtpHost.set(c.smtp.host);
      this.smtpPorta.set(c.smtp.porta);
      this.smtpSsl.set(c.smtp.ssl);
      this.smtpUsuario.set(c.smtp.usuario);
      this.smtpSenha.set('');
      this.smtpRemetente.set(c.smtp.remetente);
      this.smtpNome.set(c.smtp.nomeRemetente);
    } else if (secao === 'asaas') {
      this.asaasProducao.set(c.asaas.producao);
      this.asaasApiKey.set('');
      this.asaasToken.set('');
    } else if (secao === 'cobranca') {
      this.diasTolerancia.set(c.cobranca.diasToleranciaInadimplencia);
      this.diasSomenteLeitura.set(c.cobranca.diasSomenteLeitura);
    } else {
      this.whatsAppUrl.set(c.whatsApp.baseUrl);
      this.whatsAppApiKey.set('');
      this.whatsAppInstancia.set(c.whatsApp.instancia);
    }
  }
}

function igual(a: string, b: string): boolean {
  return a.trim().toLowerCase() === b.trim().toLowerCase();
}

function semBarraNoFim(texto: string): string {
  return texto.trim().replace(/\/+$/, '');
}
