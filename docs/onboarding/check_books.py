from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
from html.parser import HTMLParser
import fitz,json,re

B=Path(__file__).resolve().parent
QA=B.parent.parent/'output'/'onboarding-qa'
import sys
sys.path.insert(0,str(B.parent.parent/'tools'/'uhpa'))
from font_paths import find_font
font=ImageFont.truetype(find_font(),18)
for folder in sorted(QA.iterdir()):
 if not folder.is_dir():continue
 files=sorted(folder.glob('page-*.png'))
 for start in range(0,len(files),6):
  board=Image.new('RGB',(1350,1320),'#b8bcc0');d=ImageDraw.Draw(board)
  for j,p in enumerate(files[start:start+6]):
   im=Image.open(p).convert('RGB');im.thumbnail((440,625))
   x=(j%3)*450;y=(j//3)*660
   board.paste(im,(x,y+28));d.text((x+8,y+3),p.stem,font=font,fill='black')
  board.save(folder/f'contact-{start//6+1:02}.jpg',quality=88)

class Links(HTMLParser):
 def __init__(self):super().__init__();self.links=[];self.ids=set()
 def handle_starttag(self,tag,attrs):
  a=dict(attrs)
  if 'id' in a:self.ids.add(a['id'])
  for key in ['href','src']:
   if key in a:self.links.append(a[key])

report={}
for p in (B/'books').glob('*.pdf'):
 doc=fitz.open(p);issues=[];short=[]
 for n,page in enumerate(doc):
  words=page.get_text('words')
  for w in words:
   if w[0]<45 or w[2]>page.rect.width-44 or w[1]<30 or w[3]>page.rect.height-22:issues.append((n+1,w[4]))
  if n>2 and len(words)<80:short.append((n+1,len(words)))
  assert '\ufffd' not in page.get_text()
 report[p.name]={'pages':len(doc),'bounds_issues':issues,'short_pages':short,'links':sum(len(x.get_links()) for x in doc)}
for p in (B/'books').glob('*.html'):
 c=Links();c.feed(p.read_text(encoding='utf-8'))
 for link in c.links:
  if link.startswith(('https:','http:')):continue
  assert link[1:] in c.ids if link.startswith('#') else (p.parent/link).exists(),(p,link)
(QA/'report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
