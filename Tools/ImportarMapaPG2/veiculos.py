"""Importa os modelos fornecidos, preservando os GUIDs do mapa e os arquivos de origem."""

import argparse
import collections
import hashlib
from pathlib import Path
import re
import shutil


MOTOS = "ZJ6 s1000rr AfricaTwin SA300 IBEX450 MT07 MSV4 R1250 Tiger Titan Titan2025 XRE Twiter".split()
ATIVAS = {"ZJ6", "s1000rr", "AfricaTwin", "MotocaLoko"}
LOCOMOCAO = ("Idle1", "WalkFwd", "WalkBwd", "WalkStrafeLeft", "WalkStrafeRight",
             "RunFwd", "RunBwd", "RunStrafeLeft", "RunStrafeRight")
GUID = re.compile(rb"guid: ([0-9a-f]{32})")
DOCUMENTO = re.compile(rb"(?m)^--- !u!(\d+) &(-?\d+)\r?\n")
OBJETO = re.compile(rb"(?m)^  m_GameObject: \{fileID: (-?\d+)\}")
PAI = re.compile(rb"(?m)^  m_Father: \{fileID: (-?\d+)\}")
NOME = re.compile(rb"(?m)^  m_Name: (.+?)\r?$")
ATIVOS = {"Mesh", "Material", "Texture2D", "Cubemap"}
PADRAO = {b"0000000000000000f000000000000000", b"0000000000000000e000000000000000"}
URP_LIT = b"933532a4fcc9baf4fa0491de14d08ed7"
PROXIES = {b"BodyMesh", b"Cube", b"Swing_Arm_Mesh", b"Dirt_Guard_Mesh",
           b"HandleMesh", b"Front_Wheel_Mesh", b"Back_Wheel_Mesh"}


def limpar_prefab(raw, moto):
    documentos = list(DOCUMENTO.finditer(raw))
    registros = {}
    for pos, cabecalho in enumerate(documentos):
        fim = documentos[pos + 1].start() if pos + 1 < len(documentos) else len(raw)
        tipo, id_local = cabecalho.groups()
        registros[id_local] = tipo, raw[cabecalho.start():fim]

    objetos = {i: NOME.search(b)[1] for i, (t, b) in registros.items() if t == b"1"}
    transforms = {i: (OBJETO.search(b)[1], PAI.search(b)[1])
                  for i, (t, b) in registros.items() if t == b"4"}

    def pertence(i):
        objeto, pai = transforms[i]
        if objetos[objeto] == b"Bike Model":
            return True
        if objetos[objeto] == b"Dummy_Mannequin":
            return False
        return pai != b"0" and pertence(pai)

    if moto:
        permitidos = {i for i in transforms if pertence(i)}
        raiz, = (i for i in permitidos if objetos[transforms[i][0]] == b"Bike Model")
    else:
        permitidos = set(transforms)
        raiz, = (i for i, (_, pai) in transforms.items() if pai == b"0")
    gameobjects = {transforms[i][0] for i in permitidos}
    tipos = {b"23", b"33"} if moto else {b"23", b"33", b"137"}
    visual = {i for i in gameobjects if not moto or objetos[i] not in PROXIES}
    componentes = {i for i, (t, b) in registros.items() if t in tipos and OBJETO.search(b)[1] in visual}
    usados = permitidos | gameobjects | componentes
    descartados = set(registros) - usados
    saida = [raw[:documentos[0].start()]]
    for i, (t, b) in registros.items():
        if i not in usados:
            continue
        if t in (b"1", b"4"):
            b = re.sub(rb"(?m)^  - (?:component: )?\{fileID: (-?\d+)\}\r?\n",
                       lambda m: b"" if m[1] in descartados else m[0], b)
        if i == raiz:
            b = PAI.sub(b"  m_Father: {fileID: 0}", b)
        saida.append(b)
    return b"".join(saida)


def importar(origem, destino):
    origem = origem / "Assets"
    base = destino / "Assets" / "KxMotos"
    guids = {}
    for meta in origem.rglob("*.meta"):
        guid = GUID.search(meta.read_bytes())
        if guid:
            guids[guid[1]] = meta.with_suffix("")

    trabalhos = {}
    tratados = set()
    faltam = collections.Counter()
    shaders = set()
    for nome in [*MOTOS, "MotocaLoko"]:
        arquivo = origem / "GameObject" / f"{nome}.prefab"
        bruto = limpar_prefab(arquivo.read_bytes(), nome not in {"MotocaLoko", "Twiter"})
        pasta = base / ("Resources/PG2Veiculos" if nome in ATIVAS else "PG2Veiculos/Catalogo")
        trabalhos[arquivo] = (pasta / arquivo.name, bruto)
    for nome in LOCOMOCAO:
        arquivo = origem / "AnimationClip" / f"{nome}.anim"
        destino_clip = base / "Resources" / "PG2Veiculos" / "Locomocao" / arquivo.name
        trabalhos[arquivo] = destino_clip, arquivo.read_bytes()

    while pendentes := set(trabalhos) - tratados:
        for arquivo in pendentes:
            tratados.add(arquivo)
            _, dados = trabalhos[arquivo]
            if dados is None:
                continue
            for guid in set(GUID.findall(dados)) - PADRAO:
                dep = guids.get(guid)
                if dep in trabalhos:
                    continue
                if dep is None:
                    faltam[guid.decode()] += 1
                    continue
                relativo = dep.relative_to(origem)
                if relativo.parts[0] == "Shader" and arquivo.suffix == ".mat":
                    # Os shaders exportados são aproximações que desenham apenas _MainTex.
                    shaders.add(guid)
                    continue
                if relativo.parts[0] not in ATIVOS or not dep.is_file():
                    raise ValueError(f"Dependência fora do escopo em {arquivo.name}: {relativo}")
                with dep.open("rb") as f:
                    yaml = f.read(8).startswith((b"%YAML", b"\xef\xbb\xbf%YAML"))
                trabalhos[dep] = base / "PG2Veiculos" / "Arte" / relativo, dep.read_bytes() if yaml else None
    if faltam:
        raise ValueError(f"Referências sem arquivo na origem: {dict(faltam)}")

    novo = {guid: hashlib.md5(b"KxMotos/PG2Veiculos/v1/" + guid).hexdigest().encode()
            for guid, arq in guids.items() if arq in trabalhos}

    def remapear(dados):
        return GUID.sub(lambda m: b"guid: " + (URP_LIT if m[1] in shaders else novo.get(m[1], m[1])), dados)

    for arquivo, (saida, dados) in trabalhos.items():
        saida.parent.mkdir(parents=True, exist_ok=True)
        saida_meta = Path(str(saida) + ".meta")
        origem_meta = Path(str(arquivo) + ".meta")
        meta = remapear(origem_meta.read_bytes())
        if saida_meta.exists() and GUID.search(saida_meta.read_bytes())[1] != GUID.search(meta)[1]:
            raise ValueError(f"O destino já contém outro asset: {saida}")
        if dados is None:
            shutil.copyfile(arquivo, saida)
        else:
            saida.write_bytes(remapear(dados))
        saida_meta.write_bytes(meta)
    megabytes = sum(saida.stat().st_size for saida, _ in trabalhos.values()) / 1_000_000
    print(f"{len(trabalhos)} assets ({megabytes:.1f} MB), {len(MOTOS)} motos, MotocaLoko e {len(LOCOMOCAO)} clipes.")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("origem", type=Path)
    cli.add_argument("destino", type=Path)
    args = cli.parse_args()
    importar(args.origem, args.destino)
