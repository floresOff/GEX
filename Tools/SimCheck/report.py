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


class Run:
    def __init__(self, path, through=None):
        data = records(path)
        self.world = w = next(data)
        require(w['type']=='world', 'Missing header')
        self.seed = w['seed']
        self.days = min(w['days'],through) if through else w['days']
        self.daily, self.events, self.wars = [], [], []
        self.years, self.end = {}, None
        self.checkpoints = []
        self.predictions=[]
        self.raids=[]
        for r in data:
            kind = r['type']
            if through and r.get('tick',0) > self.days*600:
                break
            if 'tick' in r and 'date' in r:
                require(date(r['tick'],True)==r['date'], 'Clock drift')
            if kind=='day':
                day = r['day']
                require(day==len(self.daily) and r['tick']==day*600, 'Day gap')
                require(sum(r['control'])==len(w['sectors']) and r['fleet']==1+sum(r['ships']), 'Fleet or border')
                require(min(r['available'])>=0 and min(r['balance'])>=0, 'Negative balance')
                require(len(r['volume'])==len(w['goods']) and min(r['volume'])>=0,'Volume')
                if 'dismantled' in r:
                    require(r['fleet']==w['assets']+r['launches']-r['dismantled']-r['wrecks'], 'Fleet ledger')
                    require(r['retirements']==r['dismantled']+r['wrecks'], 'Loss ledger')
                self.daily.append(r)
            elif kind=='annual':
                ledger = r['l']
                require(ledger['money']==w['worldMoney'], 'Initial ledger')
                require(w['assets']+ledger['launches']-ledger['retirements']==self.daily[-1]['fleet'],'Fleet count')
                for i, qty in enumerate(r['inventory']):
                    incoming = sum(ledger[k][i] for k in ('opening','made','extracted'))
                    outgoing = sum(ledger[k][i] for k in ('processed','used','installed','construction','losses'))
                    require(qty==incoming-outgoing,'Inventory imbalance')
                self.years[r['day']] = r
                if through and self.days==r['day']:
                    break
            elif kind=='event':
                self.events.append(r)
            elif kind=='prediction':
                self.predictions.append(r)
            elif kind=='raid':
                self.raids.append(r['r'])
            elif kind=='war':
                self.wars.append(r)
            elif kind=='checkpoint':
                self.checkpoints.append(r)
            elif kind=='end':
                self.end = r
        require(len(self.daily)==self.days+1 and self.days in self.years, 'Missing complete year')
        self.d = self.daily[-1]
        self.l = self.years[self.days]['l']
        self.retired = self.l['retirements']-self.l['wrecks']
        self.f = w['factions'][:len(self.d['balance'])]
        self.sectors = w['sectors']
        if not through:
            require(self.end and self.end['validations']==self.days+1 and
                    self.end['money']==w['worldMoney'] and self.end['cash']==750,'Missing completed run')
            require(len(self.wars)==self.l['offensives']==sum(e['kind']=='War' for e in self.events),'Unrecorded war')
            require(sum(e['kind']=='Border' for e in self.events)==self.l['annexations'],'Border history')
            combat=sum(r['war']['lossesA']+r['war']['lossesB'] for r in self.wars)
            require(combat==self.l.get('combatLosses',self.l['wrecks']),'Combat losses')
            if 'civilians' in self.l:
                require(self.l['wrecks']==sum(self.l['casualties'])==combat+self.l['patrolLosses']+self.l['civilians'],'Casualties')
                require(self.l['ruins']>=self.l['rebuilt'] and self.l['raids']==len(self.raids),'Raid record')
                require(self.l.get('minefields',0)>=self.l.get('detonations',0)+self.l.get('swept',0)+self.l.get('disarmed',0),'Gate hazards')
        print(f'{self.seed} · {self.days} days · {len(self.events)} landmarks · {self.d["offensives"]} wars')


