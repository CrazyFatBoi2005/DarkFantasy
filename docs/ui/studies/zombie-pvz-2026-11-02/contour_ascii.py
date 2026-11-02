from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import numpy as np, html
root=Path(__file__).parent
im=Image.open(root/'zombie-pvz-redraw.png').convert('RGBA')
font=ImageFont.truetype('Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf',14)
cw,ch=round(font.getlength('M')),15
for cols in (72,96):
 rows=round(im.height/im.width*cols*cw/ch)
 a=np.array(im.resize((cols,rows),Image.Resampling.LANCZOS), dtype=float)/255
 lum=a[:,:,0]*.299+a[:,:,1]*.587+a[:,:,2]*.114
 mask=a[:,:,3]>.4
 # Alpha silhouette plus strong tonal edges preserve the cartoon's actual contours.
 gray=lum*mask
 def grad(v):
  z=np.pad(v,1,mode='edge');return ((z[1:-1,2:]-z[1:-1,:-2])*.5,(z[2:,1:-1]-z[:-2,1:-1])*.5)
 dx,dy=grad(gray);ax,ay=grad(mask.astype(float))
 strength=np.hypot(dx,dy)
 silhouette=np.hypot(ax,ay)>.1
 preview=Image.new('RGB',(cols*cw+48,rows*ch+48),'#0c0d0b');draw=ImageDraw.Draw(preview)
 lines=[];spans=[]
 for y in range(rows):
  line=[];row=[]
  for x in range(cols):
   c=' ';color=(80,85,63)
   if mask[y,x]:
    threshold = .075 if y > rows*.48 else .145
    edge=silhouette[y,x] or strength[y,x]>threshold
    if edge:
     gx,gy=(ax[y,x],ay[y,x]) if silhouette[y,x] else (dx[y,x],dy[y,x])
     c='|' if abs(gx)>abs(gy)*1.7 else '_' if abs(gy)>abs(gx)*1.7 else '/' if gx*gy>0 else '\\'
     color=(213,209,170)
    elif lum[y,x]>.83:
     c='o';color=(219,212,179)
    elif lum[y,x]>.33 and (x+y)%3==0:
     c='.';color=(122,132,91)
   line.append(c);draw.text((24+x*cw,24+y*ch),c,font=font,fill=color)
   row.append('<span style="color:rgb(%d,%d,%d)">%s</span>'%(*color,html.escape(c)))
  lines.append(''.join(line).rstrip());spans.append(''.join(row))
 preview.save(root/f'zombie-contour-{cols}col.png')
 (root/f'zombie-contour-{cols}col.txt').write_text('\n'.join(lines)+'\n')
 (root/f'zombie-contour-{cols}col.html').write_text('<meta charset="utf-8"><style>body{background:#0c0d0b}pre{font:14px/15px monospace}</style><pre>'+'\n'.join(spans)+'</pre>')
