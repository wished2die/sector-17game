# Автопарк «Сектора 17»

[Сцена Unity](Scene.png) · [Ночная камера Game](Game.png) · [Панорама](Lineup.png) · [Броневик и цистерна с DXR](Night.png) · [Исходная сцена Blender](../../ArtSource/AssetPipeline/FleetWorkshop.blend)

## Крупные кадры Unity HDRP · 0.65

Съёмка во временной сцене с одним префабом на кадр. Для салона используется отдельная подсветка. Шкалы на панелях статические, текущая скорость отображается в игровом интерфейсе. Карты краски, загрязнений стекла, резины и металлических поверхностей имеют размер 2048 × 2048. На дисках смоделированы ступицы, обода и крепёж. Канавки и грунтозацепы сделаны геометрией.

| Машина | Кузов 2880 × 1800 | Салон 1920 × 1200 |
|---|---|---|
| Багги | [![Внешний вид](Discord/Rust_Buggy_2Mod.jpg)](Closeups/Rust_Buggy_2Mod.png) | [![Салон](Closeups/Rust_Buggy_2Mod_Cockpit.png)](Closeups/Rust_Buggy_2Mod_Cockpit.png) |
| Пикап | [![Внешний вид](Discord/Rust_Pickup_3Mod.jpg)](Closeups/Rust_Pickup_3Mod.png) | [![Салон](Closeups/Rust_Pickup_3Mod_Cockpit.png)](Closeups/Rust_Pickup_3Mod_Cockpit.png) |
| Седан | [![Внешний вид](Discord/Rust_Sedan_Scrap.jpg)](Closeups/Rust_Sedan_Scrap.png) | [![Салон](Closeups/Rust_Sedan_Scrap_Cockpit.png)](Closeups/Rust_Sedan_Scrap_Cockpit.png) |
| Броневик | [![Внешний вид](Discord/Rust_Armored_RaidCar.jpg)](Closeups/Rust_Armored_RaidCar.png) | [![Салон](Closeups/Rust_Armored_RaidCar_Cockpit.png)](Closeups/Rust_Armored_RaidCar_Cockpit.png) |
| Цистерна 6×6 | [![Внешний вид](Discord/Rust_HeavyTruck_6x6.jpg)](Closeups/Rust_HeavyTruck_6x6.png) | [![Салон](Closeups/Rust_HeavyTruck_6x6_Cockpit.png)](Closeups/Rust_HeavyTruck_6x6_Cockpit.png) |
| Кемпер | [![Внешний вид](Discord/Rust_Camper_Van.jpg)](Closeups/Rust_Camper_Van.png) | [![Салон](Closeups/Rust_Camper_Van_Cockpit.png)](Closeups/Rust_Camper_Van_Cockpit.png) |
| Перехватчик | [![Внешний вид](Discord/Rust_Muscle_Interceptor.jpg)](Closeups/Rust_Muscle_Interceptor.png) | [![Салон](Closeups/Rust_Muscle_Interceptor_Cockpit.png)](Closeups/Rust_Muscle_Interceptor_Cockpit.png) |

## Управление

В Expedition на улице нажмите **F6** для выбора модели и **F7** для вызова. Сначала проверяются свободные места впереди. Если подходящей площадки нет, поиск продолжается сбоку и сзади. Вызванные машины временные, общий предел команды и менеджера равен четырём. Команда `despawn cars` убирает вызванный транспорт. Стоянки четырёх постоянных машин создаются при генерации карты. После поездки координаты постоянной машины записываются при сохранении мира.

* **Expedition** — F у двери для посадки, за рулём F или E для фар, G для выхода после остановки.
* **Полигон RustPlayer** — E для посадки и выхода, F или L для фар. Камера переключается клавишей C.
* **Общее управление** — WASD, S сначала тормозит, затем включает задний ход. Пробел блокирует задние колёса. R возвращает машину на колёса.
* **Инспектор** — во время игры выберите VehicleSpawnerManager, установите Selected от 0 до 6 и вызовите Spawn selected vehicle in Play Mode из меню компонента. [Реестр](../../Assets/Resources/Sector17/VehicleSpawnerManager.prefab) связан с семью префабами.

