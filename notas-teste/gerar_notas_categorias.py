"""Notas fiscais (NF-e) de TESTE para conferir as categorias do Previsio nas duas lojas.

Cada nota passa por um caminho da escolha da categoria no lançamento:
  regra da rede -> histórico do fornecedor no Bling -> categoria padrão -> sem categoria.
O LEIAME.md diz o que preparar no Bling e no Previsio antes de mandar os e-mails
e a categoria esperada de cada conta a pagar.
Números e série próprios (série 6), para não colidir com os lotes já importados.
Tudo fictício e em ambiente de homologação ("SEM VALOR FISCAL").

Uso:
    python gerar_notas_categorias.py
    python gerar_notas_categorias.py --serie 7      (chaves novas, para testar de novo sem limpar o banco)
    python gerar_notas_categorias.py --sem-pdf
    python gerar_notas_categorias.py --serie 7 --somar 10 --saida "arquivos categorias 2"
"""

import argparse
import shutil
import sys
import tempfile
import unicodedata
from datetime import date
from pathlib import Path

import gerar_notas as base
import gerar_notas_3 as lote3

MARCA_LEIAME = '<!-- gerado por gerar_notas_categorias.py -->'

FORNECEDORES = dict(lote3.FORNECEDORES)
# Fornecedores que não existem no Bling de nenhuma loja: sem regra e sem histórico, caem na categoria padrão
FORNECEDORES['lambda'] = {
    'doc': base.cnpj('58214736', '0001'), 'nome': 'LAMBDA PECAS E ACESSORIOS LTDA', 'fantasia': 'LAMBDA PECAS',
    'ie': '0912345670012', 'lgr': 'RUA DAS OFICINAS', 'nro': '77', 'bairro': 'CENTRO',
    'cmun': '4106902', 'mun': 'CURITIBA', 'uf': 'PR', 'cuf': '41', 'cep': '80010000', 'fone': '4133224455',
}
FORNECEDORES['mu'] = {
    'doc': base.cnpj('63917452', '0001'), 'nome': 'MU DISTRIBUIDORA DE FREIOS LTDA', 'fantasia': 'MU FREIOS',
    'ie': '254789631', 'lgr': 'AVENIDA DOS FREIOS', 'nro': '1450', 'bairro': 'NAVEGANTES',
    'cmun': '4314902', 'mun': 'PORTO ALEGRE', 'uf': 'RS', 'cuf': '43', 'cep': '90240000', 'fone': '5132216677',
}

# A = CNPJ 0001-81, B = CNPJ 0002-62 (mesmos códigos do gerar_notas.py)
LOJAS = {
    'A': {'pasta': 'auto-center-zona-norte', 'nome': 'Auto Center Zona Norte', 'caixa': 'a caixa da **rede**'},
    'B': {'pasta': 'auto-center-centro', 'nome': 'Auto Center Centro',
          'caixa': 'a caixa **própria do Auto Center Centro**'},
}

# caminho: como o Previsio chega na categoria; esperada: categoria que deve ir para a conta no Bling
NOTAS = [
    # ---- Auto Center Zona Norte
    {'id': 'N1', 'numero': 93001, 'emit': 'beta', 'dest': 'A', 'emitida_ha': 0, 'itens': [('OLEO', 24)],
     'vencimentos': [6], 'caminho': 'Regra BETA → Lubrificantes', 'esperada': 'Lubrificantes'},
    {'id': 'N2', 'numero': 93002, 'emit': 'gama', 'dest': 'A', 'emitida_ha': 0, 'itens': [('PNEU', 4)],
     'vencimentos': [9, 23], 'caminho': 'Regra GAMA → Pneus (existe na Zona Norte)', 'esperada': 'Pneus'},
    {'id': 'N3', 'numero': 93003, 'emit': 'epsilon', 'dest': 'A', 'emitida_ha': 0, 'itens': [('BAT', 2)],
     'vencimentos': [13], 'caminho': 'Sem regra: repete a última conta da EPSILON no Bling (preparo 2)',
     'esperada': 'Manutenção'},
    {'id': 'N4', 'numero': 93004, 'emit': 'lambda', 'dest': 'A', 'emitida_ha': 0, 'itens': [('VELA', 20)],
     'vencimentos': [16], 'caminho': 'Fornecedor novo, sem regra e sem histórico: categoria padrão',
     'esperada': 'Compras de mercadorias'},
    # ---- Auto Center Centro
    {'id': 'C1', 'numero': 94001, 'emit': 'beta', 'dest': 'B', 'emitida_ha': 0, 'itens': [('OLEO', 12), ('FILT', 6)],
     'vencimentos': [7], 'caminho': 'Regra BETA → Lubrificantes (a mesma regra vale na outra loja)',
     'esperada': 'Lubrificantes'},
    {'id': 'C2', 'numero': 94002, 'emit': 'gama', 'dest': 'B', 'emitida_ha': 0, 'itens': [('PNEU', 2)],
     'vencimentos': [10], 'caminho': 'Regra GAMA → Pneus, que NÃO existe no Bling do Centro',
     'esperada': 'Sem categoria'},
    {'id': 'C3', 'numero': 94003, 'emit': 'eta', 'dest': 'B', 'emitida_ha': 0, 'itens': [('VELA', 30)],
     'vencimentos': [12, 26], 'caminho': 'Sem regra: repete a última conta da ETA no Bling (preparo 2)',
     'esperada': 'Manutenção'},
    {'id': 'C4', 'numero': 94004, 'emit': 'mu', 'dest': 'B', 'emitida_ha': 0, 'itens': [('PAST', 6)],
     'vencimentos': [15], 'caminho': 'Fornecedor novo, sem regra e sem histórico: categoria padrão',
     'esperada': 'Compras de mercadorias'},
]


