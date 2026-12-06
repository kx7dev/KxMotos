"""Gera alvos/simbolos TSV para ExportarFisica.java a partir do script.json do Il2CppDumper.

Uso: python preparar_ghidra.py libil2cpp.so script.json pasta_saida
Requer capstone e pyelftools. Os tamanhos sao limites pelo proximo simbolo, nao medidas de funcao.
"""
import argparse
from bisect import bisect_right
import json
from pathlib import Path

from capstone import Cs, CS_ARCH_ARM64, CS_MODE_ARM
from elftools.elf.elffile import ELFFile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("script_json", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--classe", help="Exporta todos os metodos desta classe; padrao: nucleo do controlador da moto.")
    parser.add_argument("--metodos", help="Restringe aos nomes separados por virgula (inclui get_ e .ctor).")
    args = parser.parse_args()
    data = json.loads(args.script_json.read_text(encoding="utf-8-sig"))
    methods = {m["Address"]: m for m in data["ScriptMethod"] if m["Address"] > 0}
    addresses = sorted(methods)
    core = {
        "ReadSteerInput", "AtualizarCurvaSuave", "UpdateYawRate", "UpdateWheelieRoll",
        "IntegrarMolaDoRoll", "UpdateStraightenOnPop", "WheelieBrakeUrgency",
        "WheelieBrakePressure", "UpdateBrakeRamp", "UpdateWheeliePhysics", "AddTurning",
        "leaningAnimation", "steeringAnimation", "EstercoPorVelocidade",
        "DeitaPorVelocidade", "FatorDeitaPorVelocidade", "EstadoDaCurvaParaAGuinada",
        "InclinacaoPelaCurvaSuave", "AlvoDaCurvaSuave", "VelocidadeParaSubir",
        "get_RawTurnAuthority", "get_WheelieLeanBlend", ".ctor", "CurvaPorPontos",
        "AddWheelieDrag",
    }
    selected = [m for m in methods.values()
                if (m["Name"].split("$$", 1)[0].rsplit(".", 1)[-1] == args.classe if args.classe else
                    "ArcadeBikeControllerPro" in m["Name"] and m["Name"].rsplit("$$", 1)[-1] in core)]
    if not selected:
        parser.error("Nao foram encontrados os metodos pedidos neste dump.")
    if args.metodos:
        names = set(args.metodos.split(","))
        selected = [m for m in selected if m["Name"].rsplit("$$", 1)[-1] in names]
        if not selected:
            parser.error("O filtro de metodos nao encontrou resultados.")

    def size(address):
        index = bisect_right(addresses, address)
        return min(30000, addresses[index] - address) if index < len(addresses) else 4

    wanted = {m["Address"] for m in selected}
    decoder = Cs(CS_ARCH_ARM64, CS_MODE_ARM)
    with args.binary.open("rb") as stream:
        elf = ELFFile(stream)
        segments = [s for s in elf.iter_segments() if s["p_type"] == "PT_LOAD"]
        for method in selected:
            address = method["Address"]
            for segment in segments:
                offset = address - segment["p_vaddr"]
                if not 0 <= offset < segment["p_filesz"]:
                    continue
                stream.seek(segment["p_offset"] + offset)
                code = stream.read(min(size(address), segment["p_filesz"] - offset))
                for ins in decoder.disasm(code, address):
                    if ins.mnemonic == "bl" and ins.op_str.startswith("#"):
                        target = int(ins.op_str[1:], 16)
                        if target in methods:
                            wanted.add(target)
                break

    def row(method):
        address = method["Address"]
        return f'{address:x}\t{method["Name"]}\t{method["TypeSignature"]}\t{method["Signature"]}\t{size(address)}'

    args.output.mkdir(parents=True, exist_ok=True)
    (args.output / "alvos.tsv").write_text("\n".join(row(m) for m in sorted(selected, key=lambda m: m["Address"])), encoding="utf-8")
    (args.output / "simbolos.tsv").write_text("\n".join(row(methods[a]) for a in sorted(wanted)), encoding="utf-8")
    print(f"{len(selected)} alvos; {len(wanted)} simbolos; saida: {args.output.resolve()}")


if __name__ == "__main__":
    main()
