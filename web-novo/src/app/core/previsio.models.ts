export interface TotalSemana {
  inicio: string;
  fim: string;
  /** Saídas: contas a pagar em aberto da semana. */
  valor: number;
  /** Fluxo de caixa: contas a receber em aberto da semana e entradas - saídas. */
  entradas?: number;
  saldo?: number;
  /** Saldo inicial + entradas - saídas acumuladas até o fim da semana (sem o fluxo, entradas = 0). */
  saldoAcumulado?: number;
}

export interface TotalEmpresa {
  empresaId: number;
  nome: string;
  cnpj: string;
  quantidadeContas: number;
  valor: number;
  /** A receber no período (fluxo de caixa ligado). */
  valorReceber?: number;
  notasPendentes: number;
  valorNotasPendentes: number;
  proximoVencimento: string | null;
  valorProximoVencimento: number;
  ultimaSincronizacaoEm: string | null;
  /** Saldo bancário informado pela rede; null = não informado (a projeção da empresa parte de zero). */
  saldoInicial?: number | null;
  saldoInicialData?: string | null;
  saldoInicialInformado?: boolean;
  /** Texto pronto da API quando o saldo não foi informado; null quando foi. */
  avisoSaldoInicial?: string | null;
  /** Saldo inicial + a receber - a pagar no período, só desta empresa. */
  saldoAcumulado?: number;
}

export interface ResumoPainel {
  inicio: string;
  fim: string;
  totalPeriodo: number;
  quantidadeContas: number;
  totalSemanaAtual: number;
  notasPendentes: number;
  valorNotasPendentes: number;
  /** Contas em aberto no Bling com vencimento antes de hoje. */
  totalVencidas?: number;
  quantidadeVencidas?: number;
  /** Fluxo de caixa (contas a receber do Bling), quando a rede usa. */
  fluxoCaixaAtivo?: boolean;
  totalEntradasPeriodo?: number;
  quantidadeContasReceber?: number;
  saldoPeriodo?: number;
  totalReceberVencido?: number;
  quantidadeReceberVencido?: number;
  /** Soma dos saldos iniciais informados das empresas (as sem saldo entram como zero). */
  saldoInicial?: number;
  saldoInicialInformado?: boolean;
  empresasSemSaldoInicial?: number;
  /** Data comum dos saldos; null quando as datas diferem (cada empresa traz a sua) ou nenhuma informou. */
  saldoInicialData?: string | null;
  /** Texto pronto da API quando falta saldo inicial; null quando todas informaram. */
  avisoSaldoInicial?: string | null;
  /** Saldo inicial + entradas - saídas do período. */
  saldoAcumuladoFinal?: number;
  semanas: TotalSemana[];
  empresas: TotalEmpresa[];
  /** As notas pendentes que vencem primeiro (até 5); as demais ficam em Notas pendentes. */
  notasParaResolver?: NotaParaResolver[];
  /** Modo BPO sem filtro: só os totais de cada cliente final (os campos acima vêm vazios). */
  porClienteFinal?: boolean;
  clientesFinais?: TotalClienteFinal[];
  /** Com filtro: de qual cliente final é o painel. */
  clienteFinalId?: number | null;
  clienteFinalNome?: string | null;
  /** Saídas do período por categoria do Bling: as 6 maiores, Outras, Sem categoria e A conferir. */
  categorias?: TotalCategoria[];
  /** Saídas em aberto do período por grupo de forma de pagamento: primeiro o que precisa pagar. */
  formas?: TotalFormaPagamento[];
  totalPrecisaPagar?: number;
  quantidadePrecisaPagar?: number;
  /** O que sai sozinho da conta (débito automático). */
  totalSaiSozinho?: number;
  quantidadeSaiSozinho?: number;
}

/** grupo: 'boleto', 'pix', 'transferencia', 'cartao', 'dinheiro', 'debito-automatico', 'outras' ou 'sem'. */
export interface TotalFormaPagamento {
  grupo: string;
  nome: string;
  saiSozinho: boolean;
  valor: number;
  quantidade: number;
}

/**
 * tipo: 'categoria', 'outras', 'sem' (conferida no Bling, sem categoria), 'naoidentificada' (tem categoria
 * no Bling que não está na lista da empresa) ou 'conferir' (ainda não conferida).
 */
export interface TotalCategoria {
  nome: string;
  tipo: string;
  valor: number;
  quantidade: number;
}

/** Nota fora do Bling na lista do painel: ainda não entra na previsão. */
export interface NotaParaResolver {
  notaId: number;
  numero: string;
  empresaNome: string | null;
  fornecedorNome: string;
  valor: number;
  primeiroVencimento: string | null;
  status: string;
  mensagemErro: string | null;
}

export interface VencimentoDia {
  data: string;
  quantidade: number;
  valor: number;
}

export interface Nota {
  id: number;
  empresaId: number | null;
  empresaNome: string | null;
  numero: string;
  chaveAcesso: string;
  fornecedor: string;
  cnpjFornecedor: string;
  dataEmissao: string;
  valorTotal: number;
  primeiroVencimento: string | null;
  status: string;
  mensagemErro: string | null;
  recebidaEm: string;
  /**
   * Nome da empresa dona da caixa em que a nota chegou, quando não é a do CNPJ da nota
   * (o fornecedor mandou para o e-mail de outra loja). A nota vai pelo CNPJ; isto só avisa.
   */
  caixaDeOutraEmpresa?: string | null;
}

/** Preenchidos quando alguém marcou a nota como lançada manualmente no Bling. */
export interface ResolucaoManual {
  resolvidaManualmenteEm: string | null;
  resolvidaManualmentePor: string | null;
  observacaoResolucao: string | null;
}

