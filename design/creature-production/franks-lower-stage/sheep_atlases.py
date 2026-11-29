"""Author the lower-only coat and eye-pose sprites using the canon sheep and approved eye source. Requires Pillow."""
import sys
from pathlib import Path
from PIL import Image
from math import cos, pi, sqrt

repo,out=(Path(p) for p in sys.argv[1:])
out.mkdir(parents=True,exist_ok=True)
sheep=repo/'Assets/Game/Art/Sheep'
# Alpha in the diffuse source describes the UV island borders, not fur transparency.
body=Image.open(next((sheep/'WoollyWanderer').glob('*.png'))).convert('RGBA')
body=body.resize((64,64),Image.Resampling.LANCZOS)
body_colors=Image.new('RGB',(64,64))
for y in range(64):
    for x in range(64):
        r,g,b,a=body.getpixel((x,y))
        body_colors.putpixel((x,y),(r,g,b) if a>8 else (83,74,64))
body_colors.save(out/'HumanEyedSheepBody.png')
eye_image=Image.open(repo/'output/sheep-eyes/cursed-eyes-pair-v1.png').convert('RGBA')
atlas=Image.new('RGBA',(64,64),(39,27,27,0))
for eye,bounds in enumerate(((142,274,811,618),(966,274,1632,618))):
    eye_open=eye_image.crop(bounds).resize((26,11),Image.Resampling.LANCZOS)
    for row in range(4):
        slide=0 if row in (0,3) else (3 if row==1 else -3)
        for y in range(2,14):
            for x in range(2,30):
                a=(x-15.5)/13.8
                b=(y-7.5)/5.9
                if abs(a)>1 or abs(b)>sqrt(max(0,1-a*a)): continue
                r,g,blue,alpha=eye_open.getpixel((max(0,min(25,x-3)),max(0,min(10,y-3))))
                if row==3:
                    groove=0 if abs(y-(8+round(cos(a*pi)*.75)))>0 else 1
                    rgb=(40,29,27) if groove else (72-round(max(0,-b)*14),56,52)
                elif alpha<110:
                    rgb=(62,43,41)
                elif slide:
                    xx=max(0,min(25,x-3-slide))
                    sr,sg,sb,sa=eye_open.getpixel((xx,max(0,min(10,y-3))))
                    if sa>170:
                        rgb=(min(220,round(sr*.93+9)),min(204,round(sg*.86+13)),min(204,round(sb*.85+12)))
                    else:
                        rgb=(min(210,max(r,130)),min(173,max(g,82)),min(167,max(blue,78)))
                else:
                    rgb=(min(220,round(r*.93+9)),min(204,round(g*.86+13)),min(204,round(blue*.85+12)))
                if row != 3:
                    # Keep the black iris and lid line while the sclera catches the actual cage lamp.
                    tint = .53 * max(0, min(1, (rgb[0] - 77) / 60))
                    rgb = tuple(round(channel + (target - channel) * tint)
                                for channel, target in zip(rgb, (187, 160, 145)))
                atlas.putpixel((eye*32+x,(3-row)*16+y),(*rgb,255))
atlas.save(out/'HumanEyedSheepEyes.png')
