import argparse,base64,datetime,json,pathlib,sys,time
ROOT=pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0,str(pathlib.Path(__file__).resolve().parent))
import unity_mcp_client as transport

def call(name,args):
    result=transport.call('tools/call',{'name':name,'arguments':args})
    log=ROOT/'output/uhpa/tool-calls';log.mkdir(parents=True,exist_ok=True)
    path=log/(datetime.datetime.now().strftime('%Y%m%d-%H%M%S-%f')+'-'+name+'.json')
    path.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    r=result.get('result',{});d=r.get('structuredContent')
    if d is None:
        for c in r.get('content',[]):
            if c.get('type')=='text':
                try:d=json.loads(c['text']);break
                except ValueError:pass
    if isinstance(d,dict) and isinstance(d.get('result'),dict):d=d['result']
    return d or result

def deploy(paths):
    import hashlib
    rows=[]
    for p in paths:
        relative=pathlib.Path(p).as_posix()
        if not(relative.startswith('Packages/com.uhpa.animation/') or relative.startswith('Assets/UHPAPlayground/')) or '..' in pathlib.PurePosixPath(relative).parts:raise ValueError(relative)
        src=ROOT/'output/uhpa/sources'/relative
        rows.append('new[]{'+json.dumps(relative)+','+json.dumps(hashlib.sha256(src.read_bytes()).hexdigest())+'}')
    code='''var root=System.IO.Path.GetFullPath(UnityEngine.Application.dataPath+"/..");
var staging=System.IO.Path.GetFullPath(System.IO.Path.Combine(root,"output/uhpa/sources"));
var entries=new string[][] {ROWS};
var validated=new System.Collections.Generic.List<byte[]>();
foreach(var entry in entries){var source=System.IO.Path.GetFullPath(System.IO.Path.Combine(staging,entry[0]));if(!source.StartsWith(staging+System.IO.Path.DirectorySeparatorChar,System.StringComparison.OrdinalIgnoreCase))throw new System.Exception("Source outside staging");var bytes=System.IO.File.ReadAllBytes(source);using(var sha=System.Security.Cryptography.SHA256.Create()){var hash=System.BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();if(hash!=entry[1])throw new System.Exception("Staging changed: "+entry[0]);}validated.Add(bytes);}
UnityEditor.AssetDatabase.DisallowAutoRefresh();UnityEditor.EditorApplication.LockReloadAssemblies();
try{for(int i=0;i<entries.Length;i++){var target=System.IO.Path.GetFullPath(System.IO.Path.Combine(root,entries[i][0]));if(!target.StartsWith(root+System.IO.Path.DirectorySeparatorChar,System.StringComparison.OrdinalIgnoreCase))throw new System.Exception("Target outside project");System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target));System.IO.File.WriteAllBytes(target,validated[i]);}}
finally{UnityEditor.EditorApplication.UnlockReloadAssemblies();UnityEditor.AssetDatabase.AllowAutoRefresh();}
UnityEditor.AssetDatabase.Refresh();return new{written=entries.Length,hashesVerified=validated.Count};'''.replace('ROWS',','.join(rows))
    if len(code)>48000:raise ValueError('Deployment manifest exceeds safe MCP size; split the file list.')
    return call('execute_code',{'action':'execute','code':code})

if __name__=='__main__':
    ap=argparse.ArgumentParser();sub=ap.add_subparsers(dest='cmd',required=True)
    p=sub.add_parser('deploy');p.add_argument('paths',nargs='+')
    p=sub.add_parser('call');p.add_argument('name');p.add_argument('args',nargs='?',default='{}')
    p=sub.add_parser('code');p.add_argument('file')
    p=sub.add_parser('tests');p.add_argument('mode');p.add_argument('assemblies',nargs='+');p.add_argument('--test-names',nargs='+')
    a=ap.parse_args()
    if a.cmd=='deploy':r=deploy(a.paths)
    elif a.cmd=='code':r=call('execute_code',{'action':'execute','code':pathlib.Path(a.file).read_text(encoding='utf-8')})
    elif a.cmd=='tests':
        call('refresh_unity',{'mode':'if_dirty','scope':'scripts','compile':'request','wait_for_ready':True})
        for attempt in range(60):
            state=call('execute_code',{'action':'execute','code':'return new {compiling=UnityEditor.EditorApplication.isCompiling,updating=UnityEditor.EditorApplication.isUpdating,failed=UnityEditor.EditorUtility.scriptCompilationFailed};'})
            current=(state.get('data') or {}).get('result') or {}
            if current.get('failed') and not current.get('compiling'):raise RuntimeError('Unity compilation failed; refusing to run stale test assemblies.')
            if state.get('success') and not current.get('compiling',True) and not current.get('updating',True):break
            time.sleep(.5)
        else:raise RuntimeError('Unity has not become compile-ready; no tests started.')
        r=call('run_tests',{'mode':a.mode,'assembly_names':a.assemblies,'include_failed_tests':True,'init_timeout':120000,**({'test_names':a.test_names} if a.test_names else {})})
        if r.get('success'):
            job=r['data']['job_id'];print('job',job,flush=True)
            for _ in range(60):
                r=call('get_test_job',{'job_id':job,'wait_timeout':20,'include_failed_tests':True})
                if (r.get('data') or {}).get('status') not in ('running','pending','queued'):break
    else:r=call(a.name,json.loads(a.args))
    print(json.dumps(r,ensure_ascii=False))
    if a.cmd=='tests':
        data=(r.get('data') or {});summary=(data.get('result') or {}).get('summary',{})
        if data.get('status')!='succeeded' or summary.get('failed',1)!=0 or summary.get('total',0)==0 or summary.get('skipped',0)!=0 or summary.get('resultState')!='Passed':sys.exit(1)
    elif isinstance(r,dict) and r.get('success') is False:sys.exit(1)