def descricao_parcelas(dados):
    quantidade = len(dados['parcelas'])
    if quantidade == 1:
        return '1 conta'
    return str(quantidade) + ' contas'


def sem_acentos(texto):
    return unicodedata.normalize('NFKD', texto).encode('ascii', 'ignore').decode('ascii')


def nome_pasta(numero_email, dados):
    fantasia = dados['emitente']['fantasia'] or dados['emitente']['nome']
    slug = ''.join(c if c.isalnum() else '-' for c in sem_acentos(fantasia).lower()).strip('-')
    while '--' in slug:
        slug = slug.replace('--', '-')
    return 'email-' + str(numero_email).zfill(2) + '-nfe-' + str(dados['nota']['numero']) + '-' + slug


def gerar_leiame(geradas, pastas, args, hoje, sem_pdf):
    linhas = [MARCA_LEIAME, '# Notas para testar as categorias', '',
              'Geradas em ' + base.br_data(hoje) + ' por `gerar_notas_categorias.py`, série ' + str(args.serie) + '.',
              'Tudo fictício, em ambiente de homologação e **sem valor fiscal**.', '']
    if sem_pdf:
        linhas.extend(['> PDFs não gerados (`--sem-pdf` ou navegador não encontrado). O Previsio só precisa do XML.', ''])

    linhas.extend([
        '## Preparo (antes de mandar os e-mails)', '',
        '1. **Bling, categorias de despesa** (Finanças → Categorias):',
        '   - Auto Center Zona Norte: `Compras de mercadorias`, `Lubrificantes`, `Manutenção`, `Pneus`.',
        '   - Auto Center Centro: `Compras de mercadorias`, `Lubrificantes`, `Manutenção` (**sem** `Pneus`, de propósito).',
        '2. **Bling, histórico do fornecedor**: lance à mão uma conta a pagar com categoria `Manutenção`:',
        '   - na Zona Norte, para o contato **EPSILON** (já existe lá);',
        '   - no Centro, para o contato **ETA ESCAPAMENTOS** (já existe lá).',
        '   Valor e vencimento quaisquer, dentro dos próximos 90 dias.',
        '3. **Postgres**: o Previsio só busca a lista de categorias de novo uma vez por dia. Para trazer as',
        '   categorias criadas agora, rode:', '',
        '   ```sql',
        '   update categorias_financeiras set "AtualizadaEm" = now() - interval \'2 days\';',
        '   ```', '',
        '4. **Previsio → Contas a pagar → Sincronizar com o Bling**. Confira:',
        '   - as duas contas do passo 2 aparecem com a categoria `Manutenção`;',
        '   - o card **Categorias** (Empresas) mostra as 4 opções.',
        '5. **Card Categorias** (Empresas):',
        '   - categoria padrão: `Compras de mercadorias` → Salvar;',
        '   - regra: **BETA LUBRIFICANTES** → `Lubrificantes`;',
        '   - regra: **GAMA** → `Pneus`. O card deve avisar: *Não existe no Bling de Auto Center Centro*.', '',
        '## Teste', '',
        'Mande cada e-mail para a caixa da loja (tabelas abaixo), clique em **Buscar e-mails agora**',
        '(Notas pendentes) e espere o lançamento. Depois confira a categoria em três lugares:',
        '**Contas a pagar** (coluna Categoria), **painel** (card Saídas por categoria) e a conta no **Bling**.', '',
    ])

    for letra in ('A', 'B'):
        loja = LOJAS[letra]
        linhas.extend(['## `' + loja['pasta'] + '/`: ' + loja['nome'], '',
                       'CNPJ `' + base.br_doc(args.empresas[0 if letra == 'A' else 1]) + '`. Mandar para ' + loja['caixa'] + '.', '',
                       '| E-mail | Valor | Contas | Caminho | Categoria esperada |', '|---|---|---|---|---|'])
        for nota in NOTAS:
            if nota['dest'] != letra:
                continue
            dados = geradas[nota['id']]
            linhas.append('| `' + pastas[nota['id']] + '` | ' + base.br_dinheiro(dados['total']) + ' | '
                          + descricao_parcelas(dados) + ' | ' + nota['caminho'] + ' | **' + nota['esperada'] + '** |')
        linhas.append('')

    linhas.extend([
        '## Extra: sem categoria padrão', '',
        'No card Categorias, mude a padrão para **Sem categoria** e gere um lote novo (`--serie 7`).',
        'As notas da LAMBDA e da MU, que já viraram contas no passo anterior, agora repetem `Compras de mercadorias`',
        'pelo histórico. Para ver uma nota ir sem categoria, use um fornecedor que nunca teve conta.', '',
        '## Painel esperado (soma das duas lojas, contas em aberto)', '',
        '`Compras de mercadorias`, `Lubrificantes`, `Manutenção` (as 2 do preparo + N3 + C3), `Pneus` (só N2)',
        'e `Sem categoria` (C2 e as contas antigas). Clicar numa categoria abre Contas a pagar filtrada.', '',
    ])
    return '\n'.join(linhas)