export interface Empresa {
  id: number;
  nome: string;
  cnpj: string;
  erpConectado: boolean;
  /** Nome do ERP desta empresa nas telas ("Bling"), decidido pela API. */
  erpNome: string;
  /** Aplicativo privado criado na conta Bling desta empresa; null usa o da rede ou, sem ele, o padrão do Previsio. */
  erpClientId: string | null;
  /** O secret nunca volta da API, só se está cadastrado. */
  erpClientSecretCadastrado: boolean;
  /** De onde vem o aplicativo do Bling em uso. */
  origemAplicativoErp: OrigemAplicativoErp;
  /** Caixa de e-mail própria; sem ela, as notas chegam só pela caixa da rede. */
  emailProprio: boolean;
  imapHost: string;
  imapPorta: number;
  imapSsl: boolean;
  imapUsuario: string;
  /** A senha nunca volta da API, só se está cadastrada. */
  imapSenhaCadastrada: boolean;
  ultimaSincronizacaoEm: string | null;
  /** Certificado digital A1, para buscar na SEFAZ o XML das notas que chegam só em PDF. */
  certificadoCadastrado?: boolean;
  certificadoTitular?: string | null;
  certificadoValidoAte?: string | null;
  /** Busca completa na SEFAZ: ligada, última busca e o que aconteceu nela. */
  sefazBuscaAtiva?: boolean;
  sefazUltimaBuscaEm?: string | null;
  sefazSituacao?: string | null;
  uf?: string | null;
  /** Saldo bancário da empresa numa data (pode ser negativo); null = não informado. */
  saldoInicial?: number | null;
  saldoInicialData?: string | null;
  saldoInicialInformado?: boolean;
  ativo: boolean;
  /** Rede BPO: o cliente final dono do CNPJ (nulo = do próprio BPO). */
  clienteFinalId?: number | null;
  clienteFinalNome?: string | null;
}

/** Saldo inicial a gravar: data vazia = hoje. */
export interface SaldoInicial {
  valor: number;
  data: string | null;
}

export type OrigemAplicativoErp = 'Empresa' | 'Rede' | 'Padrao';

export const DESCRICAO_ORIGEM_APLICATIVO: Record<OrigemAplicativoErp, string> = {
  Empresa: 'Aplicativo próprio',
  Rede: 'Aplicativo da rede',
  Padrao: 'Aplicativo padrão'
};

/** Caixa de e-mail própria da empresa, no cadastro e na alteração. */
export interface EmailEmpresa {
  /** "" remove a caixa própria (na alteração). */
  imapHost?: string;
  imapPorta?: number;
  imapSsl?: boolean;
  imapUsuario?: string;
  /** Vazio ou ausente mantém a senha atual. */
  imapSenha?: string;
}

/** POST /api/clientes/{id}/empresas. Client ID e Secret são opcionais, mas vão juntos. */
export interface NovaEmpresa extends EmailEmpresa {
  nome: string;
  cnpj: string;
  erpClientId?: string;
  erpClientSecret?: string;
}

/** PUT /api/empresas/{id}: só os campos enviados mudam. O CNPJ não pode ser alterado. */
export interface AlteracaoEmpresa extends EmailEmpresa {
  nome?: string;
  ativo?: boolean;
  /** "" volta ao aplicativo da rede (ou ao padrão). Trocar o Client ID desconecta a empresa. */
  erpClientId?: string;
  /** Vazio ou ausente mantém o secret atual. */
  erpClientSecret?: string;
}

export interface Cliente {
  id: number;
  nome: string;
  imapHost: string;
  imapPorta: number;
  imapSsl: boolean;
  imapUsuario: string;
  /** Endereço para encaminhar as notas à caixa do Previsio (notas+código@...); nulo com a caixa desligada. Os imap* são da caixa legada. */
  enderecoNotas?: string | null;
  /** Aplicativo privado do Bling da rede, usado pelas empresas que não têm um próprio. */
  erpClientId: string | null;
  /** O secret nunca volta da API, só se está cadastrado. */
  erpClientSecretCadastrado: boolean;
  /** Nome do ERP nas telas da rede ("Bling"; "ERP" com empresas em ERPs diferentes), decidido pela API. */
  erpNome: string;
  /** Teste grátis: "EmTeste" com os dias que faltam (contando hoje) e o último dia; "TesteEncerrado" parou de processar. */
  contrato?: SituacaoContrato;
  testeUltimoDia?: string | null;
  diasRestantesTeste?: number | null;
  ativo: boolean;
  /** Modo BPO: a rede atende clientes finais. O uso vem só na lista do admin. */
  ehBpo?: boolean;
  usoBpo?: UsoBpo | null;
  /** Plano da rede (nulo = sem plano, sem limites). */
  planoId?: number | null;
  planoNome?: string | null;
  /** Por que a rede parou de ser processada: "TesteEncerrado", "Inadimplente" ou "Cancelada"; nulo = processando. */
  bloqueio?: 'TesteEncerrado' | 'Inadimplente' | 'Cancelada' | null;
  bloqueadaDesde?: string | null;
  /** Até quando a leitura é garantida depois do bloqueio; depois só o admin é avisado. Nada é apagado. */
  somenteLeituraAte?: string | null;
  exclusaoLiberada?: boolean;
  /** Uso acima do limite do plano (o que existe continua; novos cadastros são recusados). */
  avisoLimite?: string | null;
}

export type SituacaoContrato = 'Contratado' | 'EmTeste' | 'TesteEncerrado';

/** PUT /api/clientes/{id}: só os campos enviados mudam; a senha só troca se vier preenchida. */
export interface AlteracaoCliente {
  nome?: string;
  /** Liga ou desliga o modo BPO (só o admin). */
  ehBpo?: boolean;
  imapHost?: string;
  imapPorta?: number;
  imapSsl?: boolean;
  imapUsuario?: string;
  imapSenha?: string;
  /** "" remove o aplicativo da rede. Trocar o Client ID desconecta as empresas que usam o da rede. */
  erpClientId?: string;
  /** Vazio ou ausente mantém o secret atual. */
  erpClientSecret?: string;
  ativo?: boolean;
}

/** Cadastro de cliente (POST /api/clientes): a caixa de e-mail dedicada onde chegam as notas. */
export interface NovoCliente {
  nome: string;
  imapHost: string;
  imapPorta: number;
  imapSsl: boolean;
  imapUsuario: string;
  imapSenha: string;
  /** Opcionais: aplicativo privado do Bling da rede. Vão juntos ou nenhum. */
  erpClientId?: string;
  erpClientSecret?: string;
  /** Começa no teste grátis de 15 dias. */
  emTeste?: boolean;
}

/** POST /api/email/testar: dados da caixa digitados; sem senha e com clienteId usa a senha gravada da rede. */
export interface TesteEmail {
  imapHost: string;
  imapPorta: number;
  imapSsl: boolean;
  imapUsuario: string;
  imapSenha?: string;
  clienteId?: number;
}

/** Se o Previsio conseguiu entrar na caixa e, quando não, o motivo. */
export interface ResultadoTesteEmail {
  conectou: boolean;
  mensagem: string;
}

