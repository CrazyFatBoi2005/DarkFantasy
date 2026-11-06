from pathlib import Path
import json, html
root=Path(__file__).resolve().parent
items=json.loads((root.parent/'concepts/manifest.json').read_text())
issues={'S01':'Текстура обновлена, но неровный ободок исходной геометрии сохранён.'}
out=['''<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Аксессуары — текстуры</title><style>body{background:#181b20;color:#eee;font:16px system-ui;margin:32px auto;max-width:1400px;padding:0 20px}a{color:#b8ceff}article{background:#252a31;padding:20px;margin:22px 0;border-radius:14px}.views{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px}img{width:100%;border-radius:8px}figure{margin:0}figcaption{padding:8px}.warn{color:#ffd092}p{line-height:1.6}.files{display:flex;flex-wrap:wrap;gap:15px}</style><h1>Аксессуары · исправления на согласовании</h1><p><a href="k04-k05-review.html">K04 и K05 — сравнить предыдущие и новые текстуры</a></p><p>Последние изменения: <a href="#S01">S01</a> · <a href="#M05">M05</a> · <a href="#R04">R04</a> · <a href="#K02">K02</a> · <a href="#K03">K03</a> · <a href="#K05">K05</a>.</p><p><a href="regenerated.html">Новые K01, R02, R06, R07 — повторная генерация с увеличенным бюджетом</a></p><p>Актуальные версии 18 моделей, 22 FBX варианта. Новые текстуры S01, K02, K03 и K05; новая непрерывная лента R04. M05 перегенерирован за 5 кредитов и показан без текстуры для согласования формы. Текстуры 256×256; прежние версии сохранены отдельно. Это реальные рендеры, примерка в Unity ещё не выполнена.</p><p>У перчаток самостоятельные левая и правая текстуры на одной исходной форме. Анатомическая адаптация под каждую руку ещё впереди. Известные дефекты геометрии отмечены отдельно.</p><a href="index.html">Исходная геометрия</a> · <a href="../concepts/index.html">Концепты</a>''']
count=0
for item in items:
    ident=item['id']; d=root/ident/('review-v4' if ident in ['K04','K05'] else 'review-v3' if ident in ['S01','R04','K02','K03','K05'] else 'regenerated-v2' if ident=='M05' else 'regenerated-v2/textured' if ident in ['K01','R02','R06','R07'] else 'repaired-v1' if ident in ['S02','R04','K03','M05'] else 'textured')
    out.append(f'<article id="{ident}"><h2>{ident} · {item["class_name"]} — {item["name"]}</h2><p>{item["slot"]}</p>')
    if ident in ['K01','R02','R06','R07']:out.append('<p>Новая геометрия и текстура: '+str({'K01':414,'R02':626,'R06':1068,'R07':1072}[ident])+' треугольников. На согласовании.</p>')
    if ident in ['S02','R04','K03','M05']:out.append('<p>Исправленная версия: '+{'M05':'новая генерация за 5 кредитов, 836 треугольников. БЕЗ ТЕКСТУРЫ — сначала оценка формы.','S02':'восстановлена кожаная лента; сохранена исходная пряжка. 262 треугольника.','R04':'непрерывная лента пересобрана; оригинальные пряжка, язычок и свободный конец сохранены. 290 треугольников.','K03':'открыта горловина, добавлена толщина ткани. 332 треугольника.'}[ident]+'</p>')
    if ident in issues:out.append(f'<p class="warn">Требует исправления/оценки формы: {issues[ident]}</p>')
    if d.exists():
        fronts=sorted(d.glob('*front.png'))
        out.append('<div class="views">')
        for front in fronts:
            for p in (front,front.with_name(front.name.replace('front','back'))):
                if p.exists():
                    rel=p.relative_to(root).as_posix();out.append(f'<figure><a href="{rel}"><img loading="lazy" src="{rel}"></a><figcaption>{p.stem}</figcaption></figure>')
        out.append('</div><p class="files">')
        for p in sorted(d.glob('*.fbx')):
            if p.name=='source-repaired.fbx':continue
            count+=1;out.append(f'<a href="{p.relative_to(root).as_posix()}">{p.name}</a>')
        out.append('</p>')
    out.append(f'<a href="../concepts/{item["path"]}">Референс</a></article>')
out.append('<p>Справка: Free Retry доступен в веб-сервисе по условиям тарифа, но обычные API-генерации не поддерживают бесплатный повтор. <a href="https://help.meshy.ai/en/articles/9992034-does-the-meshy-api-support-retry-for-generations">Справка Meshy</a>.</p></html>')
assert count==22,count
(root/'textures.html').write_text('\n'.join(out))
print(f'Gallery built: {count} FBX variants')
