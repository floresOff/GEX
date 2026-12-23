"""Recreate portable Russian reports from completed SimCheck experiments (Python 3 + Pillow)."""
import argparse
import csv
import json
import math
import os
from collections import Counter
from functools import lru_cache
from pathlib import Path
from statistics import mean

from PIL import Image, ImageDraw, ImageFont

BG, PANEL, GRID, SUB, FG = '#091521', '#112434', '#274151', '#adc5d6', '#f4f8fc'
CYAN, BLUE, ORANGE, CORAL, PURPLE = '#63e5ca', '#82c7ff', '#ffd183', '#ff9281', '#c5b5ff'
FLAGS = (BLUE, CYAN, PURPLE, '#c6e382', ORANGE, CORAL)
MONTHS = (31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31)


def date(tick, stamp=False):
    day, step = divmod(tick, 600)
    year, day = divmod(day, 365)
    month = 1
    while day >= MONTHS[month-1]:
        day -= MONTHS[month-1]
        month += 1
    result = f'{1+day:02}.{month:02}.{1+year:03}'
    if stamp:
        h, m = divmod(step*1440//600, 60)
        result += f'  {h:02}:{m:02}'
    return result


def n(value):
    return f'{value:,}'.replace(',', ' ')


def decimal(value, places=2):
    return f'{value:.{places}f}'.replace('.', ',')


def records(path):
    with path.open(encoding='utf-8-sig') as source:
        for i, line in enumerate(source, 1):
            try:
                yield json.loads(line)
            except ValueError as ex:
                raise ValueError(f'Incomplete record {path.name} line {i}') from ex


def require(condition, label):
    if not condition:
        raise ValueError(label)


def table(file, rows):
    with file.open('w', encoding='utf-8-sig', newline='') as handle:
        csv.writer(handle, delimiter=';').writerows(rows)


@lru_cache(maxsize=256)
def font(size, style):
    windows = {'n': 'segoeui', 's': 'seguisb', 'b': 'segoeuib', 'm': 'consola', 'x': 'consolab'}[style]
    portable = 'DejaVuSans' + ('Mono' if style in 'mx' else '') + ('-Bold' if style in 'bsx' else '')
    for name in (Path(os.environ.get('WINDIR', 'C:/Windows'))/'Fonts'/f'{windows}.ttf',
                 Path(f'/usr/share/fonts/truetype/dejavu/{portable}.ttf'), Path(portable+'.ttf')):
        try:
            return ImageFont.truetype(str(name), size)
        except OSError:
            pass
    raise RuntimeError('Install Segoe UI or DejaVu Sans with Cyrillic support.')


class Figure:
    """Static plots. Geometry, units and scale labels are taken from the same raw series."""
    width = 1580

    def __init__(self, height, title, lead, tag, edition):
        self.height = height
        self.im = Image.new('RGB', (self.width, height), BG)
        self.d = ImageDraw.Draw(self.im)
        self.t(54, 43, 'GEX', 32, CYAN, 'b')
        self.t(150, 44, '/   НАБЛЮДЕНИЕ ЗА ВСЕЛЕННОЙ     /     '+tag, 20, SUB, 'x')
        self.t(1526, 44, edition, 21, CYAN, 'm', 'rm', 570)
        self.line(54, 79, 1526, 79)
        self.t(51, 126, title, 46, FG, 'b', width=1480)
        self.t(55, 181, lead, 24, SUB, width=1468)

    def t(self, x, y, value, size=22, color=FG, style='n', anchor='lm', width=None):
        value = str(value)
        while width and self.d.textlength(value, font=font(size, style)) > width and size > 11:
            size -= 1
        used = font(size, style)
        bx = self.d.textbbox((x, y), value, font=used, anchor=anchor)
        require(bx[0] >= 0 and bx[1] >= 0 and bx[2] <= self.width and bx[3] <= self.height
                and (not width or bx[2]-bx[0] <= width+4), f'Label overflow {value}')
        self.d.text((x, y), value, fill=color, font=used, anchor=anchor)

    def rect(self, left, top, right, bottom, color=PANEL):
        self.d.rectangle((left, top, right, bottom), color)

    def line(self, left, top, right, bottom, color=GRID, weight=2):
        self.d.line((left, top, right, bottom), color, weight)

    def dot(self, x, y, color, radius=5):
        self.d.ellipse((x-radius, y-radius, x+radius, y+radius), fill=color)

    def save(self, path, note):
        self.line(54, self.height-75, 1526, self.height-75)
        self.t(54, self.height-38, note, 21, SUB, width=1470)
        self.im.save(path)


def read_twins(path):
    rows = list(records(path))
    meta, end = rows[0], rows[-1]
    require(meta['type']=='study' and end['type']=='end', 'Missing completed twin study')
    require(end['money']==end['control']==end['shock']==meta['money'], 'Currency mismatch')
    branches = [[r for r in rows if r['type']=='day' and r['branch'] in ('common', name)]
                for name in ('control','shock')]
    for series in branches:
        require([r['day'] for r in series] == list(range(meta['horizon']+1)), 'Wrong study dates')
        require(all(r['date']==date(r['tick'],True) for r in series), 'Wrong study calendar')
    return meta, *branches


def delta(series, start, end, key):
    return series[end][key]-series[start][key]


def supply_chart(path, out):
    meta, control, shock = read_twins(path)
    start, stop, last = meta['split'], meta['restart'], meta['horizon']
    begin = max(0, start-5)
    tail = min(last, stop+10)
    dates = [date(r['tick']) for r in control]
    seed = meta['seed']
    count = control[start]['refineries']
    fig = Figure(1090, 'Как флот пережил остановку нефтепереработки',
                 f'В одной копии мира {dates[start]} остановили все {count} заводов. {dates[stop]} их запустили. Вторую копию оставили без изменений.',
                 'ПРОВЕРКА СНАБЖЕНИЯ', f'МИР {seed}     /     {dates[begin]}  —  {dates[tail]}')
    fig.line(57, 237, 94, 237, BLUE, 5)
    fig.t(108, 237, 'Контроль', 21, BLUE, 's')
    fig.line(282, 237, 318, 237, ORANGE, 5)
    fig.dot(300, 237, ORANGE, 6)
    fig.t(333, 237, 'Остановка и восстановление', 21, ORANGE, 's')
    fig.rect(719, 226, 753, 248, '#513039')
    fig.t(768, 237, f'Простой заводов с {dates[start][:5]} до {dates[stop][:5]}', 21, SUB)
    fig.t(1524, 237, f'{dates[stop][:5]} до запуска', 21, FG, 's', 'rm')
    left, right = 338, 1235
    def xpos(day):
        return left+(day-begin)*(right-left)/(tail-begin)
    first, bottom = 288, 839
    fig.rect(xpos(start), first, xpos(stop), bottom, '#311f2b')
    fig.line(xpos(start), first, xpos(start), bottom, '#9e5961', 2)
    fig.line(xpos(stop), first, xpos(stop), bottom, '#9e5961', 2)
    fig.line(1270, first, 1270, bottom)
    panels = [
        ('fuelPrice', 'Цена топлива', 'кредитов за единицу', 100),
        ('stock', 'Топливо на АЗС', 'доступных единиц', 1),
        ('noFuel', 'Пустые баки', 'кораблей', 1)
    ]
    for row, (key, title, unit, divisor) in enumerate(panels):
        top = first+row*200
        bot = top+151
        fig.t(55, top+53, title, 24, FG, 's')
        fig.t(55, top+92, unit, 19, SUB)
        values = [s[i][key]/divisor for s in (control,shock) for i in range(begin,tail+1)]
        step = 1 if divisor==100 else (5000 if key=='stock' else 50)
        low = math.floor(min(values)) if divisor==100 else 0
        high = max(low+1,math.ceil(max(values)/step)*step)
        def ypos(value):
            return bot-(value-low)/(high-low)*(bot-top)
        for value in (low, (low+high)/2, high):
            y = ypos(value)
            fig.line(left, y, right, y)
            label = decimal(value, 1) if value%1 else n(int(value))
            fig.t(left-17, y, label, 19, SUB, 'm', 'rm', 90)
        for series, ink in ((control,BLUE),(shock,ORANGE)):
            points = [(xpos(i),ypos(series[i][key]/divisor)) for i in range(begin,tail+1)]
            fig.d.line(points, ink, 4, joint='curve')
            if series is shock:
                for x,y in points:
                    fig.dot(x, y, ink, 4)
            end = series[stop][key]
            text = decimal(end/divisor) if divisor==100 else n(end)
            pos = top+(50 if series is control else 104)
            fig.t(1301, pos, 'контр.' if series is control else 'опыт', 20, ink)
            fig.t(1523, pos, text, 32, ink, 'x', 'rm', 144)
    ticks = [begin, start, stop, stop+5, tail]
    for i in ticks:
        fig.t(xpos(i), bottom+35, dates[i][:5], 21, FG if i in (start,stop) else SUB, 'x', 'mm')
    loads = [delta(series,start,stop,'voyages') for series in (control,shock)]
    gap = abs(100*(loads[1]/loads[0]-1))
    direction = 'меньше' if loads[1] <= loads[0] else 'больше'
    fig.t(55,922,f'За семь суток перевозчики выполнили {n(loads[1])} доставок против {n(loads[0])} в контроле. Это на {decimal(gap,1)}% {direction}.',26,FG,'s',width=1465)
    fig.t(55,967,f"Новых заводов в работе — {shock[stop]['refineries']}. Запас был доступен на {shock[stop]['pumps']} из {shock[stop]['stations']} заправок. Электросудов без заряда — {shock[stop]['noPower']}.",23,SUB,width=1465)
    fig.save(out/'supply.png',f'Данные на 00:00. Цена взвешена по оплаченному объёму за сутки. Запас на АЗС показан для независимого пилота. Срез на {dates[stop][:5]} сделан до запуска.')
    rows = [(r['branch'],r['date'],r['tick'],r['refineries'],r['pumps'],r['stations'],r['stock'],r['fuelPrice'],r['fuelVolume'],
             r['liquid'],r['noFuel'],r['electric'],r['noPower'],r['voyages'],r['production'],r['charged'],r['liquidM'],r['electricM'])
            for series in (control,shock) for r in series if r['branch']!='common' or series is control]
    table(out/'supply.csv', [('Ветка','Дата','Шаг','Переработка','Заправки с топливом','Всего заправок','Свободно на АЗС',
                             'Цена топлива в сотых кредита','Оплаченный объём за сутки','На топливе','Без топлива','На батареях',
                             'Без заряда','Доставки с начала','Топливо произведено','Заряжено ячеек','Пробег на топливе, м','Пробег на батареях, м'), *rows])
    print(f'Twin {seed} · {loads} · {out}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--supply', type=Path)
    parser.add_argument('--out', type=Path, default=Path('Builds/Reports'))
    args = parser.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    if args.supply:
        supply_chart(args.supply,args.out)


if __name__ == '__main__':
    main()