def ler_argumentos():
    parser = argparse.ArgumentParser(description='Gera as notas de teste das categorias do Previsio.')
    parser.add_argument('--empresas', nargs=2, metavar=('CNPJ_ZONA_NORTE', 'CNPJ_CENTRO'),
                        default=[base.cnpj('11222333', '0001'), base.cnpj('11222333', '0002')],
                        help='CNPJs do Auto Center Zona Norte e do Auto Center Centro')
    parser.add_argument('--serie', type=int, default=6, help='série das notas; mude para gerar chaves novas')
    parser.add_argument('--saida', default=str(Path(__file__).resolve().parent / 'arquivos categorias'),
                        help='pasta de saída (é recriada a cada execução)')
    parser.add_argument('--navegador', help='caminho do msedge.exe ou chrome.exe para gerar os PDFs')
    parser.add_argument('--sem-pdf', action='store_true', help='não gera os DANFEs em PDF')
    parser.add_argument('--somar', type=int, default=0, help='soma ao número das notas (lote novo com números novos)')
    args = parser.parse_args()
    args.empresas = [base.somente_digitos(args.empresas[0]), base.somente_digitos(args.empresas[1])]
    for documento in args.empresas:
        if len(documento) != 14:
            parser.error('CNPJ precisa ter 14 dígitos: ' + documento)
    if args.serie < 1 or args.serie > 999:
        parser.error('--serie vai de 1 a 999')
    args.nao_cadastrada = base.cnpj('11222333', '0003')
    return args


def preparar_saida(saida):
    if saida.exists():
        leiame = saida / 'LEIAME.md'
        criada_pelo_script = leiame.exists() and leiame.read_text(encoding='utf-8').startswith(MARCA_LEIAME)
        if not criada_pelo_script and any(saida.iterdir()):
            sys.exit('A pasta ' + str(saida) + ' já existe e não foi criada por este script. Use --saida.')
        shutil.rmtree(saida)
    saida.mkdir(parents=True)


def main():
    args = ler_argumentos()
    hoje = date.today()
    destinatarios = base.montar_destinatarios(args)
    saida = Path(args.saida)

    navegador = None
    if not args.sem_pdf:
        navegador = base.achar_navegador(args.navegador)
        if navegador is None:
            print('Aviso: Edge/Chrome não encontrado; os PDFs não serão gerados (use --navegador).')
    sem_pdf = navegador is None

    preparar_saida(saida)
    trabalho = Path(tempfile.mkdtemp(prefix='previsio-notas-categorias-'))
    try:
        geradas = {}
        pastas = {}
        contador = {'A': 0, 'B': 0}
        for nota in NOTAS:
            nota['numero'] = nota['numero'] + args.somar
            dados = base.calcular_nota(nota, FORNECEDORES[nota['emit']], destinatarios[nota['dest']], hoje, args.serie)
            geradas[nota['id']] = dados
            contador[nota['dest']] += 1
            pastas[nota['id']] = nome_pasta(contador[nota['dest']], dados)

            pasta = saida / LOJAS[nota['dest']]['pasta'] / pastas[nota['id']]
            pasta.mkdir(parents=True)
            nome = 'nfe-' + str(nota['numero'])
            base.gravar(pasta / (nome + '.xml'), base.xml_nfe(dados))

            if not sem_pdf:
                caminho_html = trabalho / (nome + '-danfe.html')
                base.gravar(caminho_html, base.danfe_html(dados))
                base.imprimir_pdf(navegador, caminho_html, pasta / (nome + '-danfe.pdf'), trabalho / 'perfis-navegador')

        base.gravar(saida / 'LEIAME.md', gerar_leiame(geradas, pastas, args, hoje, sem_pdf))
    finally:
        shutil.rmtree(trabalho, ignore_errors=True)

    print('Notas geradas em ' + str(saida))
    for nota in NOTAS:
        print('  ' + LOJAS[nota['dest']]['pasta'] + '/' + pastas[nota['id']] + '  -> ' + nota['esperada'])


if __name__ == '__main__':
    main()
