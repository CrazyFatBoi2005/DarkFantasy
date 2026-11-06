"""Prepare an explicit publication manifest without staging unrelated workspace edits."""
from pathlib import Path
import subprocess,json,re,hashlib,shutil

root=Path.cwd().resolve()
tracked=set(subprocess.check_output(['git','ls-files','-z']).decode().split('\0'))
manifest=set();seen=set();missing=[]
seeds=[p for directory in ['docs/uhpa','docs/validation/uhpa','docs/game-design/uhpa','docs/onboarding'] for p in (root/directory).rglob('*') if p.is_file()]
seeds += [root/'.claude/handoffs'/name for name in ['2026-11-05-232719-uhpa-discovery-and-draft.md','2026-11-06-005223-uhpa-autonomous-prototype.md','2026-11-06-103036-uhpa-complete-current-goal-transfer.md']]
todo=list(seeds)
while todo:
    p=todo.pop().resolve()
    if p in seen or not p.is_relative_to(root):continue
    seen.add(p)
    if not p.exists():missing.append(p.relative_to(root).as_posix());continue
    if p.is_dir():continue
    rel=p.relative_to(root).as_posix()
    # Existing unrelated tracked files may be linked, but must not be staged from this dirty checkout.
    if rel not in tracked or p in seeds:manifest.add(rel)
    if p.suffix not in ['.md','.html']:continue
    text=p.read_text(encoding='utf-8-sig');links=re.findall(r'!?\[[^\]]*\]\(([^)]+)\)',text) if p.suffix=='.md' else re.findall(r'(?:src|href)="([^"]+)"',text)
    for link in links:
        value=link.split('#')[0]
        if value and not re.match(r'[a-zA-Z][\w+.-]*:',value):todo.append(p.parent/value)
assert not missing,missing

# Publish the original requested test scene and its genuine Unity dependencies, not generated test scenes.
dependencies=json.loads((root/'output/uhpa/portable-asset-dependencies.json').read_text(encoding='utf-8-sig'))
for rel in dependencies:
    if rel.startswith('Assets/') and rel not in tracked and '/Tests/Generated/' not in rel and (root/rel).is_file():
        manifest.add(rel)
        if(root/(rel+'.meta')).is_file():manifest.add(rel+'.meta')
manifest.update(['Assets/Game/Materials/UniversalProcedureAnimationTest.meta','Assets/Game/Editor/UniversalProcedureAnimationTestSetup.cs','Assets/Game/Editor/UniversalProcedureAnimationTestSetup.cs.meta','docs/game-design/README.md'])
manifest.update(p.relative_to(root).as_posix() for p in (root/'tools/uhpa').glob('*') if p.is_file())

# Archive raw local records before normalizing their path fields for cross-device reading.
records=[]
def relative(value):
    if isinstance(value,str):
        normalized=re.sub(r'\\+','/',value)
        prefix=root.as_posix()+'/'
        return normalized[len(prefix):] if normalized.startswith(prefix) else value
    if isinstance(value,list):return [relative(v) for v in value]
    if isinstance(value,dict):return {k:relative(v) for k,v in value.items()}
    return value
for rel in sorted(manifest):
    p=root/rel
    if p.suffix!='.json' or not rel.startswith('output/uhpa/'):continue
    raw=p.read_bytes();value=json.loads(raw.decode('utf-8-sig'));normalized=relative(value)
    if normalized!=value:
        archived=root/'output/uhpa/local-archive-before-portable'/rel
        archived.parent.mkdir(parents=True,exist_ok=True)
        if not archived.exists():archived.write_bytes(raw)
        exported=(json.dumps(normalized,ensure_ascii=False,indent=2)+'\n').encode('utf-8');p.write_bytes(exported)
        records.append({'path':rel,'originalSha256':hashlib.sha256(raw).hexdigest(),'relativeExportSha256':hashlib.sha256(exported).hexdigest(),'metricsUnchanged':True})

# Preserve exact native job receipts referenced by completed proof summaries.
def walk(value):
    if isinstance(value,dict):
        for k,v in value.items():
            if k in ['archive','sourceEvidence','evidence','evidenceFile'] and isinstance(v,str) and v.startswith('output/') and (root/v).is_file():manifest.add(v)
            walk(v)
    elif isinstance(value,list):
        for v in value:walk(v)
for p in (root/'output/uhpa/stage-5').glob('final-*-summary.json'):walk(json.loads(p.read_text(encoding='utf-8-sig')))
walk(json.loads((root/'output/uhpa/final-summary.json').read_text(encoding='utf-8-sig')))

report={'root':'.','branch':'feature/uhpa-stages-1-3','paths':sorted(manifest),'linkedFiles':len(seen),'missingLocalLinks':missing,'normalizedRecords':records,'excluded':'Unrelated dirty game files; generated HealthyRunnerContext scenes; raw frame sequences; intermediate Unity projects; local raw record backups.'}
target=root/'output/uhpa/publication-manifest.json';target.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');manifest.add(target.relative_to(root).as_posix())
assert all((root/rel).is_file() for rel in manifest)
assert not subprocess.check_output(['git','diff','--cached','--name-only']).strip(),'Respect existing index'
subprocess.run(['git','add','--',*sorted(manifest)],check=True)
print('Staged portable publication:',len(manifest),'files; linked closure:',len(seen),'relative record exports:',len(records))
