"""Executa apenas helpers matemáticos ARM64 em Unicorn, com chamadas Unity substituídas explicitamente.
Não executa APK, rede, arquivos ou código de inicialização do jogo. Saída serve de referência numérica.
"""
import argparse, hashlib, io, json, math, struct
from pathlib import Path
from elftools.elf.elffile import ELFFile
from unicorn import Uc, UC_ARCH_ARM64, UC_MODE_ARM, UC_HOOK_CODE
from unicorn.arm64_const import *

p=argparse.ArgumentParser()
p.add_argument('binario',type=Path); p.add_argument('saida',type=Path)
a=p.parse_args(); blob=a.binario.read_bytes()
sha=hashlib.sha256(blob).hexdigest()
assert sha=='9e6d77ac3ae48f1f3773e6fc6799830d86467c069dbe39b84a546c5492bf13b4', 'Build da referência mudou'
ef=ELFFile(io.BytesIO(blob)); segments=[s for s in ef.iter_segments() if s['p_type']=='PT_LOAD']
u=Uc(UC_ARCH_ARM64,UC_MODE_ARM)
end=max(s['p_vaddr']+s['p_memsz'] for s in segments)
u.mem_map(0,(end+4095)&~4095)
for s in segments: u.mem_write(s['p_vaddr'],s.data())
for sec in ef.iter_sections():
    if sec['sh_type']=='SHT_RELA':
        for r in sec.iter_relocations():
            if r['r_info_type']==1027: u.mem_write(r['r_offset'],struct.pack('<Q',r['r_addend']))
u.mem_map(0x10000000,0x100000); u.mem_map(0x20000000,0x100000)
u.reg_write(UC_ARM64_REG_CPACR_EL1,3<<20)
obj,cfg,settings,curve=0x10000000,0x10001000,0x10002000,0x10003000
stop=0x100ff000
def sf(reg,v): u.reg_write(reg,struct.unpack('<I',struct.pack('<f',v))[0])
def rf(reg): return struct.unpack('<f',struct.pack('<I',u.reg_read(reg)))[0]
def wf(addr,v): u.mem_write(addr,struct.pack('<f',v))
def f(addr): return struct.unpack('<f',u.mem_read(addr,4))[0]
def ptr(addr,v): u.mem_write(addr,struct.pack('<Q',v))
dt=0.01; curve_value=0; clock=0
def hook(emu,addr,size,data):
    known=True
    if addr==0x5dfc830: sf(UC_ARM64_REG_S0,math.exp(rf(UC_ARM64_REG_S0)))
    elif addr==0x5dfc860: sf(UC_ARM64_REG_S0,math.log(rf(UC_ARM64_REG_S0)))
    elif addr==0x5dfc8a0: sf(UC_ARM64_REG_S0,math.tan(rf(UC_ARM64_REG_S0)))
    elif addr==0x5dfc8d0: sf(UC_ARM64_REG_S0,math.atan(rf(UC_ARM64_REG_S0)))
    elif addr==0x5dfc760: sf(UC_ARM64_REG_S0,math.asin(rf(UC_ARM64_REG_S0)))
    elif addr==0x5dfc770:
        v=struct.unpack('<d',struct.pack('<Q',u.reg_read(UC_ARM64_REG_D0)))[0]
        u.reg_write(UC_ARM64_REG_D0,struct.unpack('<Q',struct.pack('<d',math.acos(v)))[0])
    elif addr==0x5dfc800:
        v=rf(UC_ARM64_REG_S0); wf(u.reg_read(UC_ARM64_REG_X0),math.sin(v)); wf(u.reg_read(UC_ARM64_REG_X1),math.cos(v))
    elif addr==0x5a37160: sf(UC_ARM64_REG_S0,curve_value) # Evaluate somente nos pontos recuperados.
    elif addr in (0x5a9d0c0,0x5a9d188): sf(UC_ARM64_REG_S0,dt)
    elif addr==0x5a9cff0: sf(UC_ARM64_REG_S0,clock)
    elif addr==0x5b3af38: sf(UC_ARM64_REG_S0,200)
    elif addr==0x5296388: pass
    elif addr==0x2de8ab4: u.mem_write(obj+0x2f9,b'\1')
    elif addr==0x28c17bc:
        slot=u.reg_read(UC_ARM64_REG_X0)
        assert slot!=0, 'Slot de metadados nulo'
        ptr(slot,obj+0x80000); u.mem_write(obj+0x800e4,b'\1\0\0\0')
    elif addr==0x28c193c: pass # inicialização de classe, sem efeito nestes helpers.
    elif addr==0x5a9707c: u.reg_write(UC_ARM64_REG_X0,int(u.reg_read(UC_ARM64_REG_X0)==u.reg_read(UC_ARM64_REG_X1)))
    else: known=False
    if known: u.reg_write(UC_ARM64_REG_PC,u.reg_read(UC_ARM64_REG_LR))