/**
 * GET/PUT /api/configuracoes-saas/caixa-previsio (só admin): a caixa única do Previsio, para onde as redes encaminham as
 * notas. Os e-mails chegam pelo Email Worker do Cloudflare (token) e/ou pela leitura IMAP. A senha e o
 * token nunca vêm: só se há um gravado.
 * origem: "Tela" (salva na tela), "Servidor" (CaixaPrevisio__* do servidor; a tela nunca foi salva)
 * ou "Nenhuma" (desligada).
 */
export interface CaixaPrevisioConfiguracao {
  endereco: string;
  host: string;
  porta: number;
  ssl: boolean;
  usuario: string;
  senhaInformada: boolean;
  configurada: boolean;
  leImap: boolean;
  tokenEntradaInformado: boolean;
  ultimaEntradaEm: string | null;
  origem: 'Tela' | 'Servidor' | 'Nenhuma';
  alteradaEm: string | null;
}

/**
 * Salvar ou testar a caixa do Previsio. Endereço, servidor e usuário vazios desligam; servidor e usuário
 * vazios com endereço = só o Email Worker. Senha e token vazios mantêm os gravados.
 */
export interface DadosCaixaPrevisio {
  endereco: string;
  host: string;
  porta: number;
  ssl: boolean;
  usuario: string;
  senha?: string;
  tokenEntrada?: string;
  removerTokenEntrada?: boolean;
}

/**
 * Cada seção de GET /api/configuracoes-saas (só admin). origem: "Tela" (salva na tela; vale por cima do
 * servidor), "Servidor" (appsettings ou variáveis de ambiente; a tela nunca foi salva) ou "Nenhuma".
 * Senhas e chaves nunca vêm: só se há uma gravada.
 */
export interface ConfiguracaoSecao {
  origem: 'Tela' | 'Servidor' | 'Nenhuma';
  alteradaEm: string | null;
  configurada: boolean;
}

/** E-mail de saída (convites, senha, resumo semanal, alertas). */
export interface ConfiguracaoSmtp extends ConfiguracaoSecao {
  host: string;
  porta: number;
  ssl: boolean;
  usuario: string;
  senhaInformada: boolean;
  remetente: string;
  nomeRemetente: string;
}

/** Cobrança recorrente pelo Asaas; urlWebhook é o endereço a cadastrar no painel do Asaas (nulo sem Front:Url). */
export interface ConfiguracaoAsaas extends ConfiguracaoSecao {
  baseUrl: string;
  producao: boolean;
  apiKeyInformada: boolean;
  webhookTokenInformado: boolean;
  urlWebhook: string | null;
}

/** Prazos do bloqueio por inadimplência. */
export interface ConfiguracaoCobranca extends ConfiguracaoSecao {
  diasToleranciaInadimplencia: number;
  diasSomenteLeitura: number;
}

/** WhatsApp pela Evolution API. */
export interface ConfiguracaoWhatsApp extends ConfiguracaoSecao {
  baseUrl: string;
  apiKeyInformada: boolean;
  instancia: string;
}

export interface ConfiguracoesSaas {
  smtp: ConfiguracaoSmtp;
  asaas: ConfiguracaoAsaas;
  cobranca: ConfiguracaoCobranca;
  whatsApp: ConfiguracaoWhatsApp;
}

/** Salvar ou testar o e-mail de saída. Senha vazia mantém a gravada (se servidor e usuário não mudarem). */
export interface DadosSmtp {
  host: string;
  porta: number;
  ssl: boolean;
  usuario: string;
  senha?: string;
  remetente: string;
  nomeRemetente: string;
  desligar?: boolean;
}

/** Salvar ou testar o Asaas. Chave vazia mantém a gravada (se o ambiente não mudar). */
export interface DadosAsaas {
  producao: boolean;
  apiKey?: string;
  webhookToken?: string;
  desligar?: boolean;
}

export interface DadosCobranca {
  diasToleranciaInadimplencia: number;
  diasSomenteLeitura: number;
}

/** Salvar ou testar o WhatsApp. Chave vazia mantém a gravada (se o endereço não mudar). */
export interface DadosWhatsApp {
  baseUrl: string;
  apiKey?: string;
  instancia: string;
  desligar?: boolean;
}

export const PERFIL_ADMIN = 'Admin';

export interface Usuario {
  id: number;
  // Vazio para o admin, que enxerga todos os clientes
  clienteId: number | null;
  nome: string;
  email: string;
  perfil: string;
  ativo: boolean;
  ultimoAcessoEm: string | null;
  /** Só no login e em /auth/eu: nome do ERP da rede nos textos do painel; nulo para o admin. */
  erpNome?: string | null;
  /** Usuário de um cliente final de BPO: só consulta as empresas desse cliente final. */
  clienteFinalId?: number | null;
  clienteFinalNome?: string | null;
  /** Só no login e em /auth/eu: a rede do usuário está no modo BPO. */
  redeBpo?: boolean;
  /** Idem: a equipe do BPO entra direto na fila do dia. */
  filaTelaInicial?: boolean;
  /** Só consulta (painel, dossiê, contas, notas): sem cadastro nem configuração. */
  somenteConsulta?: boolean;
  /** Equipe do BPO: só vê os clientes finais da carteira (a lista vem só no cadastro de usuários). */
  soCarteira?: boolean;
  carteira?: number[];
  /** Admin e Gestor informam o saldo inicial das empresas; o Cliente só vê (decidido pela API). */
  podeAlterarSaldoInicial?: boolean;
}

export const PERFIL_CLIENTE = 'Cliente';
// Responsável pela rede: cadastra e altera os usuários dela
export const PERFIL_GESTOR = 'Gestor';

/** Nome do perfil como aparece na tela. */
export function rotuloPerfil(perfil: string): string {
  if (perfil === PERFIL_ADMIN) {
    return 'Administrador';
  }
  if (perfil === PERFIL_GESTOR) {
    return 'Gestor';
  }
  return 'Usuário';
}

/** POST /api/usuarios. O cliente é obrigatório para Cliente e Gestor e fica vazio para Admin (o gestor sempre cadastra na própria rede). */
export interface NovoUsuario {
  nome: string;
  email: string;
  senha: string;
  perfil: string;
  clienteId: number | null;
  /** Rede BPO: usuário de um cliente final (perfil Cliente, só consulta). Vazio = do BPO. */
  clienteFinalId?: number | null;
  /** Rede BPO, equipe com perfil Cliente: vê só os clientes finais da carteira. */
  soCarteira?: boolean;
  carteira?: number[];
}