## Модели и настройка шасси

Ссылки ведут к префабам. [FBX](../../Assets/Models/Vehicles) носят те же имена. В Unity одна единица соответствует метру, локальная ось +Z направлена вперёд. Колёса идут парами слева направо от передней оси к задней. Предел скорости задан в инспекторе. Последняя колонка показывает максимальную скорость в короткой проверке старта за 71 шаг физики под газом, около 1,42 с.

| Модель | Треугольники | кг | Н·м | Привод | Ступени | Предел, км/ч | Старт, км/ч |
|---|---:|---:|---:|---|---:|---:|---:|
| [Rust_Buggy_2Mod](../../Assets/Prefabs/Vehicles/Rust_Buggy_2Mod.prefab) | 58 912 | 1 100 | 315 | 4×4 | 6 | 156 | 32,3 |
| [Rust_Pickup_3Mod](../../Assets/Prefabs/Vehicles/Rust_Pickup_3Mod.prefab) | 78 944 | 1 960 | 435 | 4×4 | 5 | 116 | 26,2 |
| [Rust_Sedan_Scrap](../../Assets/Prefabs/Vehicles/Rust_Sedan_Scrap.prefab) | 78 338 | 1 460 | 241 | передний | 5 | 128 | 14,2 |
| [Rust_Armored_RaidCar](../../Assets/Prefabs/Vehicles/Rust_Armored_RaidCar.prefab) | 77 846 | 3 640 | 465 | 4×4 | 5 | 78 | 11,7 |
| [Rust_HeavyTruck_6x6](../../Assets/Prefabs/Vehicles/Rust_HeavyTruck_6x6.prefab) | 79 894 | 4 200 | 735 | 6×6 | 6 | 87 | 15,5 |
| [Rust_Camper_Van](../../Assets/Prefabs/Vehicles/Rust_Camper_Van.prefab) | 77 888 | 2 690 | 394 | 4×4 | 5 | 102 | 19,6 |
| [Rust_Muscle_Interceptor](../../Assets/Prefabs/Vehicles/Rust_Muscle_Interceptor.prefab) | 78 802 | 1 690 | 629 | задний | 6 | 148 | 19,8 |

| Шасси | Радиус, м | Ход, м | Пружина, Н/м | Демпфер, Н·с/м | Стабилизатор | Сцепление перед / зад | Множитель высоты звука |
|---|---:|---:|---:|---:|---:|---|---:|
| Багги | 0,460 | 0,32 | 28 800 | 3 500 | 7 300 | 1,53 / 1,36 | 1,24 |
| Пикап | 0,455 | 0,29 | 46 500 | 5 300 | 12 400 | 1,42 / 1,45 | 0,96 |
| Седан | 0,352 | 0,19 | 42 500 | 4 370 | 9 900 | 1,29 / 1,33 | 1,09 |
| Броневик | 0,515 | 0,28 | 84 300 | 8 760 | 20 500 | 1,62 / 1,67 | 0,76 |
| Цистерна | 0,570 | 0,34 | 72 300 | 8 150 | 21 800 | 1,42 / 1,58 | 0,67 |
| Кемпер | 0,424 | 0,26 | 62 600 | 6 520 | 16 700 | 1,32 / 1,44 | 0,89 |
| Перехватчик | 0,374 | 0,16 | 57 300 | 5 580 | 13 900 | 1,37 / 0,91 | 1,16 |

Броневик компенсирует потерю продольной скорости при лобовом ударе на скорости выше 3 м/с по подвижным предметам массой до 35% от его массы. Стены и тяжёлые объекты останавливают автомобиль. Секции кузовов фиксированы в префабах. Звуки мотора используют записи холостого хода и разгона из RustRecordedAudioBank проекта с разной высотой и реакцией на обороты.

