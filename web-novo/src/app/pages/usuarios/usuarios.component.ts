import { Component, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { avisarCamposPreenchidos } from '../../core/campos-preenchidos';
import { ClientesService } from '../../core/clientes.service';
import { mensagemDaApi } from '../../core/mensagem-erro';
import { AlteracaoUsuario, NovoUsuario, PERFIL_ADMIN, PERFIL_CLIENTE, PERFIL_GESTOR, Usuario, rotuloPerfil } from '../../core/previsio.models';
import { SessaoService } from '../../core/sessao.service';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../../shared/carregando.directive';
import { MenuAcoesComponent } from '../../shared/menu-acoes/menu-acoes.component';
import { TAMANHO_PAGINA_PADRAO, paginar } from '../../core/paginacao';
import { PaginacaoComponent } from '../../shared/paginacao/paginacao.component';
import { BuscaComponent } from '../../shared/busca/busca.component';
import { ColunaOrdenavelComponent } from '../../shared/coluna-ordenavel/coluna-ordenavel.component';
import { Ordenacao, alternarOrdenacao, combinaComBusca, ordenarLista } from '../../core/ordenacao';
import { BpoService } from '../../core/bpo.service';

/**
 * Cadastro de usuários. O admin vê todos e escolhe o cliente; o gestor vê e cadastra só os da
 * própria rede (Usuário ou Gestor). O mesmo formulário do topo cadastra um usuário novo ou,
 * depois de "Editar", altera nome, e-mail, perfil (entre Usuário e Gestor) e redefine a senha.
 * O cliente não muda depois do cadastro, e ninguém muda o próprio perfil.
 */
@Component({
  selector: 'app-usuarios',
  imports: [FormsModule, DatePipe, MenuAcoesComponent, CarregandoDirective, PaginacaoComponent, BuscaComponent, ColunaOrdenavelComponent],
  templateUrl: './usuarios.component.html'
})
export class UsuariosComponent {
  private readonly previsio = inject(PrevisioService);
  private readonly elemento = inject(ElementRef<HTMLElement>);
  private readonly injector = inject(Injector);

  private readonly sessao = inject(SessaoService);

  readonly perfilAdmin = PERFIL_ADMIN;
  readonly perfilCliente = PERFIL_CLIENTE;
  readonly perfilGestor = PERFIL_GESTOR;
  readonly rotuloPerfil = rotuloPerfil;
  // Admin vê todas as redes, a coluna Cliente e o perfil Administrador; o gestor, só a rede dele
  readonly ehAdmin = this.sessao.ehAdmin;
  readonly clientes = inject(ClientesService).lista;

  readonly usuarios = signal<Usuario[]>([]);

  // Paginação da tabela (a API devolve a lista inteira)
  readonly pagina = signal(1);
  readonly tamanhoPagina = signal(TAMANHO_PAGINA_PADRAO);
  // Caixa de busca e ordenação por coluna, aplicadas aqui (a API devolve a lista inteira)
  readonly busca = signal('');
  readonly ordenacao = signal<Ordenacao | null>({ coluna: 'nome', decrescente: false });
  readonly usuariosFiltrados = computed(() => {
    const termo = this.busca();
    return this.usuarios().filter(item => combinaComBusca(termo, [item.nome, item.email, this.nomeDoCliente(item)]));
  });
  readonly usuariosOrdenados = computed(() => ordenarLista(this.usuariosFiltrados(), this.ordenacao(), {
    nome: item => item.nome,
    email: item => item.email,
    perfil: item => rotuloPerfil(item.perfil),
    cliente: item => this.nomeDoCliente(item),
    situacao: item => item.ativo ? 0 : 1,
    acesso: item => item.ultimoAcessoEm
  }));
  readonly usuariosDaPagina = computed(() => paginar(this.usuariosOrdenados(), this.pagina(), this.tamanhoPagina()));
  readonly mensagem = signal('');
  readonly erro = signal('');

  // Campos do formulário (cadastro e edição)
  readonly nome = signal('');
  readonly email = signal('');
  readonly senha = signal('');
  readonly perfil = signal(PERFIL_CLIENTE);
  readonly clienteId = signal<number | null>(null);
  /** Rede BPO: o cliente final do usuário (nulo = usuário do BPO). */
  readonly clienteFinalId = signal<number | null>(null);
  /** Modo BPO: lista dos clientes finais da rede aberta (rede comum não vê o campo). */
  protected readonly bpo = inject(BpoService);
  /**
   * O campo "Cliente final" aparece na rede BPO aberta, para o perfil Usuário (o usuário de cliente
   * final só consulta). Para o admin, só quando o cadastro é na rede aberta no topo.
   */
  readonly mostrarClienteFinal = computed(() => {
    if (!this.bpo.ativo() || this.perfil() !== PERFIL_CLIENTE) {
      return false;
    }
    if (this.ehAdmin()) {
      return this.clienteId() !== null && this.clienteId() === this.sessao.clienteId();
    }
    return true;
  });
  /** Equipe do BPO: vê todos os clientes finais (padrão) ou só os da carteira. */
  readonly soCarteira = signal(false);
  readonly carteira = signal<number[]>([]);
  /** O campo "Acesso" é da equipe do BPO: some para gestor e para usuário de cliente final. */
  readonly mostrarCarteira = computed(() => this.mostrarClienteFinal() && this.clienteFinalId() === null);
  readonly enviando = signal(false);

  // Usuário sendo alterado no formulário; null = cadastro de um novo
  readonly editando = signal<Usuario | null>(null);

  // O formulário fica fechado e abre em "+ Novo usuário" ou "Editar"
  readonly formularioAberto = signal(false);

  // Ações por linha
  readonly processandoId = signal<number | null>(null);

  private readonly cartaoFormulario = viewChild<ElementRef<HTMLElement>>('cartaoFormulario');
  private readonly campoNome = viewChild<ElementRef<HTMLInputElement>>('campoNome');

  constructor() {
    this.carregar();
    afterNextRender(() => avisarCamposPreenchidos(this.elemento.nativeElement));
  }

  carregar(): void {
    this.previsio.listarUsuarios().subscribe({
      next: usuarios => this.usuarios.set(usuarios),
      error: resposta => this.erro.set(mensagemDaApi(resposta, 'Não foi possível carregar os usuários.'))
    });
  }

  nomeDoCliente(usuario: Usuario): string {
    if (usuario.clienteId === null) {
      return '—';
    }
    const cliente = this.clientes().find(item => item.id === usuario.clienteId);
    if (cliente) {
      return cliente.nome;
    }
    return 'Cliente ' + usuario.clienteId;
  }

  nomesDaCarteira(usuario: Usuario): string {
    const ids = usuario.carteira ?? [];
    // Para o admin, a lista de clientes finais é a da rede aberta: nas outras, só a quantidade
    const nomes = this.bpo.clientesFinais().filter(item => ids.includes(item.id)).map(item => item.nome);
    if (nomes.length === ids.length && nomes.length > 0) {
      return nomes.join(', ');
    }
    return ids.length + (ids.length === 1 ? ' cliente final' : ' clientes finais');
  }

  marcarNaCarteira(clienteFinalId: number, evento: Event): void {
    const marcado = (evento.target as HTMLInputElement).checked;
    const outros = this.carteira().filter(id => id !== clienteFinalId);
    if (marcado) {
      this.carteira.set([...outros, clienteFinalId]);
      return;
    }
    this.carteira.set(outros);
  }

  /** Falta escolher algum cliente final para a carteira ligada. */
  private carteiraVazia(): boolean {
    if (this.mostrarCarteira() && this.soCarteira() && this.carteira().length === 0) {
      this.erro.set('Escolha ao menos um cliente final para a carteira.');
      return true;
    }
    return false;
  }

  trocarPerfil(perfil: string): void {
    // O "change" disparado por avisarCamposPreenchidos chega aqui com o mesmo perfil;
    // sem esta saída, um chamava o outro sem parar (mais de mil eventos por segundo)
    if (perfil === this.perfil()) {
      return;
    }
    this.perfil.set(perfil);
    // O campo do cliente aparece ou some conforme o perfil
    avisarCamposPreenchidos(this.elemento.nativeElement);
  }

  /** Envio do formulário: altera o usuário em edição ou cadastra um novo. */
  salvar(): void {
    const usuario = this.editando();
    if (usuario !== null) {
      this.salvarEdicao(usuario);
    } else {
      this.adicionar();
    }
  }

  adicionar(): void {
    const nome = this.nome().trim();
    const email = this.email().trim();
    const senha = this.senha();
    const perfil = this.perfil();

    if (nome === '' || email === '' || senha === '') {
      this.erro.set('Informe o nome, o e-mail e a senha.');
      return;
    }
    let clienteId: number | null = null;
    if (perfil !== PERFIL_ADMIN) {
      if (this.ehAdmin()) {
        clienteId = this.clienteId();
        if (clienteId === null) {
          this.erro.set('Escolha o cliente do usuário.');
          return;
        }
      } else {
        // O gestor cadastra sempre na própria rede
        clienteId = this.sessao.clienteId();
      }
    }

    if (this.carteiraVazia()) {
      return;
    }

    const dados: NovoUsuario = { nome: nome, email: email, senha: senha, perfil: perfil, clienteId: clienteId };
    if (this.mostrarClienteFinal() && this.clienteFinalId() !== null) {
      dados.clienteFinalId = this.clienteFinalId();
    }
    if (this.mostrarCarteira() && this.soCarteira()) {
      dados.soCarteira = true;
      dados.carteira = this.carteira();
    }
    this.limparAvisos();
    this.enviando.set(true);
    this.previsio.criarUsuario(dados).subscribe({
      next: usuario => {
        this.enviando.set(false);
        const lista = [...this.usuarios(), usuario];
        lista.sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'));
        this.usuarios.set(lista);
        this.nome.set('');
        this.email.set('');
        this.senha.set('');
        this.soCarteira.set(false);
        this.carteira.set([]);
        // A lista de clientes finais mostra quem está sem operador
        this.bpo.carregar();
        this.mensagem.set('Usuário cadastrado. Passe a senha provisória a ele.');
      },
      error: resposta => {
        this.enviando.set(false);
        this.erro.set(mensagemDaApi(resposta, 'Não foi possível cadastrar o usuário.'));
      }
    });
  }

  alternarAtivo(usuario: Usuario): void {
    let sucesso = 'Usuário ativado.';
    if (usuario.ativo) {
      sucesso = 'Usuário desativado. As sessões abertas dele foram encerradas.';
    }
    this.alterar(usuario, { ativo: !usuario.ativo }, sucesso);
  }

  // ---------- formulário do topo: novo usuário ou edição ----------

  /** "+ Novo usuário": abre o formulário vazio e leva o foco ao nome. */
  abrirNovo(): void {
    this.limparAvisos();
    this.limparFormulario();
    this.formularioAberto.set(true);
    this.focarFormulario();
  }

  private focarFormulario(): void {
    afterNextRender(() => {
      const cartao = this.cartaoFormulario();
      if (cartao) {
        cartao.nativeElement.scrollIntoView({ block: 'start' });
      }
      const campo = this.campoNome();
      if (campo) {
        campo.nativeElement.focus({ preventScroll: true });
      }
    }, { injector: this.injector });
  }

  /** Preenche o formulário com o usuário e leva a tela até ele. */
  editar(usuario: Usuario): void {
    this.limparAvisos();
    this.editando.set(usuario);
    this.nome.set(usuario.nome);
    this.email.set(usuario.email);
    this.senha.set('');
    this.perfil.set(usuario.perfil);
    this.clienteId.set(usuario.clienteId);
    this.clienteFinalId.set(usuario.clienteFinalId ?? null);
    this.soCarteira.set(usuario.soCarteira === true);
    this.carteira.set([...(usuario.carteira ?? [])]);
    this.formularioAberto.set(true);
    this.focarFormulario();
  }

  /** O próprio usuário logado: não muda o próprio perfil nem se desativa. */
  ehOProprio(usuario: Usuario): boolean {
    const logado = this.sessao.usuario();
    return logado !== null && logado.id === usuario.id;
  }

  /** Na edição, o perfil só troca entre Usuário e Gestor, e nunca o próprio. */
  readonly perfilTravado = computed(() => {
    const usuario = this.editando();
    if (usuario === null) {
      return false;
    }
    return usuario.perfil === PERFIL_ADMIN || this.ehOProprio(usuario);
  });

  estaEditando(usuario: Usuario): boolean {
    const editando = this.editando();
    return editando !== null && editando.id === usuario.id;
  }

  cancelarEdicao(): void {
    this.limparFormulario();
  }

  private salvarEdicao(usuario: Usuario): void {
    const nome = this.nome().trim();
    const email = this.email().trim();
    if (nome === '' || email === '') {
      this.erro.set('Informe o nome e o e-mail do usuário.');
      return;
    }

    const dados: AlteracaoUsuario = { nome: nome };
    if (email.toLowerCase() !== usuario.email.toLowerCase()) {
      dados.email = email;
    }
    if (!this.perfilTravado() && this.perfil() !== usuario.perfil) {
      dados.perfil = this.perfil();
    }
    const clienteFinalAntes = usuario.clienteFinalId ?? null;
    let clienteFinalDepois: number | null = null;
    if (this.mostrarClienteFinal()) {
      clienteFinalDepois = this.clienteFinalId();
    }
    if (clienteFinalDepois !== clienteFinalAntes) {
      // 0 = passa a ser usuário do BPO
      dados.clienteFinalId = clienteFinalDepois ?? 0;
    }
    if (this.carteiraVazia()) {
      return;
    }
    if (this.mostrarCarteira()) {
      const ligada = this.soCarteira();
      const antes = [...(usuario.carteira ?? [])].sort().join(',');
      const depois = [...this.carteira()].sort().join(',');
      if (ligada !== (usuario.soCarteira === true) || (ligada && antes !== depois)) {
        dados.soCarteira = ligada;
        if (ligada) {
          dados.carteira = this.carteira();
        }
      }
    }
    let sucesso = 'Usuário alterado.';
    // Senha em branco mantém a atual
    if (this.senha() !== '') {
      dados.novaSenha = this.senha();
      sucesso = 'Usuário alterado. Senha redefinida: as sessões abertas dele foram encerradas.';
    }
    this.alterar(usuario, dados, sucesso);
  }

  private alterar(usuario: Usuario, dados: AlteracaoUsuario, sucesso: string): void {
    this.limparAvisos();
    this.processandoId.set(usuario.id);
    this.previsio.alterarUsuario(usuario.id, dados).subscribe({
      next: alterado => {
        this.processandoId.set(null);
        this.usuarios.set(this.usuarios().map(item => {
          if (item.id === alterado.id) {
            return alterado;
          }
          return item;
        }));
        // Salvou o formulário de edição: volta ao cadastro de um novo
        const editando = this.editando();
        if (editando !== null && editando.id === alterado.id) {
          if (dados.nome !== undefined) {
            this.limparFormulario();
          } else {
            this.editando.set(alterado);
          }
        }
        this.mensagem.set(sucesso);
      },
      error: resposta => {
        this.processandoId.set(null);
        this.erro.set(mensagemDaApi(resposta, 'Não foi possível alterar o usuário.'));
      }
    });
  }

  // Também fecha o formulário: depois de salvar ou cancelar a tela volta para a lista
  private limparFormulario(): void {
    this.formularioAberto.set(false);
    this.editando.set(null);
    this.nome.set('');
    this.email.set('');
    this.senha.set('');
    this.perfil.set(PERFIL_CLIENTE);
    this.clienteId.set(null);
    this.clienteFinalId.set(null);
    this.soCarteira.set(false);
    this.carteira.set([]);
  }

  private limparAvisos(): void {
    this.erro.set('');
    this.mensagem.set('');
  }

  /** Clique no cabeçalho: ordena pela coluna e volta para a primeira página. */
  ordenarPor(coluna: string): void {
    this.ordenacao.set(alternarOrdenacao(this.ordenacao(), coluna));
    this.pagina.set(1);
  }

  /** Nova busca volta para a primeira página. */
  mudarBusca(texto: string): void {
    this.busca.set(texto);
    this.pagina.set(1);
  }
}
