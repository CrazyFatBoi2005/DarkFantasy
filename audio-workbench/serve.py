import datetime,json,pathlib,urllib.parse
from http.server import SimpleHTTPRequestHandler,ThreadingHTTPServer
ROOT=pathlib.Path(__file__).resolve().parent
PORT=8766
IDS={x['id'] for x in json.loads((ROOT/'playlist.json').read_text(encoding='utf-8'))}
class Handler(SimpleHTTPRequestHandler):
 def __init__(self,*a,**kw):super().__init__(*a,directory=str(ROOT),**kw)
 def do_GET(self):
  if urllib.parse.urlparse(self.path).path=='/api/review':
   p=ROOT/'review.json';data=p.read_bytes() if p.exists() else b'{"items":{}}'
   self.send_response(200);self.send_header('Content-Type','application/json');self.send_header('Cache-Control','no-store');self.end_headers();self.wfile.write(data)
  else:super().do_GET()
 def do_POST(self):
  if self.path!='/api/review':self.send_error(404);return
  if self.headers.get('Content-Type','').split(';')[0]!='application/json':self.send_error(415);return
  if self.headers.get('Origin') not in (None,f'http://127.0.0.1:{PORT}',f'http://localhost:{PORT}'):self.send_error(403);return
  try:
   length=int(self.headers.get('Content-Length','0'))
   if not 0<length<=65536:raise ValueError('Invalid body size')
   body=json.loads(self.rfile.read(length));items=body['items'];clean={}
   if not isinstance(items,dict):raise ValueError('Invalid review')
   for k,v in items.items():
    if k not in IDS or not isinstance(v,dict) or v.get('choice','') not in ('','keep','maybe','reject'):raise ValueError('Invalid track or choice')
    note=v.get('note','')
    if not isinstance(note,str) or len(note)>1000:raise ValueError('Invalid note')
    clean[k]={'choice':v.get('choice',''),'note':note}
   result={'updatedAt':datetime.datetime.now(datetime.timezone(datetime.timedelta(hours=5))).isoformat(),'items':clean}
   p=ROOT/'review.json';tmp=ROOT/'review.json.tmp';tmp.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8');tmp.replace(p)
   self.send_response(200);self.send_header('Content-Type','application/json');self.end_headers();self.wfile.write(b'{"saved":true}')
  except (ValueError,KeyError,TypeError,json.JSONDecodeError) as e:self.send_error(400,str(e))
 def log_message(self,fmt,*args):print(fmt%args,flush=True)
if __name__=='__main__':
 server=ThreadingHTTPServer(('127.0.0.1',PORT),Handler)
 print(f'Listening: http://127.0.0.1:{PORT}/listen.html',flush=True)
 server.serve_forever()