/** PUT /api/usuarios/{id}: só os campos enviados mudam. */
export interface AlteracaoUsuario {
  nome?: string;
  email?: string;
  // Só entre Cliente e Gestor
  perfil?: string;
  ativo?: boolean;
  novaSenha?: string;
  /** Rede BPO: muda o cliente final; 0 = passa a ser usuário do BPO. */
  clienteFinalId?: number;
  /** Rede BPO: false = vê todos os clientes finais; true = só os da carteira (a lista troca a anterior). */
  soCarteira?: boolean;
  carteira?: number[];
}

export interface RespostaLogin {
  token: string;
  expiraEm: string;
  usuario: Usuario;
}

/** Parcela da nota; erpContaPagarId vem preenchido depois que a conta a pagar foi criada no Bling. */
export interface ParcelaNota {
  numeroParcela: string;
  vencimento: string;
  valor: number;
  erpContaPagarId: number | null;
}

/** Nota lida do e-mail, lançada ou não no Bling (GET /api/clientes/{id}/notas). */
export interface NotaRecebida extends ResolucaoManual {
  id: number;
  empresaId: number | null;
  empresaNome: string | null;
  numero: string;
  serie: string;
  chaveAcesso: string;
  fornecedor: string;
  cnpjFornecedor: string;
  dataEmissao: string;
  valorTotal: number;
  primeiroVencimento: string | null;
  status: string;
  mensagemErro: string | null;
  recebidaEm: string;
  lancadaEm: string | null;
  /**
   * Categoria das contas da nota no Bling; nulo enquanto não foi lançada. categoriaTipo: 'categoria', 'sem',
   * 'conferir', 'naoidentificada' ou 'varias' (parcelas com categorias diferentes).
   */
  categoria?: string | null;
  categoriaTipo?: string | null;
  parcelas: ParcelaNota[];
  /**
   * Nome da empresa dona da caixa em que a nota chegou, quando não é a do CNPJ da nota
   * (o fornecedor mandou para o e-mail de outra loja). A nota vai pelo CNPJ; isto só avisa.
   */
  caixaDeOutraEmpresa?: string | null;
}

export interface PaginaNotas {
  itens: NotaRecebida[];
  total: number;
  pagina: number;
  tamanhoPagina: number;
}

/** E-mail com anexo que a leitura examinou e não virou nota (tela Saúde). */
export interface EmailIgnorado {
  id: number;
  clienteId: number;
  clienteNome: string;
  // "Caixa da rede" ou o nome da empresa dona da caixa
  caixa: string;
  remetente: string;
  assunto: string;
  enviadoEm: string | null;
  lidoEm: string;
  anexos: string;
  motivo: string;
  temPdf: boolean;
  // A nota do PDF já estava no Previsio (chegou por outro e-mail)
  notaFiscalId: number | null;
  numeroNota: string | null;
  podeTratar: boolean;
  tratadoEm: string | null;
  tratadoPor: string | null;
  resultadoTratamento: string | null;
}

export interface TratamentoEmailIgnorado {
  mensagem: string;
  email: EmailIgnorado;
}

/** Conta a pagar do Bling (lançada pelo Previsio ou à mão), na tela Contas a pagar. */
export interface ContaPagar {
  id: number;
  erpId: number;
  empresaId: number;
  empresaNome: string;
  vencimento: string;
  valor: number;
  situacao: number;
  situacaoTexto: string;
  vencida: boolean;
  fornecedor: string | null;
  // 'Previsio' (veio de nota lida do e-mail) ou 'Erp' (lançada direto no ERP)
  origem: string;
  notaFiscalId: number | null;
  numeroNota: string | null;
  numeroParcela: string | null;
  /** Nome da categoria no Bling; nulo = sem categoria ou ainda não conferida. */
  categoria?: string | null;
  /** Forma de pagamento no Bling; nulo = sem forma (ou fora da lista da empresa). */
  formaPagamento?: string | null;
  formaGrupo?: string;
  formaGrupoNome?: string;
  /** Sai sozinha da conta (débito automático): ninguém precisa pagar. */
  saiSozinho?: boolean;
}

export interface PaginaContasPagar {
  itens: ContaPagar[];
  total: number;
  pagina: number;
  tamanhoPagina: number;
  valorTotal: number;
  sincronizadaEm: string | null;
  diasPassados: number;
  diasFuturos: number;
}

export interface ContaReceber {
  id: number;
  erpId: number;
  empresaId: number;
  empresaNome: string;
  vencimento: string;
  valor: number;
  situacao: number;
  situacaoTexto: string;
  vencida: boolean;
  cliente: string | null;
}

export interface PaginaContasReceber {
  itens: ContaReceber[];
  total: number;
  pagina: number;
  tamanhoPagina: number;
  valorTotal: number;
  sincronizadaEm: string | null;
  diasPassados: number;
  diasFuturos: number;
  /** Desligado na rede: a sincronização não traz contas a receber. */
  fluxoCaixaAtivo: boolean;
}

/** Fluxo de caixa da rede: contas a receber do Bling no painel. */
export interface FluxoCaixa {
  ativo: boolean;
}

/** Card Categorias da rede: categoria padrão e regras "fornecedor → categoria" do lançamento. */
export interface ConfiguracaoCategorias {
  /** Escolhida pela rede; nulo = usa a automática. */
  categoriaPadrao: string | null;
  /** Usada quando a rede não escolhe (appsettings Categorias:PadraoAutomatico); nulo = desligada. */
  padraoAutomatico?: string | null;
  /** No cliente final do BPO: a que vale quando ele não tem a própria. */
  padraoGeral?: string | null;
  /** Empresas cujo Bling não tem a categoria padrão. */
  padraoAusenteEm: string[];
  /** Categorias de despesa do Bling das empresas da rede. */
  opcoes: string[];
  regras: RegraCategoria[];
  fornecedores: FornecedorDaRede[];
  /** Empresas conectadas sem nenhuma categoria guardada. */
  empresasSemCategorias: string[];
}

export interface RegraCategoria {
  id: number;
  cnpjFornecedor: string;
  fornecedorNome: string | null;
  categoria: string;
  /** Empresas cujo Bling não tem essa categoria. */
  ausenteEm: string[];
}

