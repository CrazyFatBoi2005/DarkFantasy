from pathlib import Path
import json
root=Path(__file__).resolve().parents[1]
records=json.loads((root/'repairs/regeneration-review.json').read_text())
names={'K01':'Костоправ — верх ворота','R02':'Ловкач — пелерина','R06':'Ловкач — мягкий ботинок','R07':'Ловкач — беспалая перчатка'}
page=['''<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Повторная генерация — проверка формы</title><style>body{font:16px system-ui;background:#181b20;color:#eee;max-width:1440px;margin:30px auto;padding:0 20px}a{color:#b8ceff}article{padding:20px;background:#252a31;border-radius:14px;margin:24px 0}.views{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px}img{width:100%}figure{margin:0}p{line-height:1.6}.warn{color:#ffd092}</style><h1>Повторная генерация · на согласовании</h1><p>4 модели · Meshy T2.5 · без текстур · 20 кредитов. Реальные рендеры полученных FBX. Исходники прошлой попытки сохранены. Новые UV, текстуры и посадка ещё не выполнялись.</p><a href="textures.html">Все аксессуары и исправленный M05</a>''']
for r in records:
 ident=r['id'];page.append(f'<article><h2>{ident} · {names[ident]}</h2><p>{r["triangles"]} треугольников.</p>')
 if ident=='R06':page.append('<p class="warn">Силуэт улучшился, но осталось 40 открытых рёбер в двух участках сетки. Требуется локальная проверка и исправление перед текстурированием; модель пока не принята технически.</p>')
 else:page.append('<p>Открытых и неманифолдных рёбер не обнаружено. Это не заменяет проверку посадки и внутренних пересечений.</p>')
 page.append('<div class="views">')
 for view,label in [('front','Спереди'),('back','Сзади'),('top','Сверху'),('bottom','Снизу')]:
  url=f'{ident}/regenerated-v2/{view}.png';page.append(f'<figure><a href="{url}"><img src="{url}"></a><figcaption>{label}</figcaption></figure>')
 page.append(f'</div><p><a href="{ident}/regenerated-v2/source.fbx">Скачать новый FBX</a></p></article>')
(root/'regenerated.html').write_text('\n'.join(page)+'</html>')
p=root/'repairs/regeneration-tasks.json';tasks=json.loads(p.read_text())
for t in tasks:t.update(status='SUCCEEDED',consumed_credits=5,local_file=f'{t["id"]}/regenerated-v2/source.fbx',actual_triangles=next(r['triangles'] for r in records if r['id']==t['id']))
p.write_text(json.dumps(tasks,ensure_ascii=False,indent=2)+'\n')
p=root/'build_texture_review.py';s=p.read_text();s=s.replace("'M05':'Замечание пользователя о неверной грани; уточняется участок.',",'')
s=s.replace("['S02','R04','K03']","['S02','R04','K03','M05']")
s=s.replace("{'S02':'восстановлена", "{'M05':'устранено пересечение ремешка с башмаком; 158 треугольников.','S02':'восстановлена")
s=s.replace('<h1>Текстуры аксессуаров · на согласовании</h1>', '<h1>Текстуры аксессуаров · на согласовании</h1><p><a href="regenerated.html">Новые K01, R02, R06, R07 — повторная генерация с увеличенным бюджетом</a></p>')
p.write_text(s)
