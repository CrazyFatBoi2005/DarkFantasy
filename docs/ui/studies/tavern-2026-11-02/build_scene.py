"""Authored ASCII stage, rendered as text in both HTML and video. Run from repository root."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import json, math, html
ROOT=Path(__file__).parent
W,H=82,40
PALETTE={'wall':'#33352d','wood':'#77735e','bone':'#c3bfa2','skin':'#a5b18b','gold':'#d7b36c','flame':'#f0dca0','dark':'#535c4b'}

def frame(n):
 chars=[[' ']*W for _ in range(H)];colors=[['wall']*W for _ in range(H)]
 def put(x,y,text,color='wood',solid=False):
  for dy,line in enumerate(text.split('\n')):
   for dx,c in enumerate(line):
    xx,yy=x+dx,y+dy
    if c==' ' and not solid:continue
    assert 0<=xx<W and 0<=yy<H,(xx,yy,c)
    chars[yy][xx]=c;colors[yy][xx]=color
 # Stone joints, a little breathing room around the focal objects.
 put(2,2,'__________      ____________      __________      ____________')
 put(1,3,'|         |____|            |____|          |____|            |')
 put(2,17,'____|___________|______|________|___________|______|__________')
 put(3,23,'|_______|___________|_____|')
 put(71,23,'|_______|')
 # Rain behind a leaded arch window.
 put(5,5,"    .--------.\n  .'    |     `.\n /      |       \\\n|-------+--------|\n|       |        |\n|-------+--------|\n|       |        |\n|_______|________|\n'================'",'wood')
 for k in range(5):
  x=8+(k*3+n//2)%13;y=8+(k*2+n)%4
  if x!=13 and y!=10:put(x,y,'/','dark')
 # Rear shelf: a few simple bottles, no decorative noise.
 put(65,7,'  _     __\n | |   |  |\n / \\   /  \\\n| : | | :: |\n|___| |____|\n============','dark')
 # Chair behind the worker.
 put(66,16,'.----.\n| || |\n| || |\n| || |\n| || |\n| || |\n| || |\n| || |\n| || |\n|____|','wood')
 # Head: the project's large skull and unequal eyes, quietly watching the candle.
 sway=round(math.sin(n/8*1.6))
 head=["      ,  /", "   .-'----'-." , "  / .----. .-.\\", " | /  o   (o) |", " | \\____/ `-' |", " |      .    /", "  \\ .[_] [_]/", "   `-.____.-'"]
 if n%32 in (26,27):head[3]=head[3].replace('o','-')
 put(45+sway,10,'\n'.join(head),'skin',solid=True)
 # Tunic, bent shoulder, and forearm resting on the table.
 put(49,18," /\\____/\\\n/ ::  :: \\\n| :: /   |\n|___/    |\n /       |",'wood')
 put(43,22,'__..---.__/','skin')
 # Candle and cup on the same plane as the hand.
 flames=[" ( )", "  )", " (", " (')"]
 flame=flames[(n//2)%len(flames)]
 put(28,17,flame,'flame')
 put(29,18,"|:|\n| |\n|:|\n| |\n_/_\\_",'gold')
 if n%6<3:put(26,16,"'     .",'dark')
 put(38,21," .---.\n |   |)\n |___|'",'bone')
 # Table is the main solid horizontal shape.
 put(23,24,'.----------------------------------------------.','bone')
 put(22,25,'/_______________________________________________/|','wood')
 put(23,26,'|______________________________________________|/','wood')
 put(25,27,'| |','wood');put(25,28,'| |\n| |\n| |\n| |\n| |\n|_|','wood')
 put(66,27,'| |\n| |\n| |\n| |\n| |\n| |\n|_|','wood')
 # Seat and dangling feet. One shoe, one bare foot like the real character.
 put(57,28,'__|__________|','wood')
 put(72,26,'| |\n| |\n| |\n| |\n| |\n|_|','dark')
 leg=round(math.sin(n/8*2.1)*2)
 put(53,28,' ____/','wood')
 put(54+leg,29,'| |\n| |\n| |\n|_|\n/___)','skin')
 put(60,27,'| |\n| |\n| |\n| |\n| |\n|_|\n/___|','wood')
 put(7,27," .------.\n/ .----. \\\n| |    | |\n| |    | |\n| |    | |\n| '----' |\n'========'",'dark')
 # Planks and the little shadows fix everything to the room.
 put(4,35,'___/_________/____________/____________/___________/___________','wall')
 put(1,37,'______/______________/____________/______________/______________','wall')
 put(24,34,' . . . . . . . . . . . . . . . . . . . . . .','wall')
 return chars,colors

frames=[]
font=ImageFont.truetype('Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf',16)
cw,ch=round(font.getlength('M')),19
out=Path('output/tavern-study-frames');out.mkdir(parents=True,exist_ok=True)
for n in range(48):
 chars,colors=frame(n)
 lines=[''.join(x) for x in chars]
 assert len(lines)==H and all(len(x)==W for x in lines)
 assert '\n'.join(lines).isascii()
 spans=[]
 for y in range(H):
  row=[];last=None
  for x in range(W):
   key=colors[y][x]
   if key!=last:
    if last is not None:row.append('</span>')
    row.append(f'<span style="color:{PALETTE[key]}">');last=key
   row.append(html.escape(chars[y][x]))
  row.append('</span>');spans.append(''.join(row))
 frames.append('\n'.join(spans))
 image=Image.new('RGB',(W*cw+64,H*ch+88),'#0c0d0b');d=ImageDraw.Draw(image)
 d.text((32,16),'> AFTER THE SHIFT',font=font,fill=PALETTE['gold'])
 for y in range(H):
  for x in range(W):
   if chars[y][x]!=' ':d.text((32+x*cw,58+y*ch),chars[y][x],font=font,fill=PALETTE[colors[y][x]])
 image.save(out/f'{n:03}.png')
 if n==0:
  image.save(ROOT/'tavern-preview.png')
  (ROOT/'tavern-frame.txt').write_text('\n'.join(lines)+'\n')
page='''<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>После смены — ASCII-эскиз</title><style>
@font-face{font-family:Departure;src:url('../../../../Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf')}
*{box-sizing:border-box}body{margin:0;background:#0c0d0b;color:#c3bfa2;font:14px Departure,monospace}main{max-width:1050px;margin:32px auto;padding:20px}header{display:flex;gap:24px;align-items:center;justify-content:space-between;color:#d7b36c}h1{font-size:18px;font-weight:400;margin:0}small{color:#77735e;display:block;margin-top:10px;line-height:1.8}pre{font:clamp(7px,1.05vw,14px)/1.19 Departure,monospace;margin:28px 0 12px;white-space:pre;overflow:auto}button{font:inherit;border:1px solid #494536;background:transparent;color:#c3bfa2;padding:10px 15px;cursor:pointer}button:focus-visible{outline:2px solid #d7b36c}footer{border-top:1px solid #33352d;padding-top:18px;display:flex;gap:16px;align-items:center}input{accent-color:#b79b60;flex:1}a{color:#b79b60}</style>
<main><header><h1>&gt; ПОСЛЕ СМЕНЫ</h1><button id="pause">Пауза</button></header><small>Эскиз таверны · ASCII 82 × 40 · 8 кадров/сек</small><pre id="stage" role="img" aria-label="Зомби за столом в таверне; рядом кружка и мерцающая свеча, за окном дождь"></pre><footer><label for="frame">Кадр</label><input id="frame" type="range" min="0" max="47" value="0"><output id="number">01 / 48</output></footer><small>Рисунок собран из текстовых символов. <a href="tavern-frame.txt">Открыть текстовый кадр</a></small></main><script>
const frames=FRAME_DATA;let index=0,playing=!matchMedia('(prefers-reduced-motion: reduce)').matches;const stage=document.getElementById('stage'),slider=document.getElementById('frame'),number=document.getElementById('number'),pause=document.getElementById('pause');function draw(){stage.innerHTML=frames[index];slider.value=index;number.textContent=String(index+1).padStart(2,'0')+' / 48';pause.textContent=playing?'Пауза':'Продолжить'}pause.onclick=()=>{playing=!playing;draw()};slider.oninput=()=>{playing=false;index=Number(slider.value);draw()};setInterval(()=>{if(playing){index=(index+1)%frames.length;draw()}},125);draw();</script></html>'''
(ROOT/'review.html').write_text(page.replace('FRAME_DATA',json.dumps(frames)))
print('Validated 48 ASCII frames, 82x40; animated HTML and PNG frames ready')
