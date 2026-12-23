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

## Повторное выполнение

1. Открыть Blender и запустить локальный Blender MCP из панели N (интеграции внешних платных сервисов не включать). Проверить `get_scene_info` и проектные единицы. В Codex использовать установленные навыки моделирования/экспорта.
2. Создать оригинальный меш, применить rotation/scale, проверить нормали, UV, треугольники и нижнюю точку. Сохранить `.blend` в `ArtSource`; экспортировать только меш в `Assets/Models`.
3. Открыть точный проект Unity; при необходимости запустить локальный сервер в окне MCP For Unity, выполнить `project/info`, `refresh_unity` и проверить состояние Editor. Импортировать FBX, назначить HDRP материалы, добавить подходящий коллайдер, проверить pivot и сохранить prefab. Не менять игровую сцену ради проверки; использовать QA-сцену.
4. Проверить рендер в Editor, сравнить габариты и материалы. Перед релизом закрыть/освободить Editor для обычной сборки `Build/Latest`; не включать глобальный Codex config, локальные инструменты или пользовательские данные в GitHub.
