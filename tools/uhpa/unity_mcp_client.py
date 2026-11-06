import json,urllib.request,sys,os
sid=None;seq=0
def call(method,params=None,notify=False):
 global sid,seq
 seq+=1;rid=seq;b={'jsonrpc':'2.0','method':method}
 if not notify:b['id']=rid
 if params is not None:b['params']=params
 h={'Content-Type':'application/json','Accept':'application/json, text/event-stream'}
 if sid:h['Mcp-Session-Id']=sid
 with urllib.request.urlopen(urllib.request.Request(os.environ.get('UHPA_MCP_URL','http://127.0.0.1:8080/mcp'),data=json.dumps(b).encode(),headers=h),timeout=120) as r:
  sid=r.headers.get('Mcp-Session-Id',sid)
  if notify:return
  if 'text/event-stream' in r.headers.get('Content-Type',''):
   for l in r:
    if l.startswith(b'data: '):
     m=json.loads(l[6:])
     if m.get('id')==rid:return m
  else:return json.load(r)
call('initialize',{'protocolVersion':'2024-11-05','capabilities':{},'clientInfo':{'name':'codex-local','version':'1'}})
call('notifications/initialized',notify=True)
if __name__=='__main__':
 args=json.load(sys.stdin);r=call(args['method'],args.get('params'));print(json.dumps(r,ensure_ascii=False))
