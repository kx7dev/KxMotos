"""
Chão da área construída da favela e muros de arrimo (numpy puro: roda no Python do Blender e fora dele).

O morro não entra na favela. Dentro da área construída (pegada das peças, com os becos e vãos entre as casas fechados),
o terreno vira chão pavimentado que nunca passa de nenhum piso em volta, e os desníveis entre pisos ganham muro de arrimo.

Entrada (grade de 2 m do terreno.json, coordenadas do Blender: x, y no plano e z para cima):
  controle  piso das peças de chão (ruas, escadarias, bases, quadra);
  teto      piso térreo das casas;
  preso     onde há alguma peça da favela acima;
  piso_min  piso mais baixo (controle ou teto) num quadrado de ±2 m em volta do ponto, amostrado a cada 0,5 m.
Saída:
  area   pontos da área construída (o morro fica só fora dela);
  chao   altura do chão interno em cada ponto da área (None fora);
  muros  quads verticais [x0, y0, x1, y1, base0, topo0, base1, topo1, nx, ny] (normal para o lado baixo).

Regras:
  - nos vãos sem peça (becos e quintais) o chão é interpolado entre os pisos de rua vizinhos, então o beco vira rampa
    pavimentada ligando as ruas, e fica sempre abaixo do piso das casas;
  - em todo ponto: chão <= piso_min - FOLGA. Como o piso_min cobre ±2 m (a célula inteira em volta), o chão
    interpolado entre dois pontos nunca aparece acima de um piso: acaba a grama atravessando casas, muros e becos;
  - muro: entre dois pontos vizinhos da área onde um tem piso e o outro fica mais de DESNIVEL abaixo dele.
"""
import numpy as np

FOLGA = 0.12        # o chão interno fica no mínimo isto abaixo de qualquer piso a até 2 m
DEGRAU = 1.2        # diferença entre pisos vizinhos que é parede (menos que isso é ladeira)
DESNIVEL = 0.6      # vão vertical mínimo para levantar um muro
FECHAR = 3          # becos e vãos de até 2 * FECHAR células entram na área construída


def _desloca(a, dj, di, fora):
    r = np.full_like(a, fora)
    ny, nx = a.shape
    js, jd = (slice(0, ny - dj), slice(dj, ny)) if dj >= 0 else (slice(-dj, ny), slice(0, ny + dj))
    is_, id_ = (slice(0, nx - di), slice(di, nx)) if di >= 0 else (slice(-di, nx), slice(0, nx + di))
    r[jd, id_] = a[js, is_]
    return r


VIZ4 = ((1, 0), (-1, 0), (0, 1), (0, -1))


def dilatar(m, n):
    for _ in range(n):
        m = m | np.logical_or.reduce([_desloca(m, dj, di, False) for dj, di in VIZ4])
    return m


def erodir(m, n):
    for _ in range(n):
        m = m & np.logical_and.reduce([_desloca(m, dj, di, False) for dj, di in VIZ4])
    return m


def preencher_buracos(m):
    fora = np.zeros_like(m)
    fora[0, :] = ~m[0, :]; fora[-1, :] = ~m[-1, :]; fora[:, 0] = ~m[:, 0]; fora[:, -1] = ~m[:, -1]
    while True:
        novo = fora | (dilatar(fora, 1) & ~m)
        if novo.sum() == fora.sum(): break
        fora = novo
    return ~fora


def area_construida(controle, teto, preso):
    preso = preso.copy()
    preso[0, :] = preso[-1, :] = preso[:, 0] = preso[:, -1] = False   # o "preso" do blender_exportar inclui a borda
    pegada = np.isfinite(controle) | np.isfinite(teto) | preso
    return preencher_buracos(erodir(dilatar(pegada, FECHAR), FECHAR) | pegada)


def chao_interno(controle, teto, piso_min, area):
    C, T = controle, teto
    rua = np.isfinite(C) & area
    G = np.where(rua, C, np.nan)
    vao = area & ~rua
    # 1) primeira estimativa: o piso de rua mais baixo que chega até o vão (propagação pelos vizinhos)
    while True:
        viz = np.fmin.reduce([_desloca(G, dj, di, np.nan) for dj, di in VIZ4])
        novo = vao & ~np.isfinite(G) & np.isfinite(viz)
        if not novo.any(): break
        G[novo] = viz[novo]
    # vãos sem rua nenhuma ligada (quintais fechados por casas): piso da casa mais baixa em volta
    sem = vao & ~np.isfinite(G)
    if sem.any():
        Tt = np.where(area, T, np.nan)
        while sem.any():
            viz = np.fmin.reduce([_desloca(np.where(np.isfinite(G), G, Tt), dj, di, np.nan) for dj, di in VIZ4])
            novo = sem & np.isfinite(viz)
            if not novo.any(): break
            G[novo] = viz[novo]; sem &= ~novo
        G[sem] = np.nanmin(np.where(area, G, np.nan))
    # 2) relaxação só dentro da área (Laplace; a borda da área não puxa nada): o vão vira rampa entre as ruas
    dentro = area.astype(float)
    for _ in range(600):
        s = sum(_desloca(np.where(area, G, 0.0), dj, di, 0.0) for dj, di in VIZ4)
        n = sum(_desloca(dentro, dj, di, 0.0) for dj, di in VIZ4)
        media = np.where(n > 0, s / np.maximum(n, 1), G)
        G = np.where(vao, media, G)
        lim = vao & np.isfinite(T)
        G[lim] = np.minimum(G[lim], T[lim] - .3)
    # 3) nunca acima de um piso a até 2 m nem do piso térreo das casas
    H = np.where(np.isfinite(piso_min), np.minimum(G, piso_min), G) - FOLGA
    casa = np.isfinite(T)
    H = np.where(casa, np.minimum(H, T - .3), H)
    return np.where(area, H, np.nan)