## Проверки

* Blender 4.5.18 проверил семь моделей после модификаторов. Ноль неманифолдных рёбер, нулевое смещение центра габаритов колёс и руля при округлении до 0,001 мм. В таблице приведены числа после импорта в Unity. У седана Blender насчитал 78 340 треугольников, Unity показывает на два меньше. Для приборов и табличек выделены отдельные участки UV-атласа. Остальные материалы используют повторяемые UV с проекцией по нормали.
* Unity 6000.0.85f2, HDRP 17.0.4. Проверка семи машин на полигоне охватила контакт всех колёс, разгон, торможение, стоп-сигналы, фары, команду возврата, выход, видимость панели скорости, назначение 3D-аудиоклипа и поддерживаемые шейдеры. При тесте возврата команда подавалась на остановленной машине.
* В Expedition для карты 874321 подтверждены четыре стоянки. Координаты X/Z для пикапа (22,46 / 2,79), багги (−18 / 14), броневика (−821,52 / −1050,30) и цистерны (28,38 / −4,38). Для всех семи проверены вызов, выбор двери лучом, посадка и выход. На других картах поиск зависит от рельефа и застройки.
* Камера ночной сцены использует Direct3D 12, RTX 4090, HDRP Balanced. В момент захвата кадра у камеры активны RayTracing и отражения с режимом RayTracing, разрешены отражения прозрачных объектов. Розовых поверхностей на контрольных кадрах нет.
* Меню Unity **Tools → Sector 17 → Fleet** содержит Lineup, Night, Capture, Test drives и Test expedition. Команда Vehicle portraits сохраняет крупные снимки и JPEG для Discord, Photo proofs создаёт уменьшенные кадры в Logs/Proofs. Для Test drives откройте [FleetQA](../../Assets/Scenes/FleetQA.unity). [FleetNightQA](../../Assets/Scenes/FleetNightQA.unity) показывает фары в режиме редактирования. Меню Lineup и Night пересоздают соответствующую контрольную сцену.

## Ресурсы и повторная сборка

В [Tools/Fleet](../../Tools/Fleet) находятся сценарии подготовки ресурсов. Запускайте их из корня Sector17-Unity. Python 3.12 и curl.exe нужны для download.py, NumPy, Pillow и установленный Consolas Bold для pack.py. Скрипт проверяет контрольные суммы из API источника. model.py запускается в фоновом Blender с заводскими настройками. workshop.py собирает сцену Blender, validate_meshes.py проверяет открытый файл в фоновом режиме. После импорта в Unity команда Rebuild prefabs заново создаёт префабы и их материалы. Правки полей префабов следует заранее перенести в FleetBuilder.cs.

[Условия CC0 Poly Haven](https://polyhaven.com/license) распространяются на исходные модели и сканы. Текстуры взяты из [Rusty Painted Metal](https://polyhaven.com/a/rusty_painted_metal), [Green Metal Rust](https://polyhaven.com/a/green_metal_rust), [Rusty Metal 04](https://polyhaven.com/a/rusty_metal_04), [Rubber Tiles](https://polyhaven.com/a/rubber_tiles) и [Denim Fabric](https://polyhaven.com/a/denim_fabric). Для стекла собраны собственные карты прозрачности, загрязнений и гладкости. Маски HDRP используют каналы R для металличности, G для AO, B для детализации, A для гладкости.

В пикапе использована [канистра](https://polyhaven.com/a/metal_jerrycan_green). В [Raw](../../Assets/Models/Vehicles/Raw) также сохранены [шина](https://polyhaven.com/a/old_tyre), [диск](https://polyhaven.com/a/rusted_wheel_rim_01), [бочка](https://polyhaven.com/a/Barrel_01) и [инструментальный ящик](https://polyhaven.com/a/metal_toolbox). Ходовые колёса построены в Blender специально под размеры шасси.
