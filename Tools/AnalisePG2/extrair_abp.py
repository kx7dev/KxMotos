"""Desmonta funções de mobilidade do binário fornecido; não executa o jogo nem altera a referência."""
import argparse
import hashlib
import io
import re
import struct
from pathlib import Path
from capstone import Cs, CS_ARCH_ARM64, CS_MODE_ARM
from capstone.arm64_const import ARM64_OP_IMM, ARM64_OP_MEM, ARM64_OP_REG
from elftools.elf.elffile import ELFFile

p = argparse.ArgumentParser()
p.add_argument("binario", type=Path)
p.add_argument("dump", type=Path)
p.add_argument("saida", type=Path)
a = p.parse_args()
blob = a.binario.read_bytes()
elf = ELFFile(io.BytesIO(blob))
segments = [s for s in elf.iter_segments() if s['p_type'] == 'PT_LOAD']

def ler(va, n):
    for s in segments:
        if s['p_vaddr'] <= va and va + n <= s['p_vaddr'] + s['p_filesz']:
            offset = va - s['p_vaddr'] + s['p_offset']
            return blob[offset:offset+n]
    return b''

names, targets = {}, {}
kind, addr = '', None
for line in a.dump.open(encoding='utf-8-sig'):
    m = re.match(r'.*\b(?:class|struct) (\S+).*TypeDefIndex', line)
    if m:
        kind = m[1]
    m = re.search(r'// RVA: (0x[0-9A-F]+)', line)
    if m:
        addr = int(m[1], 16)
    elif addr is not None and '(' in line and '{ }' in line:
        signature = line.strip().split(' { }')[0]
        names[addr] = kind + '::' + signature
        if kind.startswith('ArcadeBikeControllerPro'):
            targets[addr] = names[addr]
        addr = None

all_addr = sorted(names)
next_addr = dict(zip(all_addr, all_addr[1:]))
dis = Cs(CS_ARCH_ARM64, CS_MODE_ARM)
dis.detail = True
out = [f'SHA256 libil2cpp.so: {hashlib.sha256(blob).hexdigest()}',
       f'ELF: {elf.get_machine_arch()} {elf.elfclass} bits',
       'RVA e nomes vêm do dump; literais são lidos diretamente dos segmentos ELF.']
for va, name in sorted(targets.items()):
    end = next_addr.get(va, va + 0x100)
    if end - va > 30000:
        continue
    out.append(f'\n===== {name} @ {va:#x}, {end-va} bytes =====')
    regs = {}
    for ins in dis.disasm(ler(va, end-va), va):
        note = ''
        ops = ins.operands
        if ins.mnemonic in ('adr', 'adrp') and len(ops) == 2:
            regs[ops[0].reg] = ops[1].imm
        elif ins.mnemonic == 'add' and len(ops) == 3 and ops[2].type == ARM64_OP_IMM:
            if ops[1].reg in regs:
                regs[ops[0].reg] = regs[ops[1].reg] + ops[2].imm
        elif ins.mnemonic in ('ldr', 'ldur', 'ldp') and len(ops) >= 2 and ops[-1].type == ARM64_OP_MEM:
            mem = ops[-1].mem
            if mem.base in regs and not mem.index:
                at = regs[mem.base] + mem.disp
                data = ler(at, 16)
                if data:
                    floats = struct.unpack('<4f', data)
                    note = f' ; [{at:#x}] floats={floats}, hex={data.hex()}'
        elif ins.mnemonic in ('bl', 'b') and ops and ops[0].type == ARM64_OP_IMM:
            note = ' ; ' + names.get(ops[0].imm, '')
        out.append(f'{ins.address:08x} {ins.mnemonic:8} {ins.op_str}{note}')
a.saida.parent.mkdir(parents=True, exist_ok=True)
a.saida.write_text('\n'.join(out), encoding='utf-8')
print(f'{len(targets)} funções encontradas; relatório: {a.saida}')