export interface FornecedorDaRede {
  cnpj: string;
  nome: string;
}

export interface NovaRegraCategoria {
  cnpjFornecedor: string;
  categoria: string;
}

/** Seção Formas de pagamento da rede: forma padrão e regras "fornecedor → forma" do lançamento. */
export interface ConfiguracaoFormasPagamento {
  /** Escolhida pela rede; nulo = usa a automática. */
  formaPadrao: string | null;
  /** Usada quando a rede não escolhe (appsettings FormasPagamento:PadraoAutomatico); nulo = desligada. */
  padraoAutomatico: string | null;
  /** No cliente final do BPO: a que vale quando ele não tem a própria. */
  padraoGeral?: string | null;
  /** Empresas cujo Bling não tem a forma padrão em uso. */
  padraoAusenteEm: string[];
  /** Formas ativas no Bling das empresas da rede, com o grupo do Previsio. */
  opcoes: OpcaoFormaPagamento[];
  regras: RegraFormaPagamento[];
  fornecedores: FornecedorDaRede[];
  /** Empresas conectadas sem nenhuma forma guardada. */
  empresasSemFormas: string[];
  /** Nomes dos grupos que saem sozinhos da conta. */
  gruposSaiSozinho: string[];
}

export interface OpcaoFormaPagamento {
  nome: string;
  grupo: string;
  grupoNome: string;
  saiSozinho: boolean;
}

export interface RegraFormaPagamento {
  id: number;
  cnpjFornecedor: string;
  fornecedorNome: string | null;
  forma: string;
  /** Empresas cujo Bling não tem essa forma. */
  ausenteEm: string[];
}

export interface NovaRegraFormaPagamento {
  cnpjFornecedor: string;
  forma: string;
}

/** Filtros da tela Contas a pagar. Datas de vencimento no formato yyyy-MM-dd. */
export interface FiltroContas {
  empresaId?: number | null;
  // Abertas, Vencidas, Pagas (Recebidas, nas contas a receber), Canceladas ou Todas
  situacao?: string;
  // Previsio, Bling ou vazio (as duas)
  origem?: string;
  de?: string;
  ate?: string;
  // Fornecedor, NF ou empresa
  busca?: string;
  // Nome da categoria do Bling ou 'Sem categoria' (só contas a pagar)
  categoria?: string;
  // Grupo da forma de pagamento (boleto, pix, sem...), 'precisa-pagar' ou 'sai-sozinho' (só contas a pagar)
  forma?: string;
  ordem?: string;
  pagina?: number;
  /** BPO: só as empresas daquele cliente final (0 = sem cliente final; nulo = todos). */
  clienteFinalId?: number | null;
  /** Itens por página (10 a 100); sem ele a API usa 25. */
  tamanho?: number;
}

/** Filtros da tela de notas recebidas. Datas (dia em que a nota chegou) no formato yyyy-MM-dd. */
export interface FiltroNotas {
  empresaId?: number | null;
  // Nome da situação (ex.: "Lancada") ou SITUACAO_PENDENTES
  situacao?: string;
  de?: string;
  ate?: string;
  // Caixa de busca: NF, fornecedor, empresa ou CNPJ
  busca?: string;
  // Coluna, com "-" na frente para decrescente (ex.: "-valor")
  ordem?: string;
  pagina?: number;
  /** Itens por página (10 a 100); sem ele a API usa 25. */
  tamanho?: number;
  /** BPO: só as empresas daquele cliente final (0 = sem cliente final; nulo = todos). */
  clienteFinalId?: number | null;
}

/** Jobs em segundo plano que o admin pode rodar na hora. */
export type NomeJob = 'leitura-email' | 'lancamento' | 'sincronizacao';

/** GET /api/jobs/{nome}/situacao: true enquanto o job está na fila ou rodando. */
export interface SituacaoJob {
  nome: string;
  emExecucao: boolean;
}

/** Sincronização com o Bling da rede (botão das telas de contas). */
export interface SituacaoSincronizacao {
  emExecucao: boolean;
  ultimaSincronizacaoEm: string | null;
  podeSincronizarEm: string | null;
}

/** Situações em que alguém precisa resolver a nota; só estas podem ser marcadas como lançadas manualmente. */
export const SITUACOES_COM_PROBLEMA = ['Erro', 'BlingDesconectado', 'EmpresaNaoEncontrada', 'SemParcelas'];

/** Filtro que junta todas as situações que ainda não viraram conta a pagar. */
export const SITUACAO_PENDENTES = 'Pendentes';

/** {erp}: o nome do ERP entra na hora de mostrar (comErp). */
export const DESCRICAO_STATUS: { [status: string]: string } = {
  Lancada: 'Lançada no {erp}',
  LancadaManualmente: 'Lançada manualmente',
  Recebida: 'Aguardando lançamento',
  SemParcelas: 'Sem vencimentos no XML',
  EmpresaNaoEncontrada: 'CNPJ não cadastrado',
  BlingDesconectado: '{erp} desconectado',
  Erro: 'Erro ao lançar',
  CanceladaNaSefaz: 'Cancelada na SEFAZ'
};

/** Uma tentativa que falhou ao ler a nota do e-mail ou ao lançá-la no Bling. */
export interface Falha {
  id: number;
  ocorridaEm: string;
  etapa: string;
  mensagem: string;
  // "GET", "POST" ou "IMAP"
  metodo: string;
  // URL chamada no Bling ou servidor de e-mail
  endereco: string;
  statusHttp: number | null;
  resposta: string | null;
  empresaId: number | null;
  empresaNome: string | null;
  notaFiscalId: number | null;
  numeroNota: string | null;
  chaveAcesso: string | null;
  fornecedor: string | null;
  cnpjFornecedor: string | null;
  valorNota: number | null;
  numeroParcela: string | null;
  valorParcela: number | null;
  vencimentoParcela: string | null;
  origem: string | null;
}

export interface PaginaFalhas {
  itens: Falha[];
  total: number;
  pagina: number;
  tamanhoPagina: number;
}

/** Filtros da tela de falhas. Datas no formato yyyy-MM-dd. */
export interface FiltroFalhas {
  empresaId?: number | null;
  notaId?: number | null;
  etapa?: string;
  de?: string;
  ate?: string;
  // Caixa de busca: NF, fornecedor, empresa ou CNPJ
  busca?: string;
  // Coluna, com "-" na frente para decrescente (ex.: "-data")
  ordem?: string;
  pagina?: number;
  /** Itens por página (10 a 100); sem ele a API usa 25. */
  tamanho?: number;
}

