from pathlib import Path
from PIL import Image, ImageOps, ImageDraw
import json
root=Path(__file__).resolve().parent
boxes={
'strongman':{'S01':(25,60,490,450),'S02':(550,35,965,450),'S03':(1010,130,1520,430),'S04-L':(40,620,270,875),'S04-R':(275,620,495,875),'S05':(550,550,965,940)},
'mage':{'M01':(10,35,560,445),'M02':(560,135,1065,445),'M03':(1095,155,1515,435),'M04':(120,555,445,930),'M05':(550,595,1005,925)},
'rogue':{'R01':(35,170,365,405),'R02':(390,205,760,415),'R03':(810,155,1080,435),'R04':(1130,220,1495,425),'R05-L':(65,640,195,810),'R05-R':(215,640,350,810),'R06':(435,570,700,835)},
'kostoprav':{'K01':(80,110,430,330),'K02':(530,145,880,345),'K03':(960,70,1515,345),'K04':(45,515,515,890),'K05':(550,515,1020,895)}}
budgets={'S01':112,'S02':100,'S03':100,'S04-L':100,'S04-R':100,'S05':120,'M01':160,'M02':100,'M03':100,'M04':100,'M05':112,'R01':100,'R02':100,'R03':100,'R04':100,'R05-L':100,'R05-R':100,'R06':100,'K01':100,'K02':100,'K03':100,'K04':100,'K05':112}
items=[]
thumbs=[]
for cls,entries in boxes.items():
 source=Image.open(root/f'{cls}-kit.png').convert('RGB')
 for key,box in entries.items():
  crop=source.crop(box)
  # Keep the original background and object pixels; only crop, pad and resize.
  side=max(crop.size)+48
  square=Image.new('RGB',(side,side),crop.getpixel((0,0)))
  square.paste(crop,((side-crop.width)//2,(side-crop.height)//2))
  square=square.resize((1024,1024),Image.Resampling.LANCZOS)
  name=f'{key}-{cls}.png';square.save(root/'items'/name)
  items.append({'id':key,'class':cls,'reference':f'items/{name}','source_box':box,'meshy_target_polycount':budgets[key],'note':'Single shoe design for BOTH feet; mirror the finished mesh for opposite foot.' if key in ['S05','M05','R06','K05'] else ''})
  thumb=ImageOps.contain(square,(240,240));tile=Image.new('RGB',(256,280),(220,218,213));tile.paste(thumb,((256-thumb.width)//2,0));ImageDraw.Draw(tile).text((12,253),key,fill=(30,30,30));thumbs.append(tile)
cols=5;rows=(len(thumbs)+cols-1)//cols
sheet=Image.new('RGB',(cols*256,rows*280),(230,228,223))
for i,t in enumerate(thumbs):sheet.paste(t,((i%cols)*256,(i//cols)*280))
sheet.save(root/'items-contact-sheet.png')
(root/'items'/'manifest.json').write_text(json.dumps({'status':'references_prepared_not_submitted','model':'meshy-t2.5','model_type':'smart-topology','topology':'triangle','target_formats':['fbx'],'should_texture':False,'cost_per_mesh':5,'note':'API minimum100 triangles; lower art budgets require later local simplification. No remesh/rig/extra paid steps authorized. Common C01 excluded by user decision.','items':items},ensure_ascii=False,indent=2)+'\n')
print(f'Prepared {len(items)} isolated item references')
