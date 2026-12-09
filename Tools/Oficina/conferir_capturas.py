"""Folhas de contato a partir de capturas reais. Não altera imagens nem produz aprovação automática."""
import csv, pathlib
from PIL import Image, ImageDraw, ImageFont
ROOT=pathlib.Path(__file__).resolve().parents[2]
PASTA=ROOT/'Logs/revisao_oficina/modular'
OUT=ROOT/'Logs/revisao_oficina/visual'; OUT.mkdir(parents=True,exist_ok=True)
font=ImageFont.truetype('C:/Windows/Fonts/consola.ttf',17)
rows=list(csv.DictReader((ROOT/'Logs/revisao_oficina/auditoria/catalogo.csv').open(encoding='utf-8-sig'),delimiter=';'))
items=[r for r in rows if r['categoria']!='Escape']
for page in range((len(items)+8)//9):
 img=Image.new('RGB',(1350,1080),'#20242a');draw=ImageDraw.Draw(img)
 for cell,r in enumerate(items[page*9:page*9+9]):
  name=f"peca_{r['moto']}_{r['categoria']}_{r['peca']}.png";p=PASTA/name
  if not p.exists():raise FileNotFoundError(p)
  pic=Image.open(p);pic.thumbnail((450,325));x=cell%3*450;y=cell//3*360
  img.paste(pic,(x,y+30));draw.text((x+5,y+5),f"{r['moto']} {r['categoria']} {r['peca']}",font=font,fill='white')
 img.save(OUT/f'pecas_{page+1}.png')
print(f'{len(items)} alternativas não escape em {(len(items)+8)//9} folhas. Escapes: seis galerias reais, na ordem do catálogo por moto.')
