"""Build the 64px house material study from local CC0 sources; no lit renders baked in."""
from pathlib import Path
import argparse, json, random
from PIL import Image, ImageOps, ImageEnhance, ImageDraw
p=argparse.ArgumentParser();p.add_argument('--library',type=Path,required=True);a=p.parse_args()
out=Path('Assets/Game/Art/FranksFarmArchitecture/HouseInteriorR1/Textures');out.mkdir(parents=True,exist_ok=True)
base=out.parents[1]/'HouseExterior';sources=[]
def save(name,im,source):
    im=im.convert('RGB').resize((64,64),Image.Resampling.BOX)
    im.save(out/(name+'.png'));assert Image.open(out/(name+'.png')).size==(64,64)
    sources.append({'texture':name,'source':source})
def cc(name,group,index,dark,light):
    f=next((a.library/'tiny-textures-2').glob(f'*128*/*/{group}/{group}_{index:02}-128x128.png'))
    im=ImageOps.colorize(ImageOps.grayscale(Image.open(f)),dark,light)
    save(name,im,str(f.relative_to(a.library)))
cc('LimeWarm','Plaster',9,'#68635a','#a79d85')
cc('LimeCool','Plaster',16,'#555b58','#939c92')
cc('PlasterWorn','Plaster',1,'#514a42','#8e8576')
cc('KitchenLime','Plaster',10,'#736d5a','#b7af96')
cc('WorkshopBrick','Brick',16,'#302b27','#786653')
cc('CellarFlags','Brick',8,'#2d3030','#787a70')
cc('Pine','Wood',20,'#4e4030','#a58d64')
cc('Oak','Wood',19,'#332b25','#806e54')
cc('Leather','Plaster',6,'#302822','#655342')
cc('Clay','Plaster',10,'#514238','#9a8870')
cc('Paper','Plaster',9,'#77705d','#bdb299')
for name,lo,hi in [('Cloth','#413e37','#7a7764'),('Linen','#6b695c','#a9a48e'),('RedCloth','#372b29','#745047')]:
    im=Image.new('RGB',(64,64));px=im.load();r=random.Random(41)
    for y in range(64):
        for x in range(64):
            t=.38+(.13 if x%4==0 else 0)+(.10 if y%4==0 else 0)+r.choice([-.04,0,.04])
            colors=[tuple(bytes.fromhex(s[1:])) for s in (lo,hi)]
            px[x,y]=tuple(round(l*(1-t)+h*t) for l,h in zip(*colors))
    d=ImageDraw.Draw(im);d.line((44,21,54,21,54,31),fill=hi,width=1)
    save(name,im,'Local woven swatch: warp/weft with a small repaired patch')
for name,colors in [('RugRust',('#40332d','#735246','#8f7862')),('RugAsh',('#3c403c','#60665b','#a09677'))]:
    im=Image.new('RGB',(64,64),colors[0]);d=ImageDraw.Draw(im)
    for inset in (3,6,10):d.rectangle((inset,inset,63-inset,63-inset),outline=colors[2 if inset==6 else 1],width=1)
    for y in range(15,53,12):
        for x in range(15,53,12):d.polygon([(x,y-4),(x+4,y),(x,y+4),(x-4,y)],outline=colors[1])
    r=random.Random(9)
    for i in range(85):
        x=r.randrange(64);y=r.randrange(64);d.point((x,y),fill=colors[0])
    save(name,im,'Local woven rug: broad faded diamonds, broken border')
for name,lo,hi in [('FloorOak','#302a26','#877662'),('FloorPine','#4a4235','#9a8e73')]:
    save(name,ImageOps.colorize(ImageOps.grayscale(Image.open(base/'HouseInteriorOak64.png')),lo,hi),'Existing HouseInteriorOak64.png; same board joints, recolored')
for n in ['Iron']:
    save(n,Image.open(base/'HouseIron64.png'),'Existing house HouseIron64.png')
# Pelt shades are broad tufts rather than a competing high-frequency pattern.
cc('Hide','Plaster',1,'#574e3f','#9f9375')
(out.parent/'texture-sources.json').write_text(json.dumps(sources,ensure_ascii=False,indent=2)+'\n')
print(f'{len(sources)} exact 64×64 textures')