/** Nome de cada etapa como aparece na tela, na ordem do caminho e-mail → ERP ({erp}: comErp). */
export const DESCRICAO_ETAPA: { [etapa: string]: string } = {
  LeituraEmail: 'Leitura do e-mail',
  LeituraXml: 'Leitura do XML',
  RenovacaoToken: 'Renovação do acesso ao {erp}',
  BuscaFornecedor: 'Busca do fornecedor no {erp}',
  CadastroFornecedor: 'Cadastro do fornecedor no {erp}',
  ConferenciaBling: 'Conferência no {erp}',
  LancamentoContaPagar: 'Lançamento da conta a pagar'
};

export type TipoAviso = 'NotaComProblema' | 'BlingDesconectado' | 'CaixaEmailFalhando' | 'ContasVencidas' | 'WhatsAppFalhando' | 'SefazFalhando';

/** Um problema em aberto que precisa de alguém (sininho do topo). */
export interface Aviso {
  id: number;
  tipo: TipoAviso;
  titulo: string;
  mensagem: string;
  // Rota do front, ex.: "/pages/notas-pendentes"
  link: string;
  clienteId: number;
  clienteNome: string;
  criadoEm: string;
  // Ainda não visto por este usuário
  novo: boolean;
}

export interface PainelAvisos {
  novos: number;
  total: number;
  itens: Aviso[];
}

/** Resumo por e-mail da rede. dia: 0 = domingo ... 6 = sábado; 7 = todo dia útil (seg a sex); hora no horário de Brasília. */
export interface ResumoSemanal {
  ativo: boolean;
  dia: number;
  hora: number;
  ultimoEnvioEm: string | null;
  // Usuários ativos da rede que recebem
  destinatarios: number;
  /** O mesmo resumo por WhatsApp, no mesmo dia e hora. */
  whatsAppAtivo?: boolean;
  whatsAppDisponivel?: boolean;
  whatsAppDestinatarios?: number;
}

export interface AlteracaoResumoSemanal {
  ativo: boolean;
  dia: number;
  hora: number;
  whatsAppAtivo?: boolean;
}

// ---------- Saúde das integrações (admin) ----------

export interface SaudeCaixa {
  usuario: string;
  ultimaLeituraEm: string | null;
  ultimaFalhaEm: string | null;
  ultimoErro: string | null;
  falhando: boolean;
}

// WhatsApp da rede: o último dia com envio (nulo quando ainda não houve) e se nada saiu nele
export interface SaudeWhatsApp {
  ultimoDia: string | null;
  enviados: number;
  falhas: number;
  ultimaFalhaEm: string | null;
  ultimoErro: string | null;
  falhando: boolean;
}

// Busca completa na SEFAZ da empresa; problema e problemaMensagem vêm prontos da API
export interface SaudeSefaz {
  buscaAtiva: boolean;
  certificado: 'Proprio' | 'Matriz' | 'Nenhum';
  certificadoDe: string | null;
  certificadoValidoAte: string | null;
  uf: string | null;
  iniciada: boolean;
  ultimoNsu: string | null;
  ultimaBuscaEm: string | null;
  proximaBuscaEm: string | null;
  situacao: string | null;
  problema: string | null;
  problemaMensagem: string | null;
  falhando: boolean;
}

// Caixa única do Previsio (encaminhamento)
export interface SaudeCaixaPrevisio {
  configurada: boolean;
  leImap: boolean;
  recebePeloWorker: boolean;
  endereco: string;
  ultimaEntradaEm: string | null;
  ultimaLeituraEm: string | null;
  ultimaFalhaEm: string | null;
  ultimoErro: string | null;
  falhando: boolean;
  emailsSemCodigo: number;
  ultimoSemCodigoEm: string | null;
  emailsRedeParada: number;
  ultimoRedeParadaEm: string | null;
}

export interface SaudeEmpresa {
  id: number;
  nome: string;
  cnpj: string;
  erpConectado: boolean;
  tokenValidoAte: string | null;
  ultimaSincronizacaoEm: string | null;
  // Só para empresa com caixa de e-mail própria (legado)
  caixa: SaudeCaixa | null;
  sefaz: SaudeSefaz;
  notasAguardando: number;
  notasComProblema: number;
  avisosAbertos: number;
}

export interface SaudeRede {
  clienteId: number;
  nome: string;
  contrato?: SituacaoContrato;
  diasRestantesTeste?: number | null;
  atencao: boolean;
  avisosAbertos: number;
  // Caixa legada da rede (IMAP); nula quando a rede não configurou
  caixa: SaudeCaixa | null;
  // Endereço de encaminhamento da rede; nulo com a caixa do Previsio desligada
  enderecoNotas?: string | null;
  // Nulo quando a rede não usa WhatsApp
  whatsApp?: SaudeWhatsApp | null;
  notasAguardando: number;
  notasComProblema: number;
  ultimaNotaEm: string | null;
  empresas: SaudeEmpresa[];
}

export type SituacaoJobAgendado = 'Ok' | 'Falhou' | 'TentandoDeNovo' | 'Rodando' | 'NuncaRodou';

export interface SaudeJob {
  id: string;
  nome: string;
  situacao: SituacaoJobAgendado;
  ultimaExecucaoEm: string | null;
  proximaExecucaoEm: string | null;
  erro: string | null;
}

export interface Saude {
  geradoEm: string;
  redesComAtencao: number;
  jobs: SaudeJob[];
  redes: SaudeRede[];
  caixaPrevisio: SaudeCaixaPrevisio;
}

// ---------- Notas que chegaram só em PDF ----------

export type SituacaoNotaSoPdf = 'BuscandoNaSefaz' | 'SemChave' | 'SemCertificado' | 'NaoResolvida';

export const DESCRICAO_SITUACAO_SO_PDF: Record<SituacaoNotaSoPdf, string> = {
  BuscandoNaSefaz: 'Buscando o XML na SEFAZ',
  SemChave: 'Sem chave de acesso',
  SemCertificado: 'Falta o certificado A1',
  NaoResolvida: 'SEFAZ não devolveu o XML'
};

