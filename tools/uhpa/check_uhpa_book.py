from pathlib import Path
import json,re,html,hashlib
import fitz
from PIL import Image,ImageDraw
root=Path.cwd();qa=root/'output/uhpa-document-qa';pdf=root/'docs/uhpa/books/UHPA-Design-and-Status.pdf';doc=fitz.open(pdf)
def normalize(s):return re.sub(r'\s+','',s).casefold()
text='\n'.join(p.get_text() for p in doc);source=(root/'docs/uhpa/UHPA-design-and-status.md').read_text(encoding='utf-8');answers=json.loads((root/'docs/game-design/uhpa/questionnaire-answers.json').read_text(encoding='utf-8'))['answers']
assert len(doc)>=20 and '\ufffd' not in text and '{{' not in source
assert all(normalize(r['answer']) in normalize(text) for r in answers)
assert all(normalize(r.get('resolution','')) in normalize(text) for r in answers)
assert all('Вопрос '+str(i)+' ' in text for i in range(1,21))
overflow=[]
for i,p in enumerate(doc):
 for b in p.get_text('blocks'):
  if b[0]<45 or b[2]>550 or b[1]<30 or b[3]>820:overflow.append((i+1,b[:4],b[4][:90]))
assert not overflow,overflow
missing=[]
for path in [root/'docs/uhpa/UHPA-design-and-status.md',root/'docs/uhpa/books/UHPA-Design-and-Status.html']:
 content=path.read_text(encoding='utf-8')
 values=re.findall(r'!?\[[^\]]*\]\(([^)]+)\)',content) if path.suffix=='.md' else re.findall(r'(?:src|href)="([^"]+)"',content)
 for value in values:
  value=html.unescape(value).split('#')[0]
  if not value or re.match(r'[a-zA-Z]+:',value) or value.startswith('/'):continue
  if not(path.parent/value).resolve().exists():missing.append((path.name,value))
assert not missing,missing
for batch in range((len(doc)+11)//12):
 sheet=Image.new('RGB',(1000,1120),'#dce1e5');draw=ImageDraw.Draw(sheet)
 for local in range(12):
  index=batch*12+local
  if index>=len(doc):break
  p=qa/'UHPA-Design-and-Status'/('page-'+str(index+1).zfill(2)+'.png');im=Image.open(p).convert('RGB');im.thumbnail((240,337));x=10+(local%4)*250;y=24+(local//4)*370;sheet.paste(im,(x,y));draw.text((x,y-17),'Page '+str(index+1),fill='black')
 sheet.save(qa/('contact-'+str(batch+1)+'.png'))
assert len(list((qa/'UHPA-Design-and-Status').glob('page-*.png')))==len(doc)
report={'pages':len(doc),'all20AnswersInPdf':True,'bothResolutionsInPdf':True,'allQuestionHeadings':True,'missingLocalLinks':missing,'textOverflow':overflow,'pdfSha256':hashlib.sha256(pdf.read_bytes()).hexdigest(),'sourceWords':len(source.split()),'renderedPages':len(list((qa/'UHPA-Design-and-Status').glob('page-*.png'))),'visualInspectionPending':True}
(qa/'validation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(report)