u.hook_add(UC_HOOK_CODE,hook)
def call(addr,args=(),self=obj):
    u.reg_write(UC_ARM64_REG_X0,self); u.reg_write(UC_ARM64_REG_X1,0)
    u.reg_write(UC_ARM64_REG_LR,stop); u.reg_write(UC_ARM64_REG_SP,0x200ff000)
    for reg,v in zip((UC_ARM64_REG_S0,UC_ARM64_REG_S1,UC_ARM64_REG_S2,UC_ARM64_REG_S3,UC_ARM64_REG_S4),args):sf(reg,v)
    try: u.emu_start(addr,stop,count=100000)
    except Exception:
        print('Falha em',hex(addr),'PC',hex(u.reg_read(UC_ARM64_REG_PC)))
        raise
    assert u.reg_read(UC_ARM64_REG_PC)==stop,hex(u.reg_read(UC_ARM64_REG_PC))
    return rf(UC_ARM64_REG_S0)
result={'sha256':sha,'substituicoes':['expf/logf pelo math da plataforma','Time.deltaTime/fixedDeltaTime explícito','metadados sem efeito','Object== por identidade','AnimationCurve.Evaluate somente em chaves recuperadas'],'subida':[],'esterco':[],'autoridade':[],'mola':[],'curva_suave':[]}
for altura in (2,10,20,40):
    for segura in (80,272):
        for damping in (2.2,5.2):
            result['subida'].append([altura,segura,damping,call(0x2de8944,(altura,segura,damping))])
ptr(obj+0x40,settings); ptr(settings+0x98,curve)
wf(settings+0xa8,32.4); wf(settings+0x2c,32.4); wf(settings+0xac,45); wf(obj+0x88,1.44)
for kmh,rate in ((0,110),(10,110),(20,115),(30,115),(40,112),(60,105),(90,92),(150,65)):
    wf(obj+0x15c,kmh/3.6); curve_value=rate
    result['esterco'].append([kmh,rate,call(0x2de8254)])
ptr(obj+0x48,cfg); wf(cfg+0x18,92); wf(cfg+0x1c,30)
for grau in (0,20,62,70,80,92,110):
    wf(obj+0x178,grau)
    result['autoridade'].append([grau,call(0x2ddd170)])
for dt in (0.005,0.01,0.02,0.03333333):
    wf(obj+0x18c,0); wf(obj+0x244,0)
    for i in range(round(0.5/dt)):
        call(0x2de8c1c,(24,85,17,120,dt))
    result['mola'].append([dt,round(0.5/dt),f(obj+0x18c),f(obj+0x244)])
u.mem_write(obj,b'\0'*0x500); ptr(obj+0x40,settings); ptr(obj+0x48,cfg)
wf(settings+0x34,5); wf(settings+0x7c,0.8); wf(settings+0x80,0.25)
wf(settings+0x78,1); wf(settings+0x94,1); wf(cfg+0x14c,2); wf(cfg+0x150,4)
wf(obj+0x15c,8); wf(obj+0x1ec,1); u.mem_write(obj+0x140,b'\1'); dt=0.01
for i in range(100):
    wf(obj+0x160,1 if i<50 else -1)
    call(0x2de09f8)
    if i in (0,9,19,34,49,59,69,84,99):
        result['curva_suave'].append([i+1]+[f(obj+o) for o in (0x270,0x274,0x278,0x27c,0x280,0x284,0x288,0x28c)])

# Núcleo angular completo: plano, 10 m/s constantes, 200 kg, curva de aceleração ausente
# (portanto sem fade por velocidade), acelerador e puxada por 1 s, depois freio cheio.
u.mem_write(obj,b'\0'*0x500); u.mem_write(cfg,b'\0'*0x500)
call(0x2e0802c,self=cfg)
inp,refs,body=0x10004000,0x10005000,0x10006000
ptr(obj+0x20,inp); ptr(obj+0x28,refs); ptr(refs+0x70,body)
ptr(obj+0x40,settings); ptr(obj+0x48,cfg); ptr(obj+0x800b8,obj+0x90000)
wf(obj+0x9001c,1); wf(obj+0xd4,1); wf(obj+0xac,1)
wf(obj+0x15c,10); wf(obj+0x2d4,10); wf(obj+0x1b4,1); wf(obj+0x1d8,200)
wf(settings+0xbc,9.81); u.mem_write(obj+0x2f8,b'\1'); u.mem_write(obj+0x142,b'\1')
result['grau_plano']=[]
for i in range(250):
    clock=(i+1)*dt
    wf(inp+0x10,1 if i<100 else 0); wf(inp+0x28,1 if i<100 else 0)
    wf(obj+0x25c,0 if i<100 else 1)
    call(0x2de4f5c)
    if i in (0,9,19,39,59,79,99,109,119,139,159,199,249):
        result['grau_plano'].append([i+1,f(obj+0x178),f(obj+0x180)])
a.saida.parent.mkdir(parents=True,exist_ok=True)
a.saida.write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps(result,indent=2))