def cohort(directory, through):
    selection = [Run(p,through) for p in directory.glob('*.jsonl') if p.stem.isdigit()]
    selection.sort(key=lambda c:(c.seed!=70419,-c.seed))
    require(len(selection)>0 and len(set(r.seed for r in selection))==len(selection),'Unique, completed worlds required')
    require(len(set(r.days for r in selection))==1,'Mismatched date ranges')
    return selection


def comparison(standard, current, out):
    require(len(standard)==len(current)==3,'Comparison requires three matched campaigns')
    days = current[0].days
    require(days==standard[0].days,'Mismatched dates')
    for a,b in zip(standard,current):
        for key in ('seed','assets','stars','region','governments','worldMoney','capital','siteCount'):
            require(a.world[key]==b.world[key],f'Unmatched starting conditions {key}')
        for key in ('inventory','clearing'):
            require(a.years[0][key]==b.years[0][key],f'Unmatched resources {key}')
    fig = Figure(912, 'Как изменился флот после введения ремонта',
                 'В каждой паре на старте совпадали месторождения, запасы и флот. Игрок оставался в порту.',
                 'ДВЕ СЕРИИ ИСПЫТАНИЙ',f'01.01.001  —  {date(days*600)}     /     {days} СУТОК')
    fig.rect(55,224,79,240,SUB)
    fig.t(96,232,'Списание по возрасту',21,SUB,'s')
    fig.rect(393,224,417,240,CYAN)
    fig.t(434,232,'Ремонт по износу',21,CYAN,'s')
    fig.t(1526,232,'Списания исключают потери в боях',21,SUB,'n','rm')
    largest = max(s.retired for s in standard+current)
    columns = ((896,'Флот'),(1070,'Доставки'),(1237,'Потери в боях'),(1369,'Войны'),(1525,'Казна CAS'))
    fig.t(54,300,'Мир',20,SUB,'s')
    fig.t(229,300,'Списанные корабли',20,SUB,'s')
    for x,label in columns:
        fig.t(x,300,label,20,SUB,'s','rm')
    fig.line(54,328,1526,328)
    for i,(before,after) in enumerate(zip(standard,current)):
        y = 390+134*i
        fig.t(54,y,before.seed,28,FG,'x')
        for s,off,ink in ((before,-23,SUB),(after,23,CYAN)):
            v = y+off
            length=441*s.retired/max(1,largest)
            fig.rect(229,v-9,229+length,v+9,ink)
            fig.t(694+length-441,v,n(s.retired),23,ink,'x')
            f = s.d
            stats = [n(f['fleet']),n(f['voyages']),n(f['wrecks']),n(f['offensives']),decimal(f['balance'][5]/1e6)+' млн']
            for (x,_),value in zip(columns,stats):
                fig.t(x,v,value,24,ink,'x','rm')
        fig.line(54,y+64,1526,y+64)
    old, new = [sum(r.retired for r in group) for group in (standard,current)]
    old_jobs, new_jobs = [sum(r.d['voyages'] for r in group) for group in (standard,current)]
    saved = 100*(1-new/old)
    plus = 100*(new_jobs/old_jobs-1)
    fig.t(54,780,f"Всего списано {n(new)} вместо {n(old)} кораблей ({decimal(-saved,1)}%). Изменение числа доставок {' +' if plus>0 else ''}{decimal(plus,1)}%.",
          26,FG,'s',width=1460)
    fig.save(out/f'maintenance-{days}.png',
             'Справа указана казна Каскада в кредитах. По трём парам партий нельзя отделить влияние ремонта на войны от различий в решениях фракций.')


HEADS = ('Грузы у врат', 'Рейсы', 'Снабжение', 'Огонь', 'Кампания', 'Города')
EXPLANATIONS = ('Дорогой груз в следующие два часа', 'В срок и без новых повреждений',
                'Остановка линии в течение 120 с', 'Серьёзный урон от залпа',
                'Продвижение за двое суток', 'Снабжение города завтра ≥ 84%')


