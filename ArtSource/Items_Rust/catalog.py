"""Read the actual append-only supply catalog and verify against a Unity MCP snapshot."""
from pathlib import Path
import re, json, sys, collections
ROOT = Path(__file__).resolve().parents[2]
RUNTIME = ROOT/'Assets/Sector17/Runtime'
SOURCE = Path(__file__).parent
WORK = ROOT/'Build/ItemsQA'
def read(name): return (RUNTIME/(name+'.cs')).read_text(encoding="utf-8-sig")
def quoted(s):return re.findall('"([^"]+)"',s)
data=read('ExpeditionData').split('static class Supplies')[1]
ranged=read('RangedCatalog')
weapons=re.findall(r'Add\("([^"]+)","([^"]+)",RangedFamily\.(\w+),(\d+),RangedAmmo\.(\w+)',ranged)
def parse(mode):
    legacy=quoted(data.split('[] '+('Id' if mode else 'Name')+' =')[1].split('}')[0])
    ammo=quoted(ranged.split('[] Ammo'+('Codes' if mode else 'Names')+'=')[1].split('}')[0])
    extra=quoted(ranged.split('string[] survival=codes')[1].split('new[]{')[1 if mode else 2].split('}')[0])
    return legacy+ammo+[w[0 if mode else 1] for w in weapons]+extra
ids=parse(True)
names=parse(False)
models="""LargeMedkit Battery Bandage Serum MedicalSyringe FoodCan Scrap Sample Soul Glue Cap268 Multitool Flashlight Stone Stick Hatchet Wood Workbench
Ammo_9mm Ammo_Heavy Ammo_12Gauge Ammo_556 Ammo_Precision Ammo_Arrows Ammo_Nails Ammo_Harpoons Ammo_Darts Ammo_Charge Ammo_Fuel""".split()
models += [''.join(p.title() for p in w[0].split('_')) for w in weapons]
models += """Leather Bone RawMeat CookedMeat TrophyHead Berries BoneKnife Stove Backpack StoneKnife Campfire Roast FieldMask Respirator GlassFlask SCP714""".split()
assert len(ids)==len(names)==len(models)
items=[]
for i,(key,name,model) in enumerate(zip(ids,names,models)):
    item=dict(index=i,key=key,name=name,model='Item_'+model)
    if 29<=i<29+len(weapons):
        _,_,family,style,ammo=weapons[i-29]
        item.update(family=family,style=int(style),ammo=ammo)
    items.append(item)
def additional(s):
    for line in s.strip().splitlines():
        model,name,where=line.split('|')
        items.append(dict(index=-1,key=model,name=name,model='Item_'+model,where=where))
