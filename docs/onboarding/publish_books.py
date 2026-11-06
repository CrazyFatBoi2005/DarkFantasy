from pathlib import Path
import re, html, json
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, Image, PageBreak, Preformatted, Table, TableStyle, KeepTogether
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib import colors
from reportlab.lib.enums import TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus.tableofcontents import TableOfContents
from PIL import Image as PILImage
import fitz

BASE=Path(__file__).resolve().parent
REPO=BASE.parent.parent
OUT=BASE/'books'; OUT.mkdir(exist_ok=True)
QA=REPO/'output'/'onboarding-qa'; QA.mkdir(parents=True,exist_ok=True)
import sys
sys.path.insert(0,str(REPO/'tools'/'uhpa'))
from font_paths import find_font
for name in ['Body','Bold','Italic','Mono']:
 pdfmetrics.registerFont(TTFont(name,find_font(name)))
pdfmetrics.registerFontFamily('Body',normal='Body',bold='Bold',italic='Italic',boldItalic='Bold')
styles={
 'p':ParagraphStyle('p',fontName='Body',fontSize=11.5,leading=17,spaceAfter=8,textColor=colors.HexColor('#20252b')),
 'h2':ParagraphStyle('h2',fontName='Bold',fontSize=19,leading=24,spaceBefore=23,spaceAfter=14,keepWithNext=True),
 'h3':ParagraphStyle('h3',fontName='Bold',fontSize=12,leading=17,spaceBefore=12,spaceAfter=7,keepWithNext=True),
 'title':ParagraphStyle('title',fontName='Bold',fontSize=35,leading=42,spaceAfter=24),
 'subtitle':ParagraphStyle('subtitle',fontName='Body',fontSize=17,leading=25,spaceAfter=25),
 'small':ParagraphStyle('small',fontName='Body',fontSize=9,leading=13,spaceAfter=9,textColor=colors.HexColor('#57616a')),
 'cell':ParagraphStyle('cell',fontName='Body',fontSize=9,leading=13,spaceAfter=2),
 'code':ParagraphStyle('code',fontName='Mono',fontSize=9.5,leading=13.5,backColor=colors.HexColor('#f0f2f4'),borderPadding=10,spaceBefore=8,spaceAfter=12),
}

def inline(s):
 s=html.escape(s)
 s=re.sub(r'`([^`]+)`',r'<font name="Mono">\1</font>',s)
 s=re.sub(r'\*\*([^*]+)\*\*',r'<b>\1</b>',s)
 s=re.sub(r'\[([^\]]+)\]\(([^)]+)\)',r'<a href="\2" color="#245c83">\1</a>',s)
 return s

def parse(s):
 lines=s.splitlines();result=[];i=0
 while i<len(lines):
  l=lines[i].strip()
  if not l or l=='---':i+=1;continue
  if l.startswith('```'):
   code=[];i+=1
   while i<len(lines) and not lines[i].startswith('```'):code.append(lines[i]);i+=1
   result.append(('code','\n'.join(code)));i+=1;continue
  if l.startswith('!['):
   m=re.match(r'!\[(.*?)\]\((.*?)\)',l);result.append(('image',(m[1],m[2])));i+=1;continue
  if l.startswith('VIDEO '):result.append(('video',l[6:]));i+=1;continue
  if l.startswith('|'):
   rows=[]
   while i<len(lines) and lines[i].strip().startswith('|'):
    cells=[c.strip() for c in lines[i].strip().strip('|').split('|')]
    if not all(re.match(r'^:?-+:?$',c) for c in cells):rows.append(cells)
    i+=1
   result.append(('table',rows));continue
  if l.startswith('#'):
   n=len(l)-len(l.lstrip('#'));result.append(('h'+str(n),l[n:].strip()));i+=1;continue
  if re.match(r'^\d+\. ',l) or l.startswith('- '):result.append(('li',l));i+=1;continue
  p=[l];i+=1
  while i<len(lines) and lines[i].strip() and not re.match(r'^(#|!\[|```|\||---|VIDEO )',lines[i]):
   p.append(lines[i].strip());i+=1
  result.append(('p',' '.join(p)))
 return result

