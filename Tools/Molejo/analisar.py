"""Compara CSVs da bancada Unity. Distâncias de apoio em mm, ângulos em graus."""

import argparse
import csv
import math
from collections import defaultdict
from pathlib import Path
from statistics import mean


MASCARAS = {'pulsoL': 'maoLAtiva', 'pulsoR': 'maoRAtiva', 'peL': 'peLAtivo', 'peR': 'peRAtivo'}


def ler(caminho):
    grupos = defaultdict(list)
    with caminho.open(encoding='utf-8-sig', newline='') as arquivo:
        for linha in csv.DictReader(arquivo, delimiter=';'):
            if None in linha or any(valor is None for valor in linha.values()):
                raise ValueError(f'Linha incompleta em {caminho}: {linha}')
            amostra = {chave: float(valor) for chave, valor in linha.items() if chave != 'fase'}
            if not all(math.isfinite(valor) for valor in amostra.values()):
                raise ValueError(f'Amostra inválida em {caminho}: {linha["moto"]}/{linha["fase"]}, {linha["tf"]} s')
            grupos[int(linha['moto']), linha['fase']].append(amostra)
    return grupos


def quantil(valores, fracao):
    serie = sorted(valores)
    if not serie:
        return math.nan
    ponto = fracao * (len(serie) - 1)
    anterior = math.floor(ponto)
    return serie[anterior] + (serie[math.ceil(ponto)] - serie[anterior]) * (ponto - anterior)


def faixa(valores):
    return quantil(valores, .98) - quantil(valores, .02)


def componente(amostras, campo, ativo=None):
    return [q[campo] for q in amostras if ativo is None or q.get(ativo, 1.)]


def remanescente(amostras, campo, meia_janela=.042):
    """RMS do desvio de uma média de 84 ms, independente da taxa de quadros."""
    erros = []
    inicio = 0
    fim = 0
    for quadro in amostras:
        t = quadro['tf']
        if t < amostras[0]['tf'] + meia_janela or t > amostras[-1]['tf'] - meia_janela:
            continue
        while amostras[inicio]['tf'] < t - meia_janela:
            inicio += 1
        while fim < len(amostras) and amostras[fim]['tf'] <= t + meia_janela:
            fim += 1
        erros.append((quadro[campo] - mean(q[campo] for q in amostras[inicio:fim])) ** 2)
    return math.sqrt(mean(erros)) if erros else math.nan


def velocidade_angular(amostras, campo):
    for anterior, atual in zip(amostras, amostras[1:]):
        dt = atual['tf'] - anterior['tf']
        if dt > 0 and anterior.get('reset') == atual.get('reset'):
            angulo = (atual[campo] - anterior[campo] + 180) % 360 - 180
            yield abs(angulo) / dt


def amostras_ativas(serie):
    return [q for q in serie if q['tf'] > .3 and q.get('montado', 1.)]