/** E-mail que trouxe a nota só em PDF, sem o XML. */
export interface NotaSoPdf {
  id: number;
  recebidaEm: string;
  remetente: string;
  nomeRemetente: string;
  assunto: string;
  pdfNome: string;
  empresaCaixaNome: string | null;
  chaveAcesso: string | null;
  // "nome do arquivo", "PDF", "assunto", "corpo do e-mail" ou "informada"
  origemChave: string | null;
  numeroNota: string | null;
  cnpjFornecedor: string | null;
  situacao: SituacaoNotaSoPdf;
  motivo: string | null;
  tentativasSefaz: number;
  proximaTentativaEm: string | null;
  cienciaEnviadaEm: string | null;
  xmlPedidoEm: string | null;
}

export const UFS = ['AC', 'AL', 'AM', 'AP', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MG', 'MS', 'MT', 'PA', 'PB', 'PE', 'PI', 'PR',
  'RJ', 'RN', 'RO', 'RR', 'RS', 'SC', 'SE', 'SP', 'TO'];

/** Texto e cor do selo do contrato (Clientes, Saúde, detalhe do cliente). */
export function seloContrato(contrato: SituacaoContrato | undefined, diasRestantes: number | null | undefined): { texto: string; classe: string } {
  if (contrato === 'EmTeste') {
    if (diasRestantes === 1) {
      return { texto: 'Teste · último dia', classe: 'badge badge-warning' };
    }
    return { texto: 'Teste · faltam ' + (diasRestantes ?? 0) + ' dias', classe: 'badge badge-info' };
  }
  if (contrato === 'TesteEncerrado') {
    return { texto: 'Teste encerrado', classe: 'badge badge-danger' };
  }
  return { texto: 'Contratado', classe: 'badge badge-success' };
}

/** Avisos de vencimento da rede: tolerância das vencidas (dias de atraso) e o e-mail diário de hoje e amanhã. */
export interface AlertasVencimento {
  avisoVencidasDias: number;
  alertaDiarioAtivo: boolean;
  alertaDiarioHora: number;
  /** WhatsApp: canal a mais, na mesma hora, com antecedência de 1, 3 ou 7 dias. */
  whatsAppAtivo?: boolean;
  whatsAppAntecedenciaDias?: number;
  /** Só leitura: o servidor tem o WhatsApp configurado e quantos usuários da rede autorizaram. */
  whatsAppDisponivel?: boolean;
  whatsAppDestinatarios?: number;
}

/** O WhatsApp do usuário logado: número e consentimento para receber os alertas. */
export interface MeuWhatsApp {
  telefone: string | null;
  optIn: boolean;
  optInEm?: string | null;
  /** Administradores não recebem os alertas da rede (só o teste). */
  recebeAlertasDaRede?: boolean;
}

/** Conferência com o Bling da rede: evita lançar de novo a nota lançada à mão e fecha as pendentes encontradas lá. */
export interface ConferenciaBling {
  conferirAntesDeLancar: boolean;
  exigeNumeroNota: boolean;
  /** Diferença de valor aceita, em reais (0 a 5). */
  toleranciaValor: number;
  /** Diferença de vencimento aceita, em dias (0 a 5). */
  toleranciaDias: number;
  fecharPendentes: boolean;
}

/** Dossiê financeiro (tela Relatórios): projeção de caixa, auditoria dos lançamentos e comparativo. */
export interface Dossie {
  redeNome: string;
  /** Rede BPO: o dossiê é só deste cliente final. */
  clienteFinalId?: number | null;
  clienteFinalNome?: string | null;
  empresas: EmpresaDossie[];
  geradoEm: string;
  dias: number;
  de: string;
  ate: string;
  projecao: ProjecaoCaixa;
  auditoria: AuditoriaLancamentos;
  comparativo: ComparativoDossie;
}

export interface EmpresaDossie {
  nome: string;
  cnpj: string;
  /** Saldo bancário informado; null = não informado (a projeção da empresa parte de zero). */
  saldoInicial?: number | null;
  saldoInicialData?: string | null;
  saldoInicialInformado?: boolean;
  avisoSaldoInicial?: string | null;
  saldoAcumulado?: number;
}

export interface ProjecaoCaixa {
  inicio: string;
  fim: string;
  fluxoCaixaAtivo: boolean;
  totalEntradas: number;
  totalSaidas: number;
  saldo: number;
  /** Soma dos saldos iniciais informados; as empresas sem saldo entram como zero. */
  saldoInicial?: number;
  saldoInicialInformado?: boolean;
  empresasSemSaldoInicial?: number;
  saldoInicialData?: string | null;
  avisoSaldoInicial?: string | null;
  /** Saldo inicial + entradas - saídas do período. */
  saldoFinal?: number;
  saidasVencidas: number;
  entradasVencidas: number;
  mediaSaidasSemana: number;
  fatorSemanaCritica: number;
  quantidadeCriticas: number;
  menorSaldoAcumulado: number;
  semanaMenorSaldo: string | null;
  /** Semana em que o saldo acumulado fica negativo pela primeira vez. */
  saldoNegativoEm: string | null;
  semanas: SemanaProjecao[];
}

export interface SemanaProjecao {
  inicio: string;
  fim: string;
  entradas: number;
  saidas: number;
  saldo: number;
  saldoAcumulado: number;
  /** Pico de desembolso. */
  critica: boolean;
  motivos: string[];
  saldoFicaNegativo: boolean;
}

export interface AuditoriaLancamentos {
  /** 0 a 100; nulo sem base no período. */
  indice: number | null;
  /** 'verde', 'amarelo' ou 'vermelho' */
  faixa: string;
  faixaVerde: number;
  faixaAmarela: number;
  indicadores: IndicadorConformidade[];
  quantidadeReceberVencido: number;
  valorReceberVencido: number;
}

export interface IndicadorConformidade {
  /** 'categorias', 'notas' ou 'em-dia' */
  chave: string;
  nome: string;
  percentual: number | null;
  faixa: string;
  peso: number;
  quantidade: number;
  valor: number;
  descricao: string;
  quantidadeAConferir: number;
}

export interface ComparativoDossie {
  totalSaidas: number;
  totalEntradas: number;
  quantidadeContas: number;
  empresas: EmpresaComparativo[];
  fornecedores: ItemRanking[];
  categorias: ItemRanking[];
}

export interface EmpresaComparativo {
  empresaId: number;
  nome: string;
  cnpj: string;
  saidas: number;
  saidasPagas: number;
  saidasEmAberto: number;
  entradas: number;
  quantidadeContas: number;
  percentual: number;
}

