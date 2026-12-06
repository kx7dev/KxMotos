"""Executa o construtor e o nucleo de molejo ARM64 da referencia fornecida.

Substitui somente libm, inicializacao de tipos e consulta de primeira pessoa (falsa).
As entradas de aceleracao ja filtradas sao explicitas; nao executa Unity ou APK.
"""
import argparse
import hashlib
import io
import json
import math
import struct
from pathlib import Path
from elftools.elf.elffile import ELFFile
from unicorn import Uc, UC_ARCH_ARM64, UC_MODE_ARM, UC_HOOK_CODE
from unicorn.arm64_const import *


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    blob = args.binary.read_bytes()
    sha = hashlib.sha256(blob).hexdigest()
    assert sha == "9e6d77ac3ae48f1f3773e6fc6799830d86467c069dbe39b84a546c5492bf13b4"
    elf = ELFFile(io.BytesIO(blob))
    segments = [s for s in elf.iter_segments() if s["p_type"] == "PT_LOAD"]
    cpu = Uc(UC_ARCH_ARM64, UC_MODE_ARM)
    cpu.mem_map(0, (max(s["p_vaddr"] + s["p_memsz"] for s in segments) + 4095) & ~4095)
    for segment in segments:
        cpu.mem_write(segment["p_vaddr"], segment.data())
    for section in elf.iter_sections():
        if section["sh_type"] == "SHT_RELA":
            for reloc in section.iter_relocations():
                if reloc["r_info_type"] == 1027:
                    cpu.mem_write(reloc["r_offset"], struct.pack("<Q", reloc["r_addend"]))
    cpu.mem_map(0x10000000, 0x100000)
    cpu.mem_map(0x20000000, 0x100000)
    cpu.reg_write(UC_ARM64_REG_CPACR_EL1, 3 << 20)
    obj, klass, zero, stop = 0x10000000, 0x10080000, 0x10090000, 0x100ff000

    def wf(address, value): cpu.mem_write(address, struct.pack("<f", value))
    def rf(address): return struct.unpack("<f", cpu.mem_read(address, 4))[0]
    def sf(reg, value): cpu.reg_write(reg, struct.unpack("<I", struct.pack("<f", value))[0])
    def f(reg): return struct.unpack("<f", struct.pack("<I", cpu.reg_read(reg)))[0]
    def ptr(address, value): cpu.mem_write(address, struct.pack("<Q", value))
    ptr(klass + 0xb8, zero)
    cpu.mem_write(klass + 0xe4, b"\1\0\0\0")

    def hook(emu, address, size, unused):
        if address == 0x5dfc830: sf(UC_ARM64_REG_S0, math.exp(f(UC_ARM64_REG_S0)))
        elif address == 0x5dfc810: sf(UC_ARM64_REG_S0, math.cos(f(UC_ARM64_REG_S0)))
        elif address == 0x5dfc820: sf(UC_ARM64_REG_S0, math.sin(f(UC_ARM64_REG_S0)))
        elif address == 0x5dfc800:
            angle = f(UC_ARM64_REG_S0)
            wf(cpu.reg_read(UC_ARM64_REG_X0), math.sin(angle))
            wf(cpu.reg_read(UC_ARM64_REG_X1), math.cos(angle))
        elif address == 0x28c17bc: ptr(cpu.reg_read(UC_ARM64_REG_X0), klass)
        elif address in (0x28c193c, 0x5296388): pass
        elif address in (0x313ea10, 0x313e814): cpu.reg_write(UC_ARM64_REG_X0, 0)
        elif address == 0x5a9d0c0: sf(UC_ARM64_REG_S0, 0.01)
        elif address == 0x5a988fc:
            cpu.reg_write(UC_ARM64_REG_X0, int(cpu.reg_read(UC_ARM64_REG_X0) != cpu.reg_read(UC_ARM64_REG_X1)))
        else: return
        cpu.reg_write(UC_ARM64_REG_PC, cpu.reg_read(UC_ARM64_REG_LR))

    cpu.hook_add(UC_HOOK_CODE, hook)

    def call(address, value=0):
        cpu.reg_write(UC_ARM64_REG_X0, obj)
        cpu.reg_write(UC_ARM64_REG_X1, 0)
        cpu.reg_write(UC_ARM64_REG_LR, stop)
        cpu.reg_write(UC_ARM64_REG_SP, 0x200ff000)
        sf(UC_ARM64_REG_S0, value)
        try: cpu.emu_start(address, stop, count=100000)
        except Exception:
            print("Falha", hex(address), "PC", hex(cpu.reg_read(UC_ARM64_REG_PC)))
            raise
        assert cpu.reg_read(UC_ARM64_REG_PC) == stop
        return f(UC_ARM64_REG_S0)

    fields = {
        "quadrilPos": 0x28, "quadrilRot": 0x2c, "colunaRot": 0x30, "joelho": 0x34,
        "colunaPonta": 0x38, "velNormal": 0x3c, "velAlta": 0x40, "leanSpeed": 0x44,
        "transicao": 0x48, "contrapesoGrau": 0x68, "contrapesoNormal": 0x6c,
        "peitoCurva": 0x70, "peitoExpoente": 0x74, "curvaSemTorcer": 0x78,
        "grauLeanMin": 0x7c, "grauBoostSubida": 0x80, "grauLeanSpeed": 0x84,
        "grauTransicao": 0x88, "grauFullAngle": 0x8c, "segueRoll": 0x90,
        "releaseRate": 0x94, "antecipacao": 0x98, "intensidade": 0xbc, "frequencia": 0xc0,
        "amortecimento": 0xc4, "frenteTras": 0xc8, "lateral": 0xcc, "vertical": 0xd0,
        "tronco": 0xd4, "cabeca": 0xd8, "limite": 0xdc, "noGrau": 0xe0,
        "primeiraPessoa": 0xe4, "gingaAmplitude": 0xe8, "gingaRitmo": 0xec, "gingaAteKmh": 0xf0,
    }
    call(0x2e0f9a4)
    result = {"sha256": sha, "substituicoes": ["libm da plataforma", "metadados sem efeito", "primeira pessoa falsa", "aceleracao filtrada explicita"],
              "defaults": {name: rf(obj + offset) for name, offset in fields.items()}, "ensaios": {}}
    for name, acceleration in (("aceleracao", (0, 0, 5)), ("freada", (0, 0, -7)), ("curva", (6, 0, 0)), ("impacto", (0, 15, 0))):
        cpu.mem_write(obj, b"\0" * 0x500)
        call(0x2e0f9a4)
        cpu.mem_write(obj + 0xb8, b"\1")
        samples = []
        for frame in range(1, 151):
            for i, value in enumerate(acceleration): wf(obj + 0x3c8 + 4 * i, value if frame <= 50 else 0)
            call(0x2e09f4c, 0.01)
            if frame in (1, 10, 25, 50, 60, 75, 100, 150):
                samples.append({"frame": frame, "x": [rf(obj + 0x3b0 + 4*i) for i in range(3)],
                                "v": [rf(obj + 0x3bc + 4*i) for i in range(3)],
                                "quadril": [rf(obj + 0x414 + 4*i) for i in range(3)],
                                "rotacao": [rf(obj + 0x420 + 4*i) for i in range(3)]})
        result["ensaios"][name] = samples
    cpu.mem_write(obj, b"\0" * 0x500)
    call(0x2e0f9a4)
    bike, wheelie = 0x10001000, 0x10002000
    ptr(obj + 0x20, bike)
    ptr(bike + 0x48, wheelie)
    wf(wheelie + 0xa4, 16)
    wf(obj + 0x320, 1)
    result["contrapeso"] = []
    previous = 0
    for frame in range(1, 151):
        roll = 12 * min(frame / 25, 1) if frame <= 50 else 12 - 24 * min((frame-50) / 60, 1)
        rate = (roll - previous) / 0.01
        previous = roll
        wf(bike + 0x18c, roll)
        wf(bike + 0x244, rate)
        wf(bike + 0x258, 1 if frame <= 50 else -1)
        value = call(0x2e0c9d8)
        if frame in (1, 10, 25, 50, 60, 75, 90, 110, 150):
            result["contrapeso"].append({"frame": frame, "roll": roll, "rate": rate, "body": value})
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps(result["defaults"], indent=2))
    print("Ensaios gravados:", args.output.resolve())


if __name__ == "__main__":
    main()
