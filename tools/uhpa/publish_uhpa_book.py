from pathlib import Path
import types,re,json
root=Path.cwd();source=root/'docs/onboarding/publish_books.py'
module=types.ModuleType('uhpa_book_publisher');module.__file__=str(source)
code=source.read_text(encoding='utf-8').replace('5 ноября 2026','6 ноября 2026').replace('intro[:3]','intro[:2]').replace('fontSize=10.5,leading=15,spaceBefore=4','fontSize=10,leading=11,spaceBefore=0')
exec(compile(code,str(source),'exec'),module.__dict__)
module.BASE=root/'docs/uhpa';module.OUT=module.BASE/'books';module.OUT.mkdir(exist_ok=True);module.QA=root/'output/uhpa-document-qa';module.QA.mkdir(exist_ok=True)
text=(module.BASE/'UHPA-design-and-status.md').read_text(encoding='utf-8');assert '{{' not in text
pages=module.make('UHPA-Design-and-Status','UHPA','Дизайн системы и состояние разработки',text)
for stale in (module.QA/'UHPA-Design-and-Status').glob('page-*.png'):
 if int(stale.stem.split('-')[-1])>pages:stale.unlink()
htmlpath=module.OUT/'UHPA-Design-and-Status.html';html=htmlpath.read_text(encoding='utf-8')
def fix(m):
 value=m[1]
 if value.startswith(('#','http:','https:','mailto:','/')) or value=='UHPA-Design-and-Status.pdf':return m[0]
 return 'href="../'+value+'"'
html=re.sub(r'href="([^"]+)"',fix,html);htmlpath.write_text(html,encoding='utf-8')
report={'pages':pages,'words':len(text.split()),'pdf':'docs/uhpa/books/UHPA-Design-and-Status.pdf','html':'docs/uhpa/books/UHPA-Design-and-Status.html','source':'docs/uhpa/UHPA-design-and-status.md'}
(root/'output/uhpa-document-qa/build-report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(report)