def medir(serie):
    q = amostras_ativas(serie)
    if not q:
        raise ValueError('A sequência não teve quadros montados válidos.')
    durante_grau = [x for x in q if x['grau'] > 24.]
    grau_sustentado = [x for x in durante_grau if 1.8 < x['tf'] < 5.4]
    bracos = componente(q, 'pulsoL', MASCARAS['pulsoL']) + componente(q, 'pulsoR', MASCARAS['pulsoR'])
    pes = componente(q, 'peL', MASCARAS['peL']) + componente(q, 'peR', MASCARAS['peR'])
    banco = componente(q, 'gluF', 'bancoMedido')
    col = [math.degrees(math.atan2(r['neck_z'] - r['spine3_z'], r['neck_y'] - r['spine3_y'])
                        - math.atan2(r['spine2_z'] - r['spine1_z'], r['spine2_y'] - r['spine1_y'])) for r in q]
    presente = [x for x in q if x.get('garupa')]
    cotovelos = [min(x['cotL'], x['cotR']) for x in durante_grau or q]
    return {
        'quadXcm': faixa(componente(q, 'pelvis_x')) * 100,
        'quadZcm': faixa(componente(q, 'pelvis_z')) * 100,
        'troP': faixa(componente(q, 'troncoP')),
        'troR': faixa(componente(q, 'troncoR')),
        'troPGrauSustentado': faixa(componente(grau_sustentado, 'troncoP')),
        'troRGrauSustentado': faixa(componente(grau_sustentado, 'troncoR')),
        'colP': faixa(col),
        'cabP': faixa(componente(q, 'cabP')),
        'ombroYcm': faixa([r['upL_y'] - r['neck_y'] for r in q]) * 100,
        'cotFlexMed': quantil(cotovelos, .5),
        'cotVariacaoGrau': faixa([min(x['cotL'], x['cotR']) for x in grau_sustentado]),
        'pulsoP95mm': quantil(bracos, .95),
        'pulsoMaxmm': max(bracos, default=math.nan),
        'peP95mm': quantil(pes, .95),
        'peMaxmm': max(pes, default=math.nan),
        'bancoMinmm': min(banco, default=math.nan),
        'bancoMaxmm': max(banco, default=math.nan),
        'trepidacao': max(remanescente(q, 'troncoP'), remanescente(q, 'troncoR')),
        'cabVelP99': quantil(velocidade_angular(q, 'cabP'), .99),
        'camRollMax': max(abs(x) for x in componente(q, 'camR')),
        'grauMax': max(componente(q, 'grau')),
        'molejoP95ms': quantil([r['molejo_ms'] for r in q if 'amostras_mola' in r], .95),
        'poseP95ms': quantil([r['pose_ms'] for r in q if 'pose_ms' in r], .95),
        'garupaContatoMaxmm': max((x[c] for x in presente for c in ('garupaMaoL', 'garupaMaoR', 'garupaPeL', 'garupaPeR')), default=math.nan),
        'joelhosGarupaMinm': min((x[c] for x in presente for c in ('distJoelhoLm', 'distJoelhoRm')), default=math.nan),
    }


# As fases originais com apoio constante tinham erro abaixo de 1 mm.
# P95 e pior caso dão margem à interpolação, mas rejeitam a distância visível de mão/pé.
CONTATOS = {'pulsoP95mm': 4, 'pulsoMaxmm': 15, 'peP95mm': 4, 'peMaxmm': 15, 'garupaContatoMaxmm': 18}


def validar(chave, serie, m):
    moto, fase = chave
    q = amostras_ativas(serie)
    if 'montado' not in q[0]:
        return [f'{moto}/{fase}: CSV antigo sem validação de estado.']
    falhas = []

    def exigir(condicao, texto):
        if not condicao:
            falhas.append(f'{moto}/{fase}: {texto}')

    exigir(len(q) > 24, 'menos de 25 quadros válidos')
    exigir(not any(x['queda'] for x in serie), 'a moto caiu durante o ensaio')
    exigir(max(x['variacaoOssoMm'] for x in q) <= 1., 'membro mudou de comprimento em mais de 1 mm')
    for campo, limite in CONTATOS.items():
        if not math.isnan(m[campo]):
            exigir(m[campo] <= limite, f'{campo} = {m[campo]:.2f} (limite {limite} mm)')
    if not math.isnan(m['bancoMinmm']):
        exigir(m['bancoMinmm'] > -8., f'glúteo penetrou {abs(m["bancoMinmm"]):.1f} mm na superfície medida')
    if fase == 'grau':
        exigir(m['grauMax'] >= 42., 'entrada de grau não atingiu 42°')
        exigir(m['troPGrauSustentado'] >= .5, 'tronco sem variação de arfagem perceptível no grau sustentado')
    if fase == 'quebrao':
        lados = [x['steer'] for x in q if x['grau'] > 28.]
        exigir(min(lados, default=0) < -.5 and max(lados, default=0) > .5, 'não executou os dois lados ainda no grau')
    if fase == 'salto':
        exigir(any(not x['chao'] and not y['chao'] for x, y in zip(q, q[1:])), 'trajetória não saiu do solo')
        exigir(q[-1]['chao'], 'não voltou ao solo')
    if fase == 'rl':
        exigir(min(x['grau'] for x in q) < -8., 'não levantou a traseira 8°')
    if fase in ('derrapagem', 'borrachao'):
        exigir(max(x['derrapagem'] for x in q) > .5, 'não entrou no modo de derrapagem')
    if fase == 're':
        exigir(any(x['re'] for x in q), 'não entrou em marcha à ré')
    if fase == 'motor_desligado':
        exigir(not any(x['motor'] for x in q), 'motor ficou ligado')
    if fase == 'primeira_pessoa':
        exigir(all(x['fp'] for x in q), 'câmera não ficou em primeira pessoa')
        exigir(m['camRollMax'] <= .25, f'horizonte oscilou {m["camRollMax"]:.2f}° em primeira pessoa')
    if fase in ('teleporte', 'respawn'):
        exigir(len(set(x['reset'] for x in q)) >= 2, 'não ocorreu reset dentro da janela')
    if fase == 'garupa':
        estados = [x['garupa'] for x in q]
        exigir(sum(a != b for a, b in zip(estados, estados[1:])) == 3, 'entrada, saída e retorno do garupa incompletos')
        exigir(m['joelhosGarupaMinm'] > .10, 'joelhos do piloto e garupa abaixo de 10 cm de distância')
    return falhas


