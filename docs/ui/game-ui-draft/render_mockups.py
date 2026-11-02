"""Static UI design boards, not a substitute for Unity implementation or responsive tests."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import html
ROOT=Path(__file__).parent
FONT='Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf'
BG='#0c0d0b';INK='#c5bfa4';GOLD='#b99753';MUTED='#817c69';GREEN='#8fa66d';RULE='#353225'
def font(n=22):return ImageFont.truetype(FONT,n)
def board(title,subtitle,lang,world=False):
 im=Image.open(ROOT/'world.png').convert('RGB') if world else Image.new('RGB',(1600,900),BG)
 d=ImageDraw.Draw(im)
 if world:d.rectangle((75,55,1525,845),fill=BG)
 d.rectangle((75,55,1525,845),outline=RULE)
 d.text((130,90),'DARKFANTASY',font=font(22),fill=INK)
 d.text((1310,90),'[RU] EN' if lang=='ru' else 'RU [EN]',font=font(22),fill=INK)
 d.text((130,170),title,font=font(36),fill=INK)
 d.text((130,230),subtitle,font=font(20),fill=MUTED)
 d.text((130,794),'МАКЕТ · ПРИМЕР ДАННЫХ' if lang=='ru' else 'DESIGN DRAFT · EXAMPLE DATA',font=font(14),fill=MUTED)
 return im,d

def text(d,x,y,value,size=22,color=INK):
 assert x+font(size).getlength(value)<1530,(value,x)
 d.text((x,y),value,font=font(size),fill=color)
def button(d,y,label,selected=False,width=800):
 if selected:d.rectangle((130,y-8,130+width,y+39),fill='#302711')
 text(d,148,y,label,color=GOLD if selected else INK)
def save(im,name,lang):im.save(ROOT/f'{name}-{lang}.png')
for lang in ['ru','en']:
 def T(ru,en):return ru if lang=='ru' else en
 im,d=board(T('ГЛАВНОЕ МЕНЮ','MAIN MENU'),T('Начало смены.','Before the shift.'),lang)
 for i,label in enumerate([T('1  СОЗДАТЬ ИГРУ','1  CREATE GAME'),T('2  ВОЙТИ ПО КОДУ','2  JOIN BY CODE'),T('3  НАСТРОЙКИ','3  SETTINGS'),T('4  УПРАВЛЕНИЕ','4  CONTROLS'),T('5  ВЫХОД','5  QUIT')]):button(d,350+i*66,label,i==0,730)
 portrait=Image.open('docs/ui/screenshots/live-zombie-portrait-dim.png').crop((1200,250,1750,920)).resize((390,475),Image.Resampling.NEAREST)
 im.paste(portrait,(1050,260));d=ImageDraw.Draw(im);text(d,1050,200,T('> ТЕЛО','> BODY'),color=GOLD)
 save(im,'01-main',lang)
 im,d=board(T('ВОЙТИ В ИГРУ','JOIN GAME'),T('Имя и код комнаты.','Your name and room code.'),lang)
 for label,value,y in [(T('ИМЯ','NAME'),'Ezhik',335),(T('КОД КОМНАТЫ','ROOM CODE'),'7QX441',455)]:
  text(d,130,y,label,color=MUTED);d.rectangle((130,y+40,900,y+96),outline=RULE);text(d,150,y+55,value)
 button(d,630,T('>  ВОЙТИ','>  JOIN'),True);button(d,700,T('<  НАЗАД','<  BACK'))
 text(d,1040,350,T('ПОДКЛЮЧЕНИЕ','CONNECTION'),color=GOLD);text(d,1040,402,T('ОЖИДАНИЕ ВВОДА','WAITING FOR INPUT'),size=18,color=MUTED)
 text(d,1040,480,T('Ошибка остаётся здесь.','Errors stay here.'),size=18,color=MUTED);text(d,1040,515,T('Введённое не теряется.','Keep entered details.'),size=18,color=MUTED)
 save(im,'02-join',lang)
 im,d=board(T('КОМНАТА','ROOM'),T('Подключаемся здесь. Собираемся в хабе.','Connect here. Gather in the hub.'),lang)
 text(d,130,310,T('КОД: 7QX441   [КОПИРОВАТЬ]','CODE: 7QX441   [COPY]'),color=GOLD)
 for i,(name,role) in enumerate([('Ezhik',T('ХОСТ','HOST')),('Moth',T('ПОДКЛЮЧЁН','CONNECTED')),('Bone',T('ПОДКЛЮЧЁН','CONNECTED'))]):
  y=390+i*55;text(d,150,y,name);text(d,530,y,role,size=18,color=GREEN)
 text(d,130,595,T('В хабе встаньте вместе у портала.','In the hub, gather inside the portal.'),size=20,color=MUTED)
 button(d,660,T('>  ВОЙТИ В ХАБ','>  ENTER HUB'),True);button(d,725,T('<  ПОКИНУТЬ КОМНАТУ','<  LEAVE ROOM'))
 text(d,1050,330,T('УЧАСТНИКИ 3 / 4','PLAYERS 3 / 4'),color=GOLD)
 text(d,1050,385,T('СЕТЬ ПОДКЛЮЧЕНА','NETWORK ONLINE'),size=18,color=GREEN)
 text(d,1050,425,T('ГОЛОС ПОДКЛЮЧЁН','VOICE CONNECTED'),size=18,color=GREEN)
 text(d,1050,560,T('Вход запускает хост.','The host opens the hub.'),size=18,color=MUTED)
 save(im,'03-room',lang)
 im,d=board(T('НАСТРОЙКИ','SETTINGS'),T('Одни настройки в меню и внутри игры.','Shared by the main menu and in-game menu.'),lang)
 tabs=[T('ЗВУК','AUDIO'),T('ЭКРАН','DISPLAY'),T('УПРАВЛЕНИЕ','CONTROLS'),T('ИНТЕРФЕЙС','INTERFACE')]
 for i,tab in enumerate(tabs):text(d,130+i*300,310,tab,color=GOLD if i==0 else MUTED)
 labels=[(T('ОБЩАЯ ГРОМКОСТЬ','MASTER VOLUME'),'[========--] 80%',390),(T('ВХОДЯЩИЙ ГОЛОС','INCOMING VOICE'),'[=======---] 70%',455),(T('МИКРОФОН','MICROPHONE'),'[====|=====] 0 dB',520),(T('УСТРОЙСТВО ВВОДА','INPUT DEVICE'),T('<  СИСТЕМНОЕ  >','<  DEFAULT  >'),585)]
 for label,value,y in labels:text(d,130,y,label);text(d,800,y,value,color=GOLD)
 text(d,130,660,T('МИКРОФОН: ВКЛ','MICROPHONE: ON'),size=20,color=GREEN)
 text(d,800,660,T('Сохраняется автоматически.','Saved automatically.'),size=18,color=MUTED)
 button(d,725,T('<  НАЗАД','<  BACK'))
 save(im,'04-settings',lang)
 # In-game HUD uses an actual render, with illustrative UI states clearly marked.
 im=Image.open(ROOT/'world.png').convert('RGB');d=ImageDraw.Draw(im)
 d.rectangle((50,50,555,164),fill=BG,outline=RULE)
 text(d,72,68,T('ПОРТАЛ','PORTAL'),size=20,color=GOLD)
 text(d,72,110,T('2 / 3 В КРУГЕ · ЖДЁМ ОСТАЛЬНЫХ','2 / 3 INSIDE · WAITING'),size=18)
 d.line((794,450,806,450),fill=INK,width=1);d.line((800,444,800,456),fill=INK,width=1)
 d.rectangle((650,660,950,706),fill=BG);text(d,685,673,T('[E] ВЗЯТЬ','[E] TAKE'),size=20)
 text(d,50,800,T('МИКРОФОН ВЫКЛ','MICROPHONE OFF'),size=18,color=MUTED)
 text(d,1280,800,T('ESC  МЕНЮ','ESC  MENU'),size=18,color=MUTED)
 text(d,50,860,T('МАКЕТ · ПРИМЕР СОСТОЯНИЙ НА КАДРЕ PORTALFLOOR','DESIGN DRAFT · EXAMPLE STATES ON PORTALFLOOR'),size=12,color=MUTED)
 save(im,'05-hud',lang)
 im=Image.open(ROOT/'world.png').convert('RGB');d=ImageDraw.Draw(im)
 d.rectangle((75,55,870,845),fill=BG,outline=RULE)
 text(d,130,100,T('> МЕНЮ','> MENU'),color=GOLD)
 text(d,130,175,T('ИГРА ПРОДОЛЖАЕТСЯ','THE GAME CONTINUES'),size=28)
 text(d,130,232,T('Кооперативный мир не останавливается.','The co-op world keeps running.'),size=18,color=MUTED)
 for i,label in enumerate([T('1  ВЕРНУТЬСЯ','1  RESUME'),T('2  НАСТРОЙКИ','2  SETTINGS'),T('3  УПРАВЛЕНИЕ','3  CONTROLS'),T('4  УЧАСТНИКИ / КОД','4  PLAYERS / CODE'),T('5  ПОКИНУТЬ КОМНАТУ','5  LEAVE ROOM'),T('6  ВЫХОД ИЗ ИГРЫ','6  QUIT GAME')]):button(d,340+i*58,label,i==0,660)
 text(d,130,740,T('Выход хоста завершит комнату.','If the host leaves, the room closes.'),size=18,color=MUTED)
 text(d,130,800,T('МАКЕТ · ESC ВНУТРИ ИГРЫ','DESIGN DRAFT · IN-GAME ESC'),size=12,color=MUTED)
 save(im,'06-pause',lang)

cards=[]
for name,title in [('01-main','Главное меню'),('02-join','Подключение'),('03-room','Комната → хаб'),('04-settings','Общие настройки'),('05-hud','Контекстный HUD'),('06-pause','ESC в игре')]:
 cards.append(f'<section><h2>{title}</h2><a href="{name}-ru.png"><img class="ru" src="{name}-ru.png"></a><a href="{name}-en.png"><img class="en" src="{name}-en.png"></a></section>')
(ROOT/'review.html').write_text('<!doctype html><meta charset="utf-8"><title>Game UI — макеты</title><style>body{background:#0c0d0b;color:#c5bfa4;font:16px monospace;margin:30px}h1,h2{font-weight:normal}h2{font-size:18px;color:#b99753}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(460px,1fr));gap:24px}img{width:100%;border:1px solid #353225}.en{display:none}body.english .en{display:block}body.english .ru{display:none}button{background:none;color:#c5bfa4;padding:10px;border:1px solid #817c69;margin:10px 0 25px;cursor:pointer}p{color:#817c69}</style><h1>Интерфейс: старт → комната → хаб → портал → вылазка</h1><p>Статические макеты. Данные участников и HUD — примеры, не результат работающего сетевого потока.</p><button onclick="document.body.classList.toggle(\'english\')">RU / EN</button><main>'+''.join(cards)+'</main>')
print('Rendered 12 design boards: 6 screens in RU and EN; text bounds checked')
