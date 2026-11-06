"""Verify reader links, published source fingerprints and exact native test receipts."""
from pathlib import Path
import hashlib,json,re,subprocess,html,sys
root=Path(__file__).resolve().parents[2]
use_index='--index' in sys.argv
paths=set(subprocess.check_output(['git','ls-files','-z'],cwd=root).decode().split('\0'))
def read(path):
    return subprocess.check_output(['git','show',':'+path],cwd=root) if use_index else (root/path).read_bytes()
def walk(value):
    if isinstance(value,dict):
        yield value
        for v in value.values():yield from walk(v)
    elif isinstance(value,list):
        for v in value:yield from walk(v)
missing=[];absolute=[];links=0;receipts=0
for rel in sorted(paths):
    if not(rel.startswith(('docs/uhpa/','docs/onboarding/','docs/validation/uhpa/')) and rel.endswith(('.md','.html'))):continue
    text=read(rel).decode('utf-8-sig')
    if re.search(r'(?<![A-Za-z])[A-Za-z]:[\\/]',text):absolute.append(rel)
    values=re.findall(r'!?\[[^\]]*\]\(([^)]+)\)',text) if rel.endswith('.md') else re.findall(r'(?:src|href)="([^"]+)"',text)
    for value in values:
        value=html.unescape(value).split('#')[0]
        if not value or re.match(r'[A-Za-z][\w+.-]*:',value):continue
        target=(root/rel).parent/value
        if not target.resolve().is_relative_to(root):missing.append((rel,value));continue
        key=target.resolve().relative_to(root).as_posix()
        if key not in paths and not any(p.startswith(key.rstrip('/')+'/') for p in paths):missing.append((rel,value))
        else:links+=1
for rel in sorted(paths):
    if not(rel.startswith('output/uhpa/') and ('final-' in rel or rel.endswith('final-summary.json')) and rel.endswith('.json')):continue
    for row in walk(json.loads(read(rel).decode('utf-8-sig'))):
        path=row.get('archive') or row.get('archivedNativeEvidence')
        expected=row.get('sha256') or row.get('evidenceSha256')
        if isinstance(path,str) and isinstance(expected,str) and path.endswith('-get_test_job.json'):
            assert path in paths,(rel,path)
            assert hashlib.sha256(read(path)).hexdigest()==expected,('Receipt bytes changed',rel,path)
            receipts+=1
sourcefile='output/uhpa/publication-source-hashes.json'
if sourcefile in paths:
    for path,expected in json.loads(read(sourcefile).decode('utf-8')).items():assert hashlib.sha256(read(path).replace(b'\r\n',b'\n')).hexdigest()==expected,path
assert not missing,missing
assert not absolute,absolute
print(json.dumps({'mode':'index' if use_index else 'checkout','relativeLinksVerified':links,'missingPublishedLinks':missing,'absoluteReaderPaths':absolute,'nativeReceiptHashesVerified':receipts},indent=2))