def resumo(dados, chaves, saida):
    colunas = list(next(iter(dados[-1].values())))
    foco = ['quadXcm', 'quadZcm', 'troP', 'troR', 'colP', 'cotFlexMed', 'pulsoP95mm', 'peP95mm', 'bancoMaxmm', 'garupaContatoMaxmm', 'molejoP95ms']
    larguras = [max(14 if len(dados) == 2 else 10, len(nome)) for nome in foco]
    print(f'{"moto fase":<22}' + ' '.join(nome.rjust(largura) for nome, largura in zip(foco, larguras)))
    for chave in chaves:
        valores = []
        for coluna, largura in zip(foco, larguras):
            atual = dados[-1][chave][coluna]
            original = dados[0].get(chave, {}).get(coluna, math.nan)
            campo = f'{original:.2f}>{atual:.2f}' if len(dados) == 2 else f'{atual:.2f}'
            valores.append(campo.rjust(largura))
        moto, fase = chave
        print(f'{moto} {fase:<20}' + ' '.join(valores))
    if saida:
        saida.parent.mkdir(parents=True, exist_ok=True)
        with saida.open('w', encoding='utf-8', newline='') as arquivo:
            w = csv.writer(arquivo, delimiter=';')
            w.writerow(['moto', 'fase', *colunas])
            for chave in chaves:
                w.writerow([*chave, *(f'{dados[-1][chave][c]:.6g}' for c in colunas)])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('csv', nargs='+', type=Path, help='CSV da bancada, ou CSV de antes e depois')
    parser.add_argument('--motos', help='IDs separados por vírgulas')
    parser.add_argument('--fases', help='Nomes separados por vírgulas')
    parser.add_argument('--saida', type=Path, help='CSV de métricas do último ensaio')
    parser.add_argument('--validar', action='store_true', help='Retorna código 1 quando um critério do ensaio falha')
    a = parser.parse_args()
    if len(a.csv) > 2:
        parser.error('Forneça até dois arquivos CSV.')
    entrada = [ler(caminho) for caminho in a.csv]
    chaves = [k for k in entrada[-1] if (not a.motos or str(k[0]) in a.motos.split(','))
              and (not a.fases or k[1] in a.fases.split(','))]
    if not chaves:
        parser.error('Nenhuma série corresponde aos filtros.')
    dados = [{k: medir(d[k]) for k in chaves if k in d} for d in entrada]
    resumo(dados, chaves, a.saida)
    if a.validar:
        falhas = [f for chave in chaves for f in validar(chave, entrada[-1][chave], dados[-1][chave])]
        for linha in falhas:
            print('FALHOU', linha)
        print(f'VALIDAÇÃO: {len(chaves)} séries, {len(falhas)} violações.')
        return int(bool(falhas))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
