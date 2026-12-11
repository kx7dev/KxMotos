"""Variantes, dependências e apoios por moto. Usa as peças de pecas.py já na posição final."""
from pecas import *
GARFO = {0: (.121, .480, .022), 3: (.097, .456, .026), 5: (.103, .533, .028), 6: (.103, .494, .027), 7: (.130, .529, .028), 8: (.118, .534, .028)}
INCL = {0: -.476, 3: -.504, 5: -.452, 6: -.422, 7: -.523, 8: -.451}
def garfo(k): x, z, r = GARFO[k]; return lambda y: (x, z + INCL[k] * (y - .80), r)
# (altura, avanço, raio, meia distância entre os apoios, profundidade da carcaça): saída de buscar_farol.py, maior folga em batente total e com a suspensão no fim do curso
FAROL = {0: (.800, .155, .080, .022), 3: (.845, .155, .080, .022), 5: (.905, .135, .068, .042, .6), 6: (.920, .155, .080, .042), 7: (.920, .135, .068, .022, .6), 8: (.840, .230, .068, .018, .6, -.120)}
ELIM = {0: ((.797, -.79), (.714, -1.020), .062), 3: ((.838, -.815), (.783, -.988), .064), 4: ((.772, -.69), (.730, -.905), .066), 5: ((.968, -.790), (.927, -.935), .070), 7: ((.905, -.755), (.911, -.930), .050)}
PAINEL = {0: ([(0, .958, .462), (0, .962, .482), (0, .966, .505)], (0, .962, .515), .06, .2), 3: ([(0, 1.012, .432), (0, 1.045, .452), (0, 1.072, .462)], (0, 1.080, .462), .07, 1.35),
          5: ([(0, 1.000, .482), (0, 1.004, .520), (0, 1.008, .548)], (0, 1.008, .556), .07, .3), 7: ([(0, 1.070, .385), (0, 1.095, .420), (0, 1.135, .448)], (0, 1.145, .455), .07, 1.2)}
