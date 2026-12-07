"""Resumo e folhas de contato do ensaio KxPosturaFinal (antes x depois).

python Tools/Anatomia/postura_resumo.py <pasta_antes> <pasta_depois> <pasta_saida>

Gera <saida>/resumo.csv (uma linha por moto e estado, colunas antes/depois e se passa nos critérios da
ficha) e <saida>/<moto>_comparativo.png (fotos ANTES em cima, DEPOIS embaixo, mesmas vistas).
"""
import csv
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

COLUNAS = [
    ("gluteo_atras_borda_cm", "glúteo atrás da borda (cm)"),
    ("gluteo_frente_rampa_cm", "glúteo à frente da rampa (cm)"),
    ("folga_gluteo_mm", "folga glúteo (mm)"),
    ("residuo_assento_mm", "resíduo assento (mm)"),
    ("tronco_deg", "tronco (°)"),
    ("coxa_E_deg", "coxa E (°)"),
    ("coxa_D_deg", "coxa D (°)"),
    ("joelho_flex_E", "joelho E flex (°)"),
    ("cotovelo_flex_E", "cotovelo E (°)"),
    ("cotovelo_flex_D", "cotovelo D (°)"),
    ("joelho_moto_E_mm", "joelho–moto E (mm)"),
    ("joelho_moto_D_mm", "joelho–moto D (mm)"),
    ("pe_pedaleira_E_mm", "sola–pedaleira E (mm)"),
    ("pe_pedaleira_D_mm", "sola–pedaleira D (mm)"),
    ("pulso_E_mm", "pulso–manopla E (mm)"),
    ("pulso_D_mm", "pulso–manopla D (mm)"),
    ("dedos_manete_E_mm", "dedos–manete E (mm)"),
    ("dedos_manete_D_mm", "dedos–manete D (mm)"),
    ("penetracoes_1cm", "vértices >1 cm dentro"),
]
FAIXA_TRONCO = {"0": (15, 20), "1": (8, 14), "2": (0, 5), "3": (3, 10), "4": (8, 14),
                "5": (38, 45), "6": (18, 25), "7": (3, 10), "8": (18, 25)}
NORMAIS = {"parado", "rodando", "oficina", "esterco_esq", "esterco_dir"}


def ler(pasta):
    with (Path(pasta) / "postura.csv").open(encoding="utf-8-sig") as f:
        return {(r["moto"], r["estado"]): r for r in csv.DictReader(f, delimiter=";")}


def num(v):
    try:
        return float(v)
    except (TypeError, ValueError):
        return float("nan")


def criterios(r):
    """Falhas da linha DEPOIS em relação à ficha (só nos estados de pilotagem normal para tronco/coxa)."""
    falhas = []
    m, e = r["moto"], r["estado"]
    frente = num(r["gluteo_frente_rampa_cm"])
    if frente < (-6 if e == "grau" else 0):
        falhas.append("glúteo na rampa")
    if abs(num(r["residuo_assento_mm"])) > 3:
        falhas.append("resíduo assento")
    if e in NORMAIS - {"esterco_esq", "esterco_dir"}:
        lo, hi = FAIXA_TRONCO[m]
        t = num(r["tronco_deg"])
        if not lo - 2 <= t <= hi + 2:
            falhas.append(f"tronco {t:.0f}° fora {lo}-{hi}")
        for lado in "ED":
            c = num(r[f"coxa_{lado}_deg"])
            if not 10 <= c <= 40:
                falhas.append(f"coxa {lado} {c:.0f}°")
    for lado in "ED":
        p = num(r[f"pulso_{lado}_mm"])
        if p > 15:
            falhas.append(f"pulso {lado} {p:.0f} mm")
        j = num(r[f"joelho_moto_{lado}_mm"])
        if j < -10:
            falhas.append(f"joelho {lado} dentro {j:.0f} mm")
    return falhas


def resumo(antes, depois, saida):
    linhas = []
    for chave in sorted(depois, key=lambda k: (int(k[0]), k[1])):
        a, d = antes.get(chave, {}), depois[chave]
        linha = {"moto": chave[0], "nome": d["nome"], "estado": chave[1]}
        for col, _ in COLUNAS:
            linha[f"{col}_antes"] = a.get(col, "")
            linha[f"{col}_depois"] = d.get(col, "")
        f = criterios(d)
        linha["falhas_depois"] = " | ".join(f)
        linha["passa"] = "SIM" if not f else "NAO"
        linhas.append(linha)
    with (saida / "resumo.csv").open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(linhas[0].keys()), delimiter=";")
        w.writeheader()
        w.writerows(linhas)
    return linhas


def folha(moto, nome, antes, depois, saida, vistas):
    imgs = []
    for pasta in (antes, depois):
        fila = []
        for v in vistas:
            p = Path(pasta) / "fotos" / f"{moto}_{v}.png"
            fila.append(Image.open(p).convert("RGB") if p.exists() else None)
        imgs.append(fila)
    w, h = 480, 360
    folha_img = Image.new("RGB", (w * len(vistas), h * 2 + 40), (24, 24, 24))
    d = ImageDraw.Draw(folha_img)
    try:
        fonte = ImageFont.truetype("arial.ttf", 20)
    except OSError:
        fonte = ImageFont.load_default()
    d.text((8, 8), f"{nome} (tipo {moto}) — em cima ANTES, embaixo DEPOIS", fill=(255, 255, 255), font=fonte)
    for i, fila in enumerate(imgs):
        for j, im in enumerate(fila):
            if im is None:
                continue
            folha_img.paste(im.resize((w, h)), (j * w, 40 + i * h))
            d.text((j * w + 6, 40 + i * h + 4), ("ANTES " if i == 0 else "DEPOIS ") + vistas[j],
                   fill=(255, 230, 60), font=fonte)
    folha_img.save(saida / f"{moto}_{nome.replace(' ', '')}_comparativo.png")


if __name__ == "__main__":
    pa, pd, ps = (Path(x) for x in sys.argv[1:4])
    ps.mkdir(parents=True, exist_ok=True)
    antes, depois = ler(pa), ler(pd)
    linhas = resumo(antes, depois, ps)
    nomes = {k[0]: v["nome"] for k, v in depois.items()}
    vistas = ["parado_jogo", "parado_lado", "parado_close_quadril", "parado_close_maos", "parado_close_pe_esq",
              "frenagem_jogo", "grau_lado", "esterco_esq_jogo"]
    for moto, nome in sorted(nomes.items()):
        folha(moto, nome, pa, pd, ps, vistas)
    ok = sum(l["passa"] == "SIM" for l in linhas)
    print(f"{ok}/{len(linhas)} linhas passam nos critérios da ficha")
    for l in linhas:
        if l["passa"] != "SIM":
            print(l["moto"], l["nome"], l["estado"], "->", l["falhas_depois"])
