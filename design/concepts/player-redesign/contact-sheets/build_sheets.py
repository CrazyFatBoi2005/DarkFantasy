from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import json
root=Path(__file__).resolve().parents[1];cs=json.loads((root/'candidates/manifest.json').read_text());out=root/'contact-sheets'
font=ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf',23)
links=[]
for start in range(0,50,10):
 sheet=Image.new('RGB',(2500,1100),'#20241f');d=ImageDraw.Draw(sheet)
 for j,c in enumerate(cs[start:start+10]):
  im=Image.open(root/'candidates'/c['image']).convert('RGB');im.thumbnail((480,480));x=(j%5)*500+10;y=(j//5)*550+45;sheet.paste(im,(x,y));label=c['id']+' · '+c['name']; size=23
  while d.textlength(label,font=ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf',size))>480: size-=1
  d.text((x,y-32),label,font=ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf',size),fill='#eee6d0')
 name=f'Z{start+1:02d}-Z{start+10:02d}.jpg';sheet.save(out/name,quality=94);links.append(f'<h2>Z{start+1:02d}–Z{start+10:02d}</h2><a href="{name}"><img src="{name}"></a>')
(out/'index.html').write_text('<!doctype html><html lang="ru"><meta charset="utf-8"><title>Контактные листы</title><link rel="stylesheet" href="../review/style.css"><main><a href="../review/index.html">← Галерея</a><h1>Пять листов по десять кандидатов</h1><p>Для деталей откройте отдельные изображения в галерее.</p>'+''.join(links)+'</main></html>')