class Book(SimpleDocTemplate):
 def afterFlowable(self,f):
  if isinstance(f,Paragraph) and f.style.name=='h2':
   title=f.getPlainText();key='chapter-'+str(self.seq.nextf('chapter'))
   self.canv.bookmarkPage(key)
   self.canv.addOutlineEntry(title,key,level=0)
   self.notify('TOCEntry',(0,title,self.page,key))

def footer(c,d):
 c.setFont('Body',8);c.setFillColor(colors.HexColor('#67707a'))
 c.drawString(52,30,'DarkFantasy  /  5 ноября 2026')
 c.drawRightString(A4[0]-52,30,str(d.page))

def make(name,title,subtitle,s):
 parts=parse(s)
 story=[Spacer(1,115),Paragraph(title,styles['title']),Paragraph(subtitle,styles['subtitle']),Paragraph('Для нового участника команды<br/>5 ноября 2026 года',styles['small']),Spacer(1,30)]
 intro=[]
 for kind,value in parts:
  if kind=='h2' and re.match(r'\d+ ',value):break
  if kind=='p':intro.append(value)
 for p in intro[:3]:story.append(Paragraph(inline(p),styles['p']))
 story.append(PageBreak());story.append(Paragraph('Содержание',styles['title']))
 toc=TableOfContents();toc.levelStyles=[ParagraphStyle('toc',fontName='Body',fontSize=10.5,leading=15,spaceBefore=4,leftIndent=0,rightIndent=20)]
 story.extend([toc,PageBreak()])
 started=False
 for kind,value in parts:
  if not started:
   if kind=='h2' and re.match(r'\d+ ',value):started=True
   else:continue
  if kind in ['h2','h3']:story.append(Paragraph(inline(value),styles[kind]))
  elif kind=='p':
   st=styles['small'] if value.startswith(('Основа:','Источник:','Иллюстрация:')) else styles['p']
   story.append(Paragraph(inline(value),st))
  elif kind=='li':story.append(Paragraph(inline(value),styles['p']))
  elif kind=='code':story.append(KeepTogether([Preformatted(value,styles['code'],maxLineLength=77,splitChars=' .,')]))
  elif kind=='video':story.append(Paragraph('Видео: '+inline('[Открыть фрагмент курса]('+value+')'),styles['p']))
  elif kind=='image':
   caption,src=value;p=(BASE/src).resolve()
   with PILImage.open(p) as im:w,h=im.size
   scale=min(490/w,330/h,1.5)
   image=Image(str(p),width=w*scale,height=h*scale)
   image.hAlign='CENTER'
   story.append(KeepTogether([Spacer(1,10),image,Spacer(1,6),Paragraph(inline(caption),styles['small'])]))
  elif kind=='table':
   n=len(value[0]);widths=[490/n]*n
   if n==3:widths=[115,180,195]
   if n==2:widths=[150,340]
   rows=[[Paragraph(inline(c),styles['cell']) for c in row] for row in value]
   t=Table(rows,colWidths=widths,repeatRows=1,hAlign='LEFT')
   t.setStyle(TableStyle([('BACKGROUND',(0,0),(-1,0),colors.HexColor('#dfe7ed')),('GRID',(0,0),(-1,-1),.5,colors.HexColor('#d9d9d9')),('VALIGN',(0,0),(-1,-1),'MIDDLE'),('LEFTPADDING',(0,0),(-1,-1),8),('RIGHTPADDING',(0,0),(-1,-1),8),('TOPPADDING',(0,0),(-1,-1),7),('BOTTOMPADDING',(0,0),(-1,-1),7),('ROWBACKGROUNDS',(0,1),(-1,-1),[colors.white,colors.HexColor('#f5f7f8')])]))
   story.extend([Spacer(1,5),t,Spacer(1,12)])
 doc=Book(str(OUT/(name+'.pdf')),pagesize=A4,rightMargin=52,leftMargin=52,topMargin=48,bottomMargin=48,title=title,author='DarkFantasy')
 doc.multiBuild(story,onFirstPage=footer,onLaterPages=footer)
 docpdf=fitz.open(OUT/(name+'.pdf'))
 qadir=QA/name;qadir.mkdir(exist_ok=True)
 for i,p in enumerate(docpdf):p.get_pixmap(matrix=fitz.Matrix(1.1,1.1)).save(qadir/f'page-{i+1:02}.png')
 print(name,len(docpdf),'pages',len(s.split()),'words')
 htmlbook(name,title,parts)
 return len(docpdf)