export interface ItemRanking {
  nome: string;
  valor: number;
  quantidade: number;
  percentual: number;
  tipo: string;
}

// Modo BPO

export type DestinoAlertasBpo = 'Bpo' | 'ClienteFinal' | 'Ambos';

/** Para quem vão o alerta de vencimentos e o resumo de um cliente final. */
export const DESCRICAO_DESTINO_ALERTAS: Record<DestinoAlertasBpo, string> = {
  Bpo: 'Só para o BPO',
  ClienteFinal: 'Só para o cliente final',
  Ambos: 'Para os dois'
};

/** Cliente final de um BPO: os CNPJs e usuários dele, e para quem vão os alertas. */
export interface ClienteFinal {
  id: number;
  nome: string;
  destinoAlertas: DestinoAlertasBpo;
  ativo: boolean;
  quantidadeEmpresas: number;
  quantidadeUsuarios: number;
  /** Pessoas da equipe com este cliente final na carteira. */
  operadores?: string[];
  /** O BPO usa carteiras e ninguém tem este cliente final na sua. */
  semOperador?: boolean;
}

export interface NovoClienteFinal {
  nome: string;
  destinoAlertas?: DestinoAlertasBpo;
}

export interface AlteracaoClienteFinal {
  nome?: string;
  destinoAlertas?: DestinoAlertasBpo;
  ativo?: boolean;
}

/** O que vai ao próprio cliente final e quando; nulo = o do BPO. */
export interface AlteracaoAlertasClienteFinal {
  whatsAppAlertaAtivo: boolean;
  whatsAppResumoAtivo: boolean;
  alertaHora: number | null;
  whatsAppAntecedenciaDias: number | null;
  /** 0 (domingo) a 6, ou 7 = todo dia útil. */
  resumoDia: number | null;
  resumoHora: number | null;
  mostrarFluxoCaixa: boolean | null;
}

/** A configuração do cliente final e o que vale hoje no BPO. */
export interface AlertasClienteFinal extends AlteracaoAlertasClienteFinal {
  clienteFinalId: number;
  destinoAlertas: DestinoAlertasBpo;
  bpoAlertaHora: number;
  bpoWhatsAppAntecedenciaDias: number;
  bpoResumoDia: number;
  bpoResumoHora: number;
  bpoMostrarFluxoCaixa: boolean;
  bpoEmailAlertaAtivo: boolean;
  bpoEmailResumoAtivo: boolean;
  whatsAppDisponivel: boolean;
  /** Usuários do cliente final que autorizaram o próprio número. */
  whatsAppDestinatarios: number;
}

export type TipoItemFila = 'Conexoes' | 'ContasVencidas' | 'ContasHoje' | 'Notas' | 'ContasProximas' | 'CertificadoVencendo';

/** Pendência da fila do dia; as contas da mesma empresa vêm num item só. */
export interface ItemFila {
  tipo: TipoItemFila;
  titulo: string;
  detalhe: string;
  /** Tela que resolve, com os filtros. */
  link: string;
  empresaId: number | null;
  clienteFinalId: number | null;
  clienteFinalNome: string | null;
  quantidade: number;
  valor: number | null;
  /** O que identifica a pendência ao adiar (uma por conta). */
  chaves: string[];
  adiadoAte: string | null;
  motivo: string | null;
  adiadoPor: string | null;
}

export interface Fila {
  itens: ItemFila[];
  adiados: ItemFila[];
}

export interface ConfiguracaoFila {
  tipos: TipoItemFila[];
  diasContas: number;
  diasCertificado: number;
  telaInicial: boolean;
}

/** Base da cobrança do BPO. */
export interface UsoBpo {
  clientesFinaisAtivos: number;
  cnpjsDeClientesFinais: number;
  cnpjsSemClienteFinal: number;
  cnpjsAtivos: number;
}

/** Painel do BPO sem filtro: os números de um cliente final (0 = sem cliente final). */
export interface TotalClienteFinal {
  clienteFinalId: number;
  nome: string;
  ativo: boolean;
  quantidadeEmpresas: number;
  totalPeriodo: number;
  quantidadeContas: number;
  totalSemanaAtual: number;
  totalVencidas: number;
  quantidadeVencidas: number;
  notasPendentes: number;
  valorNotasPendentes: number;
  totalPrecisaPagar: number;
}

// DRE simples e realizado × previsto (regime de vencimento)

/** Uma linha do DRE: valor do período e de cada mês (na ordem de Dre.meses). */
export interface LinhaDre {
  nome: string;
  tipo: string;
  total: number;
  quantidade: number;
  porMes: number[];
}

export interface BlocoDre {
  receitas: LinhaDre[];
  totalReceitas: LinhaDre;
  despesas: LinhaDre[];
  totalDespesas: LinhaDre;
  resultado: LinhaDre;
}

export interface EmpresaDre {
  empresaId: number;
  nome: string;
  cnpj: string;
  dre: BlocoDre;
}

export interface Dre {
  redeNome: string;
  clienteFinalNome?: string | null;
  empresaId?: number | null;
  geradoEm: string;
  de: string;
  ate: string;
  meses: string[];
  /** Falso quando a rede desligou o fluxo de caixa: só o lado das despesas. */
  mostrarReceitas: boolean;
  consolidado: BlocoDre;
  empresas: EmpresaDre[];
}

export interface LinhaRealizadoPrevisto {
  nome: string;
  tipo: string;
  previsto: number;
  realizado: number;
  diferenca: number;
  /** Nulo quando não havia previsto. */
  percentual: number | null;
  /** Desvio acima do limite da rede: a API decide. */
  destaque: boolean;
}

export interface MesRealizadoPrevisto {
  /** Nulo no total do período. */
  mes: string | null;
  saidas: LinhaRealizadoPrevisto[];
  totalSaidas: LinhaRealizadoPrevisto;
  entradas: LinhaRealizadoPrevisto | null;
}

export interface RealizadoPrevisto {
  redeNome: string;
  clienteFinalNome?: string | null;
  empresaId?: number | null;
  geradoEm: string;
  de: string;
  ate: string;
  limitePercentual: number;
  mostrarEntradas: boolean;
  meses: MesRealizadoPrevisto[];
  periodo: MesRealizadoPrevisto;
}

export interface LimiteDesvio {
  percentual: number;
}
