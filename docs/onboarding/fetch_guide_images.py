from pathlib import Path
from urllib.request import urlopen, Request
import json

out=Path(__file__).resolve().parent/'images'
out.mkdir(exist_ok=True)
files={
 'hierarchy.png':('hierarchy-window.png','https://docs.unity3d.com/6000.0/Documentation/Manual/Hierarchy.html'),
 'parenting.png':('parenting-in-hierarchy-window.png','https://docs.unity3d.com/6000.0/Documentation/Manual/Hierarchy.html'),
 'project.png':('project-window-wide-layout.png','https://docs.unity3d.com/6000.0/Documentation/Manual/ProjectView.html'),
 'console.png':('Console.png','https://docs.unity3d.com/6000.0/Documentation/Manual/Console.html'),
 'game.png':('game-view-window.png','https://docs.unity3d.com/6000.0/Documentation/Manual/GameView.html'),
 'play.png':('Editor-PlayButtons.png','https://docs.unity3d.com/6000.0/Documentation/Manual/GameView.html'),
}
manifest=[]
for name,(remote,page) in files.items():
 url='https://docs.unity.com/api/media?file=/engine/6000.0/media/images/'+remote
 with urlopen(Request(url,headers={'User-Agent':'Mozilla/5.0'}),timeout=35) as r:
  data=r.read()
 (out/name).write_bytes(data)
 manifest.append({'file':name,'image_url':url,'source_page':page,'credit':'Unity Technologies, Unity 6.0 Manual','downloaded':'2026-11-05'})
 print(name,len(data))
(out/'sources.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