def htmlbook(name,title,parts):
 output=[];toc=[];counter=0
 for kind,v in parts:
  if kind in ['h1','h2','h3']:
   counter+=1;output.append(f'<{kind} id="s{counter}">{inline(v)}</{kind}>')
   if kind=='h2':toc.append(f'<a href="#s{counter}">{html.escape(v)}</a>')
  elif kind in ['p','li']:output.append('<p>'+inline(v)+'</p>')
  elif kind=='code':output.append('<pre><code>'+html.escape(v)+'</code></pre>')
  elif kind=='image':output.append(f'<figure><img loading="lazy" src="../{v[1]}" alt="{html.escape(v[0])}"><figcaption>{inline(v[0])}</figcaption></figure>')
  elif kind=='table':output.append('<table>'+''.join('<tr>'+''.join('<'+('th' if i==0 else 'td')+'>'+inline(c)+'</'+('th' if i==0 else 'td')+'>' for c in r)+'</tr>' for i,r in enumerate(v))+'</table>')
  elif kind=='video':
   vid=re.search(r'v=([^&]+)',v).group(1);start=re.search(r'[?&]t=(\d+)',v);start=start.group(1) if start else '0'
   output.append(f'<div class="video"><iframe loading="lazy" src="https://www.youtube-nocookie.com/embed/{vid}?start={start}" title="Учебное видео" allowfullscreen></iframe></div><p><a href="{v}">Открыть видео на YouTube, если вставка не загрузилась</a></p>')
 css='''body{margin:0;background:#f0f1f2;color:#222a31;font:19px/1.75 system-ui,sans-serif}main{max-width:880px;margin:auto;padding:45px 30px;background:white}h1{font-size:38px}h2{line-height:1.3;margin-top:65px}h3{line-height:1.4;margin-top:30px}nav{padding:20px;background:#f1f5f7}nav a{display:block;padding:4px}a{color:#1d5d8c}code{font-size:.9em;background:#f0f2f4}pre{padding:20px;overflow:auto;background:#f0f2f4;line-height:1.5}img{max-width:100%;height:auto}figure{margin:30px 0;text-align:center}figcaption{font-size:14px;color:#56616b}table{width:100%;border-collapse:collapse;font-size:16px}td,th{border:1px solid #d9d9d9;padding:10px;text-align:left}th{background:#e3ebf0}.video{aspect-ratio:16/9}.video iframe{width:100%;height:100%;border:0}@media print{nav,.video{display:none}main{padding:0}body{font-size:12pt}h2{break-after:avoid}}'''
 (OUT/(name+'.html')).write_text('<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>'+html.escape(title)+'</title><style>'+css+'</style><main><p><a href="'+name+'.pdf">Скачать PDF</a></p><nav>'+''.join(toc)+'</nav>'+''.join(output)+'</main></html>',encoding='utf-8')

if __name__=='__main__':
 s=(BASE/'full-design.md').read_text(encoding='utf-8').replace('{{SPECIFICATIONS}}',(BASE/'design-specifications.md').read_text(encoding='utf-8'))
 inserts={
  '## 12 Шесть':'![Референс внешности зомби из дизайн архива. Концепт, а не скриншот работающей сцены.](../../design/concepts/APPROVED-zombie-reference-160col.png)\n\n## 12 Шесть',
  '## 22 Зубные':'![План портального этажа из дизайн архива. Показывает пространственный замысел, а не готовность всех игровых правил.](../../design/concepts/hub-portalfloor-plan.png)\n\n## 22 Зубные',
  '## 30 Совместная':'![Меню из сохранённых снимков проекта. Архив реализации; не новый запуск в этой среде.](../ui/screenshots/main-ru-1920x1080.png)\n\n## 30 Совместная',
 }
 for a,b in inserts.items():s=s.replace(a,b)
 make('DarkFantasy-Game-Design','DarkFantasy','Дизайн игры',s)
 if (BASE/'unity-workbook.md').exists():make('Unity-CSharp-Practice','Unity и C# с нуля','Иллюстрированный практикум для DarkFantasy',(BASE/'unity-workbook.md').read_text(encoding='utf-8'))
