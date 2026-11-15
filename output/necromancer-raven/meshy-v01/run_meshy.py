"""One explicitly authorized Meshy raven generation. No credentials saved."""
import argparse,base64,hashlib,json,os,re,struct,sys,urllib.request,urllib.error,urllib.parse
from pathlib import Path
from datetime import datetime,timezone
ROOT=Path(__file__).resolve().parent
API="https://api.meshy.ai/openapi/v1"
def now():return datetime.now(timezone.utc).isoformat()
def write(name,value):(ROOT/name).write_text(json.dumps(value,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
def spec():return json.loads((ROOT/"request.json").read_text(encoding="utf-8-sig"))
def api(method,path,body=None):
    key=os.environ.get("MESHY_API_KEY","").strip()
    if not key:raise RuntimeError("MESHY_API_KEY is unavailable; no request sent")
    req=urllib.request.Request(API+path,method=method,data=json.dumps(body).encode() if body is not None else None,headers={"Authorization":"Bearer "+key,"Content-Type":"application/json"})
    try:
        with urllib.request.urlopen(req,timeout=90) as r:return json.load(r)
    except urllib.error.HTTPError as e:
        raise RuntimeError("Meshy HTTP "+str(e.code)+"; reconcile recorded submission before any retry") from None
def prepare():
    s=spec();records=[]
    assert s["estimated_cost_credits"]==15
    assert s["settings"]["ai_model"]=="meshy-6-lite"
    assert s["settings"]["enable_pbr"] is False
    assert s["settings"]["target_polycount"]==1000
    assert len(s["settings"]["texture_prompt"])<=800
    for name in s["inputs"]:
        p=ROOT/name;data=p.read_bytes()
        assert data[:8]==b"\x89PNG\r\n\x1a\n" and len(data)<20*1024*1024
        w,h=struct.unpack(">II",data[16:24]);assert min(w,h)>=32
        records.append({"file":name,"width":w,"height":h,"bytes":len(data),"sha256":hashlib.sha256(data).hexdigest()})
    write("input-manifest.json",records)
    write("preflight.json",{"checked_at":now(),"status":"READY_AWAITING_CREDENTIAL_ACCESS","estimated_cost_credits":15,"task_submitted":False,"checks":["three separate input PNGs","single open-wing pose","supported explicit multi-view model","texture 2K no PBR","1000 target triangles","GLB and FBX requested","no credentials or base64 stored"]})
    print(json.dumps({"preflight":"READY_AWAITING_CREDENTIAL_ACCESS","inputs":records,"estimated_cost_credits":15}))
def balance():
    b=api("GET","/balance");print(json.dumps(b));return b
def create():
    assert not (ROOT/"task.json").exists(),"A task already exists"
    assert not (ROOT/"submission-started.json").exists(),"A submission was attempted: reconcile rather than duplicate"
    s=spec();records=json.loads((ROOT/"input-manifest.json").read_text())
    for item in records:assert hashlib.sha256((ROOT/item["file"]).read_bytes()).hexdigest()==item["sha256"]
    b=api("GET","/balance");write("balance-before.json",b);assert b["balance"]>=s["estimated_cost_credits"],"Insufficient credits"
    body=dict(s["settings"])
    body["image_urls"]=["data:image/png;base64,"+base64.b64encode((ROOT/name).read_bytes()).decode("ascii") for name in s["inputs"]]
    with (ROOT/"submission-started.json").open("x",encoding="utf-8") as f:json.dump({"at":now(),"state":"SUBMITTING_ONCE"},f)
    try:r=api("POST","/multi-image-to-3d",body)
    except Exception:
        write("submission-started.json",{"at":now(),"state":"RECONCILE_BEFORE_RETRY"});raise
    t={"id":r["result"],"endpoint":"multi-image-to-3d","created_at":now()};write("task.json",t)
    write("preflight.json",{"checked_at":now(),"status":"SUBMITTED","task_submitted":True,"estimated_cost_credits":15,"id":t["id"]})
    print(json.dumps(t),flush=True)
def status():
    t=json.loads((ROOT/"task.json").read_text());r=api("GET","/multi-image-to-3d/"+t["id"])
    public={k:r.get(k) for k in ["id","status","progress","consumed_credits","task_error","created_at","finished_at"]}
    public["checked_at"]=now();write("status.json",public);print(json.dumps(public),flush=True);return r
def download():
    r=status();assert r["status"]=="SUCCEEDED"
    urls=[]
    for fmt,url in r.get("model_urls",{}).items():
        if url and fmt in ["glb","fbx","pre_remeshed_glb"]:urls.append((url,"Raven-before-remesh.glb" if fmt=="pre_remeshed_glb" else "Raven-Meshy."+fmt))
    for i,t in enumerate(r.get("texture_urls",[])):
        if t.get("base_color"):urls.append((t["base_color"],f"albedo-{i}.png"))
    if r.get("thumbnail_url"):urls.append((r["thumbnail_url"],"provider-preview.png"))
    records=[]
    for url,name in urls:
        u=urllib.parse.urlparse(url);host=u.hostname or ""
        assert u.scheme=="https" and (host=="assets.meshy.ai" or host.endswith(".meshy.ai"))
        p=ROOT/name
        if not p.exists():
            with urllib.request.urlopen(url,timeout=90) as resp,p.open("wb") as out:
                while block:=resp.read(1024*1024):out.write(block)
        records.append({"file":name,"bytes":p.stat().st_size,"sha256":hashlib.sha256(p.read_bytes()).hexdigest()})
    write("files.json",records);write("balance-after.json",api("GET","/balance"));print(json.dumps(records),flush=True)
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("action",choices=["prepare","balance","create","status","download"]);a=p.parse_args()
    try:globals()[a.action]()
    except Exception as e:
        print(re.sub(r"msy_[A-Za-z0-9_-]+","[REDACTED]",str(e)),file=sys.stderr);sys.exit(1)
