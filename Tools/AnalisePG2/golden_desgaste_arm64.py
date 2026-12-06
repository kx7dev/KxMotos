"""Executa GastarCarenagem da biblioteca fornecida; substitui somente Unity/renderização/metadados.
Offsets abaixo foram confirmados no método ARM64 do hash indicado, não se aplicam a outras versões.
"""
import argparse
import hashlib
import io
import json
import struct
from elftools.elf.elffile import ELFFile
from unicorn import Uc, UC_ARCH_ARM64, UC_MODE_ARM, UC_HOOK_CODE
from unicorn.arm64_const import *


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("binary"); p.add_argument("output"); args = p.parse_args()
    blob = open(args.binary, "rb").read()
    sha = hashlib.sha256(blob).hexdigest()
    assert sha == "9e6d77ac3ae48f1f3773e6fc6799830d86467c069dbe39b84a546c5492bf13b4"
    elf = ELFFile(io.BytesIO(blob)); cpu = Uc(UC_ARCH_ARM64, UC_MODE_ARM)
    segs = [s for s in elf.iter_segments() if s["p_type"] == "PT_LOAD"]
    cpu.mem_map(0, (max(s["p_vaddr"] + s["p_memsz"] for s in segs) + 4095) & ~4095)
    for s in segs: cpu.mem_write(s["p_vaddr"], s.data())
    for s in elf.iter_sections():
        if s["sh_type"] == "SHT_RELA":
            for r in s.iter_relocations():
                if r["r_info_type"] == 1027: cpu.mem_write(r["r_offset"], struct.pack("<Q", r["r_addend"]))
    cpu.mem_map(0x10000000, 0x100000); cpu.mem_map(0x20000000, 0x100000)
    cpu.reg_write(UC_ARM64_REG_CPACR_EL1, 3 << 20)
    obj, klass, stop = 0x10000000, 0x10080000, 0x100ff000
    def wf(a, v): cpu.mem_write(a, struct.pack("<f", v))
    def rf(a): return struct.unpack("<f", cpu.mem_read(a, 4))[0]
    def sf(v): cpu.reg_write(UC_ARM64_REG_S0, struct.unpack("<I", struct.pack("<f", v))[0])
    def ptr(a, v): cpu.mem_write(a, struct.pack("<Q", v))
    ptr(klass + 0xb8, obj + 0x90000); cpu.mem_write(klass + 0xe4, b"\1\0\0\0")
    def hook(emu, address, size, data):
        if address == 0x28c17bc: ptr(cpu.reg_read(UC_ARM64_REG_X0), klass)
        elif address == 0x28c193c: pass
        elif address == 0x5a9707c: cpu.reg_write(UC_ARM64_REG_X0, 0)
        elif address == 0x2cc05b4: sf(80)
        elif address == 0x2cc0060: sf(100)
        elif address in (0x2cca3bc, 0x2cca754, 0x2ccbfb0): pass
        else: return
        cpu.reg_write(UC_ARM64_REG_PC, cpu.reg_read(UC_ARM64_REG_LR))
    cpu.hook_add(UC_HOOK_CODE, hook)
    def call(gasto, metros):
        cpu.mem_write(obj + 0xb0, b"\1"); cpu.mem_write(obj + 0x3e0, b"\1")
        ptr(obj + 0xa8, obj + 0x10000)
        wf(obj + 0xb8, 250); wf(obj + 0xbc, 3); wf(obj + 0x3c0, gasto); wf(obj + 0x3e4, 1000)
        cpu.reg_write(UC_ARM64_REG_X0, obj); cpu.reg_write(UC_ARM64_REG_X1, 0)
        cpu.reg_write(UC_ARM64_REG_LR, stop); cpu.reg_write(UC_ARM64_REG_SP, 0x200ff000); sf(metros)
        cpu.emu_start(0x2cc7fe8, stop, count=100000)
        assert cpu.reg_read(UC_ARM64_REG_PC) == stop, hex(cpu.reg_read(UC_ARM64_REG_PC))
        return rf(obj + 0x3c0)
    casos = []
    for gasto, metros in ((0, 1), (.5, 1), (.9, 1), (.4, 0), (.4, -3), (.999, 100)):
        nativo = call(gasto, metros)
        esperado = min(1, gasto + metros / (250 * (1 + 2 * gasto))) if metros > 0 else gasto
        assert abs(nativo - esperado) < 1e-7
        casos.append(dict(gasto=gasto, metros=metros, nativo=nativo))
    result = dict(sha256=sha, rva="0x2CC7FE8", metros_base=250, lentidao_banco=3,
                  substituicoes=["metadados", "Unity Object equality", "getters de geometria", "renderização e peças"], casos=casos)
    with open(args.output, "w", encoding="utf-8") as f: json.dump(result, f, indent=2)
    print(f"{len(casos)} casos conferidos no ARM64")


if __name__ == "__main__": main()