def model_metrics(runs, out):
    """Online scores come from the C# game. Every label is evaluated before the local update."""
    for r in runs:
        require(r.world['governments']==runs[0].world['governments'],'Inconsistent initial political borders')
    result=[]
    rows=[['Мир','Фракция','Модель','Наблюдений','Событий','Срабатываний','Попаданий','Правило','До адаптации','С адаптацией','Запросов','Изменений']]
    def totals(nets):
        observations=sum(m['samples'] for m in nets)
        require(all(m['learned']==m['samples'] for m in nets),'Inconsistent update count')
        return [observations]+[sum(m[k] for m in nets) for k in ('positive','alerts','correct')]+[
            sum(m[k] for m in nets)/observations/1e6 if observations else None
            for k in ('statisticalError','fixedError','squareError')]+[
            sum(m[k] for m in nets) for k in ('consultations','changes')]
    for j,title in enumerate(HEADS):
        group=[]
        for r in runs:
            a=r.years[r.days]
            all_nets=a['networks']+a['advisers']
            for f,m in enumerate(all_nets[7*j:7*j+6]):
                require(m['id']==f,'Faction mismatch')
                group.append(m)
                rows.append([r.seed,r.f[f],title]+totals([m]))
        result.append(totals(group))
    table(out/'online.csv',rows)
    fig=Figure(981,'Прогнозы шести сетей во время игры',
        'Квадратичная ошибка вероятности (метрика Брайера). Чем короче полоса, тем точнее прогноз.',
        'ПРОВЕРКА ИИ',f'{len(runs)} МИРА   /   ПО {runs[0].days} СУТОК')
    for x,label,ink in [(54,'Что предсказывает сеть',SUB),(685,'Наблюдений',SUB),(759,'Правило',SUB),(930,'Сеть в игре',CYAN),(1518,'Разница',FG)]:
        fig.t(x,244,label,20,ink,'s','rm' if x in (685,1518) else 'lm')
    fig.line(54,269,1525,269)
    maximum=max(.05,max(max(s[4] or 0,s[6] or 0) for s in result))*1.12
    for i,vals in enumerate(result):
        y=321+i*91
        size,positive,alerts,correct,ref,fixed,current,calls,changes=vals
        fig.t(54,y-13,HEADS[i],25,FG,'s')
        fig.t(55,y+18,EXPLANATIONS[i],19,SUB)
        fig.t(685,y,n(size),26,FG,'m','rm')
        if size:
            for z,score,ink in [(y-17,ref,SUB),(y+15,current,CYAN)]:
                tip=752+437*score/maximum
                fig.rect(752,z-6,tip,z+6,ink)
                fig.t(tip+15,z,decimal(score,4),21,ink,'m')
            delta=100*(current/max(ref,1e-8)-1)
            label=('+' if delta>0 else '')+decimal(delta,1)+'%'
            fig.t(1518,y,label,27,CYAN if delta<0 else CORAL,'x','rm')
        else:fig.t(750,y,'Пока нет завершённых наблюдений',21,SUB)
        fig.line(54,y+45,1525,y+45,GRID,1)
    fig.t(54,855,'Миры  '+', '.join(str(r.seed) for r in runs)+'    /    '+n(sum(r.d['voyages'] for r in runs))+
          ' доставок    /    '+n(sum(r.d['offensives'] for r in runs))+' войн',24,FG,'s',width=1460)
    fig.save(out/'online.png','Каждый прогноз записан до события. Показаны все проверки шести фракций. Для войны выборка мала, результаты предварительные.')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--supply', type=Path)
    parser.add_argument('--out', type=Path, default=Path('Builds/Reports'))
    parser.add_argument('--runs',type=Path)
    parser.add_argument('--baseline',type=Path)
    parser.add_argument('--through',type=int,help='Limit comparison to a full annual checkpoint')
    args = parser.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    if args.supply:
        supply_chart(args.supply,args.out)
    if args.runs:
        study=cohort(args.runs,args.through)
        if 'advisers' in study[0].years[study[0].days]:
            model_metrics(study,args.out)
        if args.baseline:
            comparison(cohort(args.baseline,args.through),study,args.out)


if __name__ == '__main__':
    main()