def muros(x0, y0, P, controle, teto, H, area):
    """Muros de arrimo nos desníveis da área construída. Cada muro fica na linha média entre o ponto alto e o baixo."""
    piso = np.fmin(controle, teto)
    ny, nx = piso.shape
    res = []

    def Hs(j, i):
        return H[j, i] if 0 <= j < ny and 0 <= i < nx and np.isfinite(H[j, i]) else np.nan

    for dj, di in VIZ4:
        for j in range(1, ny - 1):
            for i in range(1, nx - 1):
                if not area[j, i] or not np.isfinite(piso[j, i]): continue
                jb, ib = j + dj, i + di
                fa, fb = piso[j, i], piso[jb, ib]
                if area[jb, ib]:
                    if np.isfinite(fb) and fb >= fa - DEGRAU: continue
                    Hb = H[jb, ib]
                else:
                    # perímetro: fora da área o morro encosta na altura do chão da borda (faixa da Unity); o vão até
                    # o piso da casa vira fundação
                    Hb = H[j, i]
                if fa - .5 * (H[j, i] + Hb) <= DESNIVEL: continue
                # direção ao longo do muro (perpendicular a (di, dj))
                tj, ti = di, dj
                cx, cy = x0 + (i + .5 * di) * P, y0 + (j + .5 * dj) * P
                pontas = []
                for s in (-1, 1):
                    # ponto vizinho ao longo do muro, do lado alto: o topo acompanha a ladeira
                    ja, ia = j + s * tj, i + s * ti
                    fv = piso[ja, ia] if 0 <= ja < ny and 0 <= ia < nx else np.nan
                    topo = .5 * (fa + fv) if np.isfinite(fv) and abs(fv - fa) < DEGRAU else fa
                    base = np.nanmin([H[j, i], Hb, Hs(ja, ia), Hs(ja + dj, ia + di)]) - .3
                    pontas.append((cx + s * ti * P * .5, cy + s * tj * P * .5, base, topo - .05))
                (xa, ya, ba, ta), (xb, yb, bb, tb) = pontas
                res.append([xa, ya, xb, yb, ba, ta, bb, tb, float(di), float(dj)])
    # cantos emendados: muros que se tocam no mesmo ponto usam a mesma base (a mais baixa) e, na mesma face, o mesmo
    # topo (a média): sem dente de serra entre trechos de 2 m
    base, topo = {}, {}
    for m in res:
        for k in (0, 1):
            c = (round(m[2 * k], 2), round(m[2 * k + 1], 2))
            base[c] = min(base.get(c, 1e9), m[4 + 2 * k])
            topo.setdefault((c, m[8], m[9]), []).append(m[5 + 2 * k])
    for m in res:
        for k in (0, 1):
            c = (round(m[2 * k], 2), round(m[2 * k + 1], 2))
            m[4 + 2 * k] = base[c]
            m[5 + 2 * k] = float(np.mean(topo[(c, m[8], m[9])]))
    return [[round(v, 3) for v in m] for m in res]


def calcular(t):
    """Completa o dicionário do terreno.json com area, chao e muros."""
    A = lambda k: np.array([[np.nan if v is None else v for v in r] for r in t[k]], dtype=float)
    C, T, Pm = A('controle'), A('teto'), A('piso_min')
    preso = np.array(t['preso'], dtype=bool)
    area = area_construida(C, T, preso)
    H = chao_interno(C, T, Pm, area)
    M = muros(t['x0'], t['y0'], t['passo'], C, T, H, area)
    t['area'] = area.astype(int).tolist()
    t['chao'] = [[None if not np.isfinite(v) else round(float(v), 3) for v in r] for r in H]
    t['muros'] = M
    return dict(area=int(area.sum()), muros=len(M), vaos=int((area & ~np.isfinite(C) & ~np.isfinite(T)).sum()))


if __name__ == '__main__':
    import json, sys
    caminho = sys.argv[1]
    t = json.load(open(caminho))
    print('TERRENO_FAVELA', calcular(t))
    json.dump(t, open(sys.argv[2] if len(sys.argv) > 2 else caminho, 'w'))
