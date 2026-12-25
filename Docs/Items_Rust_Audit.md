# Аудит предметов «Сектора 17»

## До замены

В Unity 6000.0.85f2 с HDRP 17.0.4 проверена сцена `Assets/Scenes/Expedition.unity`. Unity MCP вернул 360 объектов (редакторское освещение и рельеф, 119 групп LOD, 238 мешей окружения). На сохранённой сцене нет подбираемых предметов. Игровые объекты создаются при запуске.

| Каталог | Файлов без .meta | FBX | Prefab | JSON | .asset |
|---|---:|---:|---:|---:|---:|
| Assets/Prefabs | 52 | 0 | 52 | 0 | 0 |
| Assets/Models | 624 | 112 | 0 | 40 | 0 |
| Assets/Resources | 395 | 0 | 37 | 2 | 36 |

Основу рюкзака задают Supplies в ExpeditionData.cs и RangedCatalog.AppendNames. Последовательность сверена с массивом в загруженной сборке. Archive.json и Specimens.json описывают архив и экспонаты. Отдельной базы предметов в JSON или ScriptableObject нет. FreightTerminalAssets содержит ссылку на канистру.

Исходного каталога Assets/Prefabs/Items нет. InventoryStudio создаёт исходные модели для иконок и вращаемого просмотра. HouseCrates хранит идентификаторы и количество, показывает иконки из общего набора. HotbarView добавляет модели в руку, у pistol_service и sniper_field есть отдельные подвижные Viewmodels. DropItemArt собирает визуал дропа, FieldGathering размещает камни и палки. Карты, предохранители и ряд экспонатов существуют отдельно от рюкзака.

## Содержимое рюкзака и ящиков

82 позиции, в том числе 37 видов оружия и 11 типов боеприпасов. Числа в первом столбце являются индексами в сохранении.

| № | Ключ | В игре | Модель FBX |
|---:|---|---|---|
| 0 | kit | Аптечка | Item_LargeMedkit |
| 1 | cell | Батарея | Item_Battery |
| 2 | bandage | Бинт | Item_Bandage |
| 3 | serum | Сыворотка | Item_Serum |
| 4 | adrenaline | Адреналин | Item_MedicalSyringe |
| 5 | food | Рацион | Item_FoodCan |
| 6 | scrap | Детали | Item_Scrap |
| 7 | sample | Образец | Item_Sample |
| 8 | soul | Душа | Item_Soul |
| 9 | glue | Молекулярный клей | Item_Glue |
| 10 | cap | Кепка SCP-268 | Item_Cap268 |
| 11 | multitool | Мультитул | Item_Multitool |
| 12 | flashlight | Полевой фонарь | Item_Flashlight |
| 13 | stone | Камень | Item_Stone |
| 14 | stick | Палка | Item_Stick |
| 15 | hatchet | Каменный топор | Item_Hatchet |
| 16 | wood | Древесина | Item_Wood |
| 17 | workbench1 | Верстак I уровня | Item_Workbench |
| 18 | ammo_light | Лёгкие патроны | Item_Ammo_9mm |
| 19 | ammo_heavy | Тяжёлые патроны | Item_Ammo_Heavy |
| 20 | ammo_shell | Картечь | Item_Ammo_12Gauge |
| 21 | ammo_carbine | Карабинный боезапас | Item_Ammo_556 |
| 22 | ammo_precision | Точный боезапас | Item_Ammo_Precision |
| 23 | ammo_arrow | Стрелы | Item_Ammo_Arrows |
| 24 | ammo_nail | Гвозди | Item_Ammo_Nails |
| 25 | ammo_harpoon | Гарпуны | Item_Ammo_Harpoons |
| 26 | ammo_dart | Дротики | Item_Ammo_Darts |
| 27 | ammo_charge | Тяжёлые заряды | Item_Ammo_Charge |
| 28 | ammo_fuel | Топливные ячейки | Item_Ammo_Fuel |
| 29 | pistol_scrap | Шомпол · самопал | Item_PistolScrap |
| 30 | pistol_service | Дозор · служебный | Item_PistolService |
| 31 | pistol_precision | Осколок · полуавтомат | Item_PistolPrecision |
| 32 | pistol_burst | Вспышка · серийный | Item_PistolBurst |
| 33 | revolver_field | Круг · полевой | Item_RevolverField |
| 34 | revolver_power | Кремень · усиленный | Item_RevolverPower |
| 35 | revolver_heavy | Обвал · тяжёлый | Item_RevolverHeavy |
| 36 | smg_salvage | Шлак · кустарный ПП | Item_SmgSalvage |
| 37 | smg_compact | Клёпка · компактный ПП | Item_SmgCompact |
| 38 | smg_classic | Сменщик · классический ПП | Item_SmgClassic |
| 39 | smg_modern | Тень · служебный ПП | Item_SmgModern |
| 40 | shotgun_pipe | Труба · кустарный | Item_ShotgunPipe |
| 41 | shotgun_double | Клещи · двустволка | Item_ShotgunDouble |
| 42 | shotgun_pump | Затвор · помповый | Item_ShotgunPump |
| 43 | shotgun_tactical | Караул · тактический | Item_ShotgunTactical |
| 44 | shotgun_assault | Вьюга · автоматика | Item_ShotgunAssault |
| 45 | rifle_semi | Просека · полуавтомат | Item_RifleSemi |
| 46 | rifle_surplus | Вахта · карабин | Item_RifleSurplus |
| 47 | rifle_marksman | Веха · дальняя | Item_RifleMarksman |
| 48 | rifle_salvage | Пласт · штурмовая | Item_RifleSalvage |
| 49 | rifle_issued | Контур · штурмовая | Item_RifleIssued |
| 50 | sniper_field | Даль · дозорная | Item_SniperField |
| 51 | sniper_heavy | Камертон · тяжёлая | Item_SniperHeavy |
| 52 | mg_salvage | Зола · пулемёт | Item_MgSalvage |
| 53 | mg_heavy | Гранит · пулемёт | Item_MgHeavy |
| 54 | mg_rotor | Метель · роторный | Item_MgRotor |
| 55 | bow_hunt | Лещина · охотничий лук | Item_BowHunt |
| 56 | bow_compound | Сучок · блочный лук | Item_BowCompound |
| 57 | crossbow_field | Упор · арбалет | Item_CrossbowField |
| 58 | crossbow_mini | Щепка · мини-арбалет | Item_CrossbowMini |
| 59 | nail_driver | Гвоздь · гвоздомёт | Item_NailDriver |
| 60 | harpoon_line | Якорь · гарпун | Item_HarpoonLine |
| 61 | blowpipe_reed | Камыш · духовая трубка | Item_BlowpipeReed |
| 62 | launcher_thumper | Колокол · тяжёлая установка | Item_LauncherThumper |
| 63 | launcher_rocket | Заря · тяжёлая установка | Item_LauncherRocket |
| 64 | launcher_guided | Звезда · сигнальная установка | Item_LauncherGuided |
| 65 | fire_projector | Горн · огнемёт | Item_FireProjector |
| 66 | leather | Кожа | Item_Leather |
| 67 | bone | Кость | Item_Bone |
| 68 | raw_meat | Сырое мясо | Item_RawMeat |
| 69 | cooked_meat | Жареное мясо | Item_CookedMeat |
| 70 | trophy_head | Трофейная голова | Item_TrophyHead |
| 71 | berries | Ягоды | Item_Berries |
| 72 | bone_knife | Костяной нож | Item_BoneKnife |
| 73 | stove | Полевая печка | Item_Stove |
| 74 | backpack | Простой рюкзак | Item_Backpack |
| 75 | stone_knife | Каменный нож | Item_StoneKnife |
| 76 | campfire | Костёр | Item_Campfire |
| 77 | roast | Мясо на углях | Item_Roast |
| 78 | field_mask | Полевая маска | Item_FieldMask |
| 79 | respirator | Усиленный респиратор | Item_Respirator |
| 80 | glass_flask | Стеклянная колба | Item_GlassFlask |
| 81 | scp714 | SCP-714 · Нефритовое кольцо | Item_SCP714 |