LED = {0: (.846, -.806), 3: (.880, -.832), 4: (.872, -.760), 6: (.800, -.655), 7: (.925, -.745), 8: (.905, -.655)}
SETAS_NA_FRENTE = {0, 3, 7}
FECHO = {0: (-.786, .89), 3: (-.800, .855)}
def opcoes(k, tem, cel=None):
    """tem = slots que existem nesta moto. Devolve (opcoes, dependencias, apoios, nomes, trocas)."""
    o = []; d = []; ap = []; nomes = {'Carenagem': 'Aletas laterais'}; tr = ['Rabeta/compacta=original', 'Frente/compacta=original', 'Placa/placa_curta=eliminador', 'Placa/placa_longa=original']
    def op(slot, id, nome, desc, mantem=(), modelo=None, direcao=False): o.append(dict(slot=slot, id=id, nome=nome, descricao=desc, mantem=list(mantem), modelo=modelo, direcao=direcao))
    def dep(slot, requer, aceita=('original',), variantes=()): 
        if slot in tem and requer in tem: d.append(dict(slot=slot, variantes=list(variantes), requer=requer, aceita=list(aceita)))
    # frente
    op('Frente', 'nenhuma', 'Sem frente', 'Retira farol, máscara e suportes; garfo e mesa à mostra')
    if k in FAROL: op('Frente', 'farol_redondo', 'Farol redondo', 'Projetor de LED com apoios nas bengalas', modelo=farol(garfo(k), *FAROL[k]), direcao=True)
    dep('Bolha', 'Frente')
    if k in SETAS_NA_FRENTE: dep('SetasFrente', 'Frente')
    if k == 5: dep('Retrovisores', 'Frente')
    if k in (3, 5): dep('Carenagem', 'Frente')   # os painéis laterais terminam no bico: sem ele ficam pendurados e batem no guidão
    if k in PAINEL:
        p, c, l, i = PAINEL[k]; ap.append(dict(nome='suporte_painel', modelo=suporte_painel(p, c, l, i), direcao=True, quando=[('Painel', ['original']), ('Frente', ['nenhuma', 'farol_redondo'])], mover='Painel' if k != 0 else ''))
    if k == 4: op('Frente', 'frente_spedy', 'Frente Spedy', 'Carenagem esportiva em volta do farol de fábrica', ['farol'])
    op('Painel', 'nenhuma', 'Sem painel', 'Retira carcaça, visor e luzes; as informações continuam no HUD')
    # setas
    if 'SetasFrente' in tem: op('SetasFrente', 'nenhuma', 'Sem setas dianteiras', 'Corpo, lente e luz saem juntos')
    if 'SetasTras' in tem: op('SetasTras', 'nenhuma', 'Sem setas traseiras', 'Corpo, lente e luz saem juntos')
    # retrovisores
    if k != 0:
        op('Retrovisores', 'nenhuma', 'Sem retrovisores', 'Hastes, espelhos e parafusos retirados' + ('; leva as setas integradas' if k == 5 else ''))
        op('Retrovisores', 'so_esq', 'Só o esquerdo', 'Retira o espelho direito', ['esq']); op('Retrovisores', 'so_dir', 'Só o direito', 'Retira o espelho esquerdo', ['dir'])
    # traseira
    if k in ELIM:
        op('Placa', 'eliminador', 'Eliminador curto', 'Braço compacto com placa recolhida e apoio das setas', modelo=eliminador(*ELIM[k]))
        if k in (3, 4, 5): op('Placa', 'sem_placa', 'Sem placa', 'Só a placa sai; o suporte e as setas ficam', ['suporte'])
        op('Placa', 'nenhuma', 'Sem suporte de placa', 'Suporte, luz da placa e setas traseiras saem')
        dep('SetasTras', 'Placa', ('original', 'sem_placa', 'eliminador'))
        if k in (4, 5): dep('Placa', 'Rabeta')
        if k == 7: pass
    nomes['Placa'] = 'Placa e suporte'
    mod = subchassi_bmw() if k == 5 else led(*LED[k], incl=.35) + (apoio_ducati() if k == 8 else escora_twister() if k == 4 else almofada_brutale() if k == 6 else [])
    if cel is not None and k in FECHO:
        try: mod = mod + fecho(cel, .006, *FECHO[k])
        except ValueError as e: print('  moto', k, e)
    op('Rabeta', 'nenhuma', 'Subchassi à mostra', 'Sem rabeta; lanterna de LED presa no chassi', modelo=mod)
    # bagagem
    if k == 3: nomes['Bagagem'] = 'Bolsa traseira'; op('Bagagem', 'nenhuma', 'Sem bolsa', 'Banco do garupa livre'); dep('Bagagem', 'Rabeta')
    if k == 7:
        nomes['Bagagem'] = 'Baús e bagageiro'; nomes['Carenagem'] = 'Protetor lateral'
        op('Bagagem', 'so_laterais', 'Só os laterais', 'Sem o baú superior', ['esq', 'dir', 'suportes']); op('Bagagem', 'so_topo', 'Só o superior', 'Suportes laterais ficam livres', ['topo', 'suportes'])
        op('Bagagem', 'so_suportes', 'Só os suportes', 'Baús retirados, bagageiro montado', ['suportes']); op('Bagagem', 'nenhuma', 'Sem baús nem suportes', 'Traseira limpa'); dep('Bagagem', 'Rabeta')
    c = {0: 'Sem aletas', 3: 'Sem carenagem lateral', 4: 'Sem aletas', 5: 'Sem carenagem lateral', 7: 'Sem protetor', 8: 'Sem asas'}
    if 'Carenagem' in tem:
        if k in (3, 5): nomes['Carenagem'] = 'Carenagem lateral'
        if k == 8: nomes['Carenagem'] = 'Asas'
        op('Carenagem', 'nenhuma', c[k], 'Painéis e parafusos retirados')
        if k == 5: op('Carenagem', 'sem_asas', 'Sem asas', 'Laterais de fábrica sem as asas', [''])
    return [x for x in o if x['slot'] in tem], d, ap, nomes, tr
def malha(pecas):
    V = []; T = []; n = 0
    for p in pecas: V.append(p[1]); T.append(p[2] + n); n += len(p[1])
    return np.concatenate(V), np.concatenate(T)
