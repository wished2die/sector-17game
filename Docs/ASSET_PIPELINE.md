# Sector 17 — проверочный пайплайн Blender → Unity

## Установленные инструменты (Windows)

- Blender 4.5.18 LTS, официальный Windows x64 ZIP, SHA-256 `a30713554b8fe83e92114d7792a75cbc5204333b6edd886852c82195572a6c34`.
- Unity 6000.0.85f2, HDRP 17.0.4.
- Каталог [awesome-3d-skills](https://github.com/zhuyansen/awesome-3d-skills), проверен `data/skills.json`; метка SAFE является оценкой каталога, не гарантией безопасности произвольного кода.
- Глобальные Codex skills: `blender-modeler`, `asset-optimization`, `export-pipeline` ([Arjun](https://github.com/arjun988/blender-skills)); `blender-image-to-3d` ([Majid](https://github.com/majidmanzarpour/blender-game-skills)); `unity-pipeline` ([Unity](https://github.com/Unity-Technologies/skills)); `unity-mcp-orchestrator` ([Coplay](https://github.com/CoplayDev/unity-mcp)).
- [Blender MCP](https://github.com/ahujasid/mcp-for-blender) 2.7.0 (14 инструментов) и [Unity MCP](https://github.com/CoplayDev/unity-mcp) 10.3.0 (проверено 48 инструментов при подключённом Editor). Unity UPM закреплён на публичном коммите `aa5fc638d623f56178d50329d9ad8c541a57fe66`.
- Только локальные подключения: Blender 127.0.0.1:9876, Unity HTTP 127.0.0.1:8080/mcp. Не открывать порты наружу. Телеметрия отключена; глобальные конфиги и файлы доступа не входят в репозиторий.

## Тестовый ассет

Оригинальный ящик с припасами, 1848 треугольников, габариты 1.15 × 0.72 × 0.62 м (Blender XYZ), 6 PBR-слотов. Применённые трансформации, нижний центральный pivot, UV и нормали. Не является новой игровой локацией или предметом: это проверочный готовый префаб для последующей интеграции.

- `ArtSource/AssetPipeline/Sector17SupplyCrate.blend` — исходная модель, метрические единицы.
- `Assets/Models/Sector17SupplyCrate.fbx` — экспорт меша без студийного света/камеры.
- `Assets/Materials/Sector17SupplyCrate/` — материалы HDRP/Lit и студийные ресурсы.
- `Assets/Prefabs/Sector17SupplyCrate.prefab` — префаб с BoxCollider и Rigidbody; размеры Unity XYZ 1.15 × 0.62 × 0.72 м, позиция в QA-сцене (0,0,0).
- `Assets/Scenes/AssetPipelineQA.unity` — отдельная проверочная сцена внутри того же проекта, не входит в основной игровой билд. Сцена Expedition сохранена без изменений.
- `ArtSource/AssetPipeline/Sector17SupplyCrate-Blender.png`, `Sector17SupplyCrate-Unity-Final.png`, `Sector17SupplyCrate-UnitySceneView-Final.png` — кадры для проверки до/после импорта.

## Пикап RustCar

Для заезда откройте `Assets/Scenes/RustCarQA.unity` и нажмите Play. Камера закреплена на машине только в этой сцене. Основная сцена Expedition не менялась.

Для отдельной Windows-сборки из корня проекта выполните `./Tools/Build-RustCarQA.ps1 -UnityEditor 'путь к Unity.exe'`. Скрипт создаёт копию полигона в `Build/.rustcar-*`, сохраняя настройки HDRP и исключая неиспользуемые ресурсы экспедиции. Готовый запуск находится в `Build/Latest/RustCar/RustCar.exe`. При повторной сборке предыдущая версия переходит в `Build/Archive`. Временные копии проекта можно удалить после завершения Unity.

- Удерживайте W для движения вперёд и S для торможения с последующим задним ходом. A и D управляют рулём, пробел блокирует заднюю ось. F переключает фары, R при малой скорости приподнимает и толкает машину или возвращает её на колёса.
- Для повторного импорта из `ArtSource/AssetPipeline/RustCar.blend` выделите только RustCar_Root и восемь его дочерних мешей. Экспортируйте в `Assets/Models/RustCar.fbx` с FBX All, единичным масштабом, Apply Transform, -Z Forward, Y Up, без анимации. Имена материалов MAT_RC_ связывают FBX с внешними HDRP/Lit в `Assets/Materials/RustCar`. Повторение UV для фактуры металла намеренное.
- Геометрия содержит 43 676 треугольников. Размер с зеркалами составляет 4,20 × 1,99 × 1,65 м. В Unity нос направлен по +Z, верх по +Y. Центры передних колёс находятся в (±0,815, −0,38, 1,31), задних в (±0,815, −0,38, −1,32). Радиус по вершинам протектора равен 0,40 м.
- В `Assets/Prefabs/RustCar.prefab` подключены четыре WheelCollider, четыре BoxCollider и `Assets/Scripts/RustCarController.cs`. Масса 1450 кг, центр масс (0, −0,45, 0,1), ход подвески 0,28 м, пружина 38 000 Н/м, демпфер 4800 Н·с/м, целевое положение 0,5. Жёсткость сцепления по двум направлениям равна 1,6 спереди и 1,35 сзади.
- Для теней с трассировкой нужны DX12, совместимая видеокарта, Ray Tracing и Screen Space Shadows в активном профиле HDRP и на камере. Обе фары настроены на 38 500 кд, 45 м, 55°, #FFE2B0. Проверочные кадры находятся в `ArtSource/AssetPipeline/RustCar-*.png`.
- Контрольный заезд в Play Mode на ровной дороге с шагом 0,02 с дал 79,8 км/ч на пятой и 20,9 км/ч задним ходом. Повторите разгон, резкий поворот, торможение до включения заднего хода, ручник и переворот с крыши после изменения положения колёс или центра масс.

## Повторное выполнение

1. Открыть Blender и запустить локальный Blender MCP из панели N (интеграции внешних платных сервисов не включать). Проверить `get_scene_info` и проектные единицы. В Codex использовать установленные навыки моделирования/экспорта.
2. Создать оригинальный меш, применить rotation/scale, проверить нормали, UV, треугольники и нижнюю точку. Сохранить `.blend` в `ArtSource`; экспортировать только меш в `Assets/Models`.
3. Открыть точный проект Unity; при необходимости запустить локальный сервер в окне MCP For Unity, выполнить `project/info`, `refresh_unity` и проверить состояние Editor. Импортировать FBX, назначить HDRP материалы, добавить подходящий коллайдер, проверить pivot и сохранить prefab. Не менять игровую сцену ради проверки; использовать QA-сцену.
4. Проверить рендер в Editor, сравнить габариты и материалы. Перед релизом закрыть/освободить Editor для обычной сборки `Build/Latest`; не включать глобальный Codex config, локальные инструменты или пользовательские данные в GitHub.