## Другие представления и дополнения

Пометка «доп.» означает, что отдельного игрового объекта или идентификатора на момент аудита не было. Стационарные машины, существа, здания и транспорт не являются переносимыми предметами.

| Предмет | Исходная привязка | Модель FBX |
|---|---|---|
| Панацея | SCPInteractive/500 | Item_SCP500 |
| Открытая банка панацеи | SCPInteractive/500_BottleOpen | Item_SCP500_Open |
| Флакон лекарства | SCPInteractive/500_Medicine | Item_SCP500_Medicine |
| Капсула | SCPInteractive/500_Pill | Item_SCP500_Pill |
| Стальная канистра 20 л | FreightTerminalMonument | Item_FuelJerrycan |
| Стеклянный предохранитель | ReclamationMonument, StorageDepotMonument | Item_ElectricFuse |
| Зелёная карта | ReclamationMonument | Item_Keycard_Green |
| Синяя карта | StorageDepotMonument | Item_Keycard_Blue |
| Допуск 01 | ExpandedScpComplex, LCZ | Item_Keycard_SCP1 |
| Допуск 02 | ExpandedScpComplex, HCZ | Item_Keycard_SCP2 |
| Застрявшая стрела | RecoverableArrows | Item_Arrow |
| Арбалетный болт | RecoverableArrows | Item_Bolt |
| Чертёж верстака | HotbarView | Item_WorkbenchPlan |
| Чертёж печки | HotbarView | Item_StovePlan |
| Фарфоровая маска | SCPInteractive/035, 035_Wearable | Item_SCP035 |
| Стереоочки | SCPInteractive/178 | Item_SCP178 |
| Противогаз | SCPInteractive/1499 | Item_SCP1499 |
| Ручной колокольчик | SCPInteractive/662 | Item_SCP662 |
| Коробка с пиццей | SCPInteractive/458 | Item_SCP458 |
| Кусок пиццы | SCPInteractive/458_Slice | Item_SCP458_Slice |
| Кристалл | SCPInteractive/409 | Item_SCP409 |
| Поражённый кристалл | SCPInteractive/409_Colored | Item_SCP409_Colored |
| Лист пергамента | SCPInteractive/012 | Item_SCP012 |
| Противорадиационные таблетки | доп. | Item_RadPills |
| Самодельная бутыль топлива | доп. | Item_LowGradeFuel |
| Металлическая руда | доп. | Item_MetalOre |
| Фрагменты металла | доп. | Item_MetalFragments |
| Слиток МВК | доп. | Item_HQM |
| Шестерни | доп. | Item_Gears |
| Пружина | доп. | Item_Spring |
| Труба | доп. | Item_Pipe |
| Плата с микросхемами | доп. | Item_CircuitBoard |
| Строительная киянка | доп. | Item_BuildingHammer |
| Кирка | доп. | Item_Pickaxe |
| Красная карта | доп. | Item_Keycard_Red |
| Допуск 03 | доп. | Item_Keycard_SCP3 |
| Допуск 04 | доп. | Item_Keycard_SCP4 |
| Допуск 05 | доп. | Item_Keycard_SCP5 |
| Кодовый замок | доп. | Item_CodeLock |
| Вода | доп. | Item_WaterBottle |