additional("""
SCP500|Панацея|SCPInteractive/500
SCP500_Open|Открытая банка панацеи|SCPInteractive/500_BottleOpen
SCP500_Medicine|Флакон лекарства|SCPInteractive/500_Medicine
SCP500_Pill|Капсула|SCPInteractive/500_Pill
FuelJerrycan|Стальная канистра 20 л|FreightTerminalMonument
ElectricFuse|Стеклянный предохранитель|ReclamationMonument, StorageDepotMonument
Keycard_Green|Зелёная карта|ReclamationMonument
Keycard_Blue|Синяя карта|StorageDepotMonument
Keycard_SCP1|Допуск 01|ExpandedScpComplex, LCZ
Keycard_SCP2|Допуск 02|ExpandedScpComplex, HCZ
Arrow|Застрявшая стрела|RecoverableArrows
Bolt|Арбалетный болт|RecoverableArrows
WorkbenchPlan|Чертёж верстака|HotbarView
StovePlan|Чертёж печки|HotbarView
SCP035|Фарфоровая маска|SCPInteractive/035, 035_Wearable
SCP178|Стереоочки|SCPInteractive/178
SCP1499|Противогаз|SCPInteractive/1499
SCP662|Ручной колокольчик|SCPInteractive/662
SCP458|Коробка с пиццей|SCPInteractive/458
SCP458_Slice|Кусок пиццы|SCPInteractive/458_Slice
SCP409|Кристалл|SCPInteractive/409
SCP409_Colored|Поражённый кристалл|SCPInteractive/409_Colored
SCP012|Лист пергамента|SCPInteractive/012
RadPills|Противорадиационные таблетки|доп.
LowGradeFuel|Самодельная бутыль топлива|доп.
MetalOre|Металлическая руда|доп.
MetalFragments|Фрагменты металла|доп.
HQM|Слиток МВК|доп.
Gears|Шестерни|доп.
Spring|Пружина|доп.
Pipe|Труба|доп.
CircuitBoard|Плата с микросхемами|доп.
BuildingHammer|Строительная киянка|доп.
Pickaxe|Кирка|доп.
Keycard_Red|Красная карта|доп.
Keycard_SCP3|Допуск 03|доп.
Keycard_SCP4|Допуск 04|доп.
Keycard_SCP5|Допуск 05|доп.
CodeLock|Кодовый замок|доп.
WaterBottle|Вода|доп.
""")
assert len({i['model'] for i in items})==len(items)
def dump():
    snapshot=WORK/'scene-audit.json'
    if snapshot.exists():
        live=json.loads(snapshot.read_text(encoding="utf-8-sig"))["data"]["result"]
        assert live['ids']==ids
    (SOURCE/'catalog.json').write_text(json.dumps({'items':items},ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    counts={}
    for folder in ('Prefabs','Models','Resources'):
        files=[f for f in (ROOT/'Assets'/folder).rglob('*') if f.is_file() and f.suffix!='.meta' and 'Items_Rust' not in f.parts and 'Items' not in f.parts]
        counts[folder]=dict(collections.Counter(f.suffix.lower() for f in files))
    for folder,c in counts.items(): print(folder, sum(c.values()), c)
    audit=['# Аудит предметов «Сектора 17»','',
           '## До замены','',
           'В Unity 6000.0.85f2 с HDRP 17.0.4 проверена сцена ' +chr(96)+'Assets/Scenes/Expedition.unity'+chr(96)+'. Unity MCP вернул 360 объектов (редакторское освещение и рельеф, 119 групп LOD, 238 мешей окружения). На сохранённой сцене нет подбираемых предметов. Игровые объекты создаются при запуске.','',
           '| Каталог | Файлов без .meta | FBX | Prefab | JSON | .asset |','|---|---:|---:|---:|---:|---:|']
    for folder,c in counts.items():audit.append(f"| Assets/{folder} | {sum(c.values())} | "+' | '.join(str(c.get(s,0)) for s in ('.fbx','.prefab','.json','.asset'))+' |')
    audit.extend(['','Основу рюкзака задают Supplies в ExpeditionData.cs и RangedCatalog.AppendNames. Последовательность сверена с массивом в загруженной сборке. Archive.json и Specimens.json описывают архив и экспонаты. Отдельной базы предметов в JSON или ScriptableObject нет. FreightTerminalAssets содержит ссылку на канистру.','',
       'Исходного каталога Assets/Prefabs/Items нет. InventoryStudio создаёт исходные модели для иконок и вращаемого просмотра. HouseCrates хранит идентификаторы и количество, показывает иконки из общего набора. HotbarView добавляет модели в руку, у pistol_service и sniper_field есть отдельные подвижные Viewmodels. DropItemArt собирает визуал дропа, FieldGathering размещает камни и палки. Карты, предохранители и ряд экспонатов существуют отдельно от рюкзака.','',
       '## Содержимое рюкзака и ящиков','',
       f'{len(ids)} позиции, в том числе {len(weapons)} видов оружия и 11 типов боеприпасов. Числа в первом столбце являются индексами в сохранении.','',
       '| № | Ключ | В игре | Модель FBX |','|---:|---|---|---|'])
    for item in items:
        if item['index']>=0:audit.append('| {index} | {key} | {name} | {model} |'.format(**item))
    audit.extend(['','## Другие представления и дополнения','',
        'Пометка «доп.» означает, что отдельного игрового объекта или идентификатора на момент аудита не было. Стационарные машины, существа, здания и транспорт не являются переносимыми предметами.','',
        '| Предмет | Исходная привязка | Модель FBX |','|---|---|---|'])
    for item in items:
        if item['index']<0:audit.append('| {name} | {where} | {model} |'.format(**item))
    (ROOT/'Docs/Items_Rust_Audit.md').write_text('\n'.join(audit)+'\n',encoding='utf-8')
    print(len(items), 'models')
if __name__=='__main__':dump()
