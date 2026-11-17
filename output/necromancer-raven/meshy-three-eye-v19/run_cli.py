"""One guarded Meshy CLI task; credentials are supplied only through the environment."""
from pathlib import Path
import argparse, hashlib, json, os, re, subprocess, sys
from datetime import datetime, timezone

JOB = Path(__file__).resolve().parent
WORKSPACE = JOB.parents[2]
NODE = r'C:\Users\zakor\.cache\codex-runtimes\codex-primary-runtime\dependencies\node\bin\node.exe'
CLI = r'C:\Users\zakor\.cache\codex-tools\meshy-cli-0.8\node_modules\meshy-cli\dist\index.js'
PRIVATE = Path(r'C:\Users\zakor\.cache\codex-tools\meshy-raven-three-eye-v19')
RESOURCE = 'multi-image-to-3d'

def now(): return datetime.now(timezone.utc).isoformat()
def write(name, data):
    (JOB/name).write_text(json.dumps(data, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
def read(name): return json.loads((JOB/name).read_text(encoding='utf-8'))
def safe_error(data):
    return re.sub(r'https?://\S+', '[URL]', re.sub(r'msy_[A-Za-z0-9_-]+', '[REDACTED]', str(data)))

def call(arguments):
    if not os.environ.get('MESHY_API_KEY'): raise RuntimeError('Runtime Meshy credential unavailable')
    p = subprocess.run([NODE, CLI, *arguments, '--format', 'json', '--no-update-check'], capture_output=True, text=True, encoding='utf-8')
    try: envelope = json.loads(p.stdout)
    except json.JSONDecodeError: raise RuntimeError('CLI returned no valid envelope; reconcile the operation before retrying') from None
    if p.returncode or not envelope.get('ok'):
        raise RuntimeError('CLI exit '+str(p.returncode)+': '+safe_error(envelope.get('error')))
    return envelope.get('result') or {}

def balance():
    result = call(['balance'])
    write('balance-check.json', {'at': now(), 'result': result})
    print(json.dumps({'balance':result}), flush=True)
    return result

def balance_number(result):
    if isinstance(result, (int,float)): return result
    if isinstance(result, dict):
        value=result.get('balance')
        if isinstance(value, (int,float)): return value
        if isinstance(value, dict): return balance_number(value)
    raise RuntimeError('Balance shape is unknown; inspect before any paid submit')

def create():
    assert not (JOB/'task.json').exists(), 'Existing task: never submit again'
    assert not (JOB/'submission-started.json').exists(), 'Prior attempt: reconcile first'
    spec=read('request.json'); inputs=read('input-manifest.json')
    assert spec['estimated_cost_credits']==15
    assert spec['settings']['ai_model']=='meshy-6-lite'
    assert spec['settings']['target_polycount']==1000
    assert spec['settings']['texture_model']=='meshy-n1'
    assert spec['settings']['enable_pbr'] is False
    for item in inputs:
        assert hashlib.sha256((JOB/item['file']).read_bytes()).hexdigest()==item['sha256']
    before=call(['balance']);write('balance-before.json',before)
    assert balance_number(before)>=15, 'Insufficient credits; no submit'
    with (JOB/'submission-started.json').open('x',encoding='utf-8') as f:
        json.dump({'at':now(),'state':'SUBMITTING_ONCE','operation_id':spec['operation_id']},f)
    try:
        result=call([RESOURCE,'create','--image-urls',','.join(str(JOB/name) for name in spec['inputs']),
            '--data',json.dumps(spec['settings']), '--texture-model','meshy-n1','--enable-pbr','false',
            '--texture-resolution','2k','--target-formats','glb,fbx','--operation-id',spec['operation_id'],'--async',
            '--workspace',str(WORKSPACE)])
    except Exception:
        write('submission-started.json',{'at':now(),'state':'RECONCILE_BEFORE_RETRY','operation_id':spec['operation_id']})
        raise
    submission=result.get('submission') or {}
    task_id=submission.get('task_id') or result.get('task_id')
    if not task_id: raise RuntimeError('Accepted result has no parsed ID; reconcile operation journal')
    record={'id':task_id,'resource':RESOURCE,'operation_id':spec['operation_id'],'at':now()}
    write('task.json',record);spec['status']='SUBMITTED';spec['task_id']=task_id;write('request.json',spec)
    print(json.dumps(record),flush=True)

def wait():
    task_id=read('task.json')['id']
    print(json.dumps({'waiting_on':task_id,'resource':RESOURCE}),flush=True)
    result=call([RESOURCE,'wait',task_id,'--timeout','600','--include-raw'])
    PRIVATE.mkdir(parents=True,exist_ok=True)
    (PRIVATE/'wait-result.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
    task=result.get('task') or {};raw=task.get('raw') or {}
    record={key:task.get(key,raw.get(key)) for key in ['status','progress','consumed_credits','task_error']}
    record.update({'id':task_id,'checked_at':now()})
    write('status.json',record);print(json.dumps(record),flush=True)

def assets():
    result=call(['download','--resource',RESOURCE,'--task-id',read('task.json')['id'],'--list'])
    PRIVATE.mkdir(parents=True,exist_ok=True)
    (PRIVATE/'asset-list.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
    print(safe_error(json.dumps(result))[:14000],flush=True)

def download():
    destination=JOB/'provider'
    result=call(['download','--resource',RESOURCE,'--task-id',read('task.json')['id'],'--all',
                 '--output-dir',str(destination),'--workspace',str(WORKSPACE)])
    PRIVATE.mkdir(parents=True,exist_ok=True)
    (PRIVATE/'download-result.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
    files=[{'file':str(p.relative_to(JOB)), 'bytes':p.stat().st_size,
            'sha256':hashlib.sha256(p.read_bytes()).hexdigest()}
            for p in destination.rglob('*') if p.is_file()]
    write('files.json',files);write('balance-after.json',call(['balance']))
    print(json.dumps({'downloaded':files}),flush=True)

if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('action',choices=['balance','create','wait','assets','download']);a=parser.parse_args()
    try: globals()[a.action]()
    except Exception as error:
        print(safe_error(error),file=sys.stderr);sys.exit(1)
