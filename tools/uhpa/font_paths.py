"""Discover installed Cyrillic-capable fonts without a developer-specific path."""
import os
from pathlib import Path

def find_font(role='Body'):
    names={
        'Body':['arial.ttf','Arial.ttf','DejaVuSans.ttf','LiberationSans-Regular.ttf'],
        'Bold':['arialbd.ttf','Arial Bold.ttf','DejaVuSans-Bold.ttf','LiberationSans-Bold.ttf'],
        'Italic':['ariali.ttf','Arial Italic.ttf','DejaVuSans-Oblique.ttf','LiberationSans-Italic.ttf'],
        'Mono':['consola.ttf','DejaVuSansMono.ttf','LiberationMono-Regular.ttf','Menlo.ttc'],
    }[role]
    roots=[]
    if os.environ.get('UHPA_FONT_DIR'):roots.append(Path(os.environ['UHPA_FONT_DIR']))
    if os.environ.get('WINDIR'):roots.append(Path(os.environ['WINDIR'])/'Fonts')
    roots.extend([Path.home()/'.fonts',Path.home()/'.local/share/fonts',Path.home()/'Library/Fonts',Path('/usr/share/fonts'),Path('/usr/local/share/fonts'),Path('/Library/Fonts'),Path('/System/Library/Fonts/Supplemental')])
    for name in names:
        for root in roots:
            if not root.is_dir():continue
            direct=root/name
            if direct.is_file():return str(direct)
            match=next(root.rglob(name),None)
            if match:return str(match)
    raise RuntimeError('Install Arial, DejaVu Sans or Liberation fonts, or set UHPA_FONT_DIR; missing role: '+role)
