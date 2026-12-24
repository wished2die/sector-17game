# Sector 17 — активы, скрипты, запуск после ночной работы

## Где искать содержание

| Система | Реальные файлы и префабы |
|---|---|
| Машина | `Assets/Models/RustCar.fbx`, `Assets/Prefabs/RustCar.prefab`, `Assets/Resources/Sector17/RustCar.prefab`, `Assets/Scripts/RustCarController.cs`, `RustCarAudio.cs`, `RustCarVFX.cs`, `Assets/Scenes/RustCarQA.unity` |
| Окружение | `Assets/Scenes/RustEnvironmentQA.unity`, `Assets/Models/Environment/`, `Assets/Textures/Environment/`, `Assets/Resources/Sector17/RustCampfire.prefab`, `Assets/Sector17/Runtime/RustEnvironmentRange.cs` |
| Постройки | `Assets/Prefabs/Buildings_Rust/rt_raidbase_2floor.prefab`, `rt_warehouse_tower.prefab`, `rt_wood_shack.prefab`, `rt_roadside_checkpoint.prefab`, `ArtSource/ArchitectureRust/` |
| Открытый мир | `Assets/Scenes/Expedition.unity`, `DirectionalStreaming.cs`, `FocusDetailField.cs`, `FocusDetailArt.cs`, `FocusDetailDrawLoop.cs`, `PhotoFieldHDRP.cs`, `Assets/Resources/Sector17/SurveyWindLit.shader`, `Assets/Sector17/Shaders/PortLit/SurveyWindLitData.hlsl` |
| Свет и CCTV | `Assets/Sector17/Runtime/HdrpWorldLighting.cs`, `ContactLighting.cs`, `ExpeditionUI.cs` |
| SCP | `Assets/Prefabs/SCP/` (10 импортированных моделей), `Assets/Prefabs/SCPInteractive/`, `Assets/Resources/Sector17/SCPInteractive/` (22 статических prefab + helper), `SCPVisualRegistry.cs`, `SCPRegistryManager.cs`, `ScpInteractiveA.cs`, `ScpInteractiveB.cs`, `ScpStage5Behavior.cs`, `ScpShadowBehavior.cs` |
| Игрок | `Assets/Prefabs/Player/RustPlayer.prefab`, `Assets/Sector17/Runtime/RustPlayerController.cs`, `RustPlayerFootIK.cs`, `PlayerSkillsSystem.cs`, `VehicleEnterExit.cs`, `RustHUDController.cs`, `CompactExpeditionHUD.cs` |
| Аудио | `Assets/Audio/Car/`, `Assets/Audio/Environment/`, `Assets/Audio/Rust_Full/`, `Assets/Audio/SCP/`, `RustFullAudioBank.cs`, `RustFullAudioRuntime.cs`, `RustPlayerAudioBank.cs`, `RustVfxBank.cs` |

Имена runtime-скриптов без полного пути в таблице относятся к `Assets/Sector17/Runtime/`, кроме `RustCar*.cs` (они в `Assets/Scripts/`). Точные Blender-исходники и редактируемые .blend хранятся в `ArtSource/AssetPipeline/` и `ArtSource/ArchitectureRust/`. Не заменяйте ими рабочую сцену Expedition без проверки ссылок, коллизий и квестов.

## Файлы окружения из реальных источников

10 семейств (`Assets/Models/Environment/`): `barrel_03`, `concrete_road_barrier`, `corrugated_sheet_barricade_fence`, `dead_tree_trunk`, `metal_jerrycan`, `norway_spruce`, `old_military_crate`, `rock_moss_set_01`, `scots_pine`, `stone_fire_pit`. Три исходных 2K набора террейна и шесть новых 2K архитектурных PBR наборов, источники/лицензии в CREDITS и манифестах. Terrain 300×300 м и 372 деревьев с LOD/коллайдерами, 52 объекта у дороги и 17 луж, NavMesh и лагерь. Это отдельный полигон, а не удаление старой мировой карты. Архитектурный аудит: `Docs/OVERNIGHT_BUILDING_INTEGRATION_AUDIT.md`.

## Лицензии и происхождение

- Общая атрибуция: `CREDITS.md`. Проверенные материалы и звуки с фактическими ссылками, авторами и SHA-256; не использовались игровые ripped ассеты Rust и новые синтезированные звуки.
- Архитектура: `ArtSource/ArchitectureRust/Textures/CREDITS.md`; 6 исходных фото-материалов Poly Haven CC0, 18 2K maps.
- Интерактивные SCP: `Assets/Models/SCPProps/ASSETS_CREDITS.txt`, `Docs/SCP_INTERACTIVE_A_IMPORT055.json`, `Docs/SCP_INTERACTIVE_Additional_IMPORT056.json`, `Docs/SCP_INTERACTIVE_662Helper_IMPORT056.json`, `Docs/SCP_INTERACTIVE_662Bell_IMPORT056.json`. CC0 модели-аналоги, MIT Microsoft Rocketbox helper и CC0 actual bell.
- Модели SCP: `Assets/Models/SCP/manifest.json`, `manifest-stage5.json`, `manifest-shadows.json`, подкаталоги SCP, отдельные лицензии Blender `ArtSource/AssetPipeline/SCP/`. Фанатский SCP лор CC BY-SA 3.0 с атрибуциями; визуалы source-derived, не официальные игровые модели.
- Звук: `Assets/Audio/CREDITS.txt`, `Assets/Audio/Rust_Full/CREDITS.md`, `RecordingManifest.json`, `SourceManifest.json`, `Assets/Audio/SCP/CREDITS-SOUNDS.md`, `CREDITS-STAGE5-SOUNDS.md`. В прежнем проекте с 0.06 уже присутствует локально разрешённый пользователем радиотрек DINASTIYA.mp3; ночная работа не скачивала, не пересоздавала и не добавляла новую музыкальную запись.

## Запуск и управление

Рабочий билд: `Build/Latest/Sector17.exe`, отдельный запуск DX12 `Sector17-DX12.exe`; fallback `Sector17-DX11.cmd`. Установщик `Build/Latest/Sector17-Setup.exe`, ZIP `Sector17-Windows-x64.zip`. VPS не обновлялся.

- Основной мир: F взаимодействие, E фонарик, T чат, V голос (PTT или голосовая активация в настройках), Y перекат, Tab инвентарь, Escape закрыть меню, F1 консоль. Действующие настройки биндов сохраняются. Компактный HUD: настройки качества/дальности → интерфейс HUD. Классический HUD по умолчанию. Существующие навыки I сканер, R/Alt+R рывок и H импульс показаны с реальными кулдаунами и ремапами.
- Консоль: `mobs`, `spawn <scp> [количество]`, Tab автодополнение; тестовые акторы имеют ограничения и не меняют чужой сетевой сейв. `creative on` и `rt`/`tp rt_<id>` в допустимых режимах; `time` для смены игрового времени. `streamdebug on|status|off`, F3 FPS.
- Отдельный полигон: `Sector17-RustEnvironment-DX12.cmd`. Полноценный Rust-персонаж: `Sector17-RustPlayer-DX12.cmd` (вариант `--dx11`). В этом режиме действуют отдельно E взаимодействует, L фонарь, Q рывок, V сканер, X лечение, C камера машины. Это не переопределяет основной голосовой чат и инвентарь.
- Unity Play Mode: открывать `Assets/Scenes/RustEnvironmentQA.unity` для лесного полигона; основная `Expedition.unity` для игры. В `Assets/Scenes/RustCarQA.unity` отдельный тестовый автомобиль. HDRP/LOD/Quality и сборочная памятка: `Docs/OVERNIGHT_EDITOR_CHECKLIST.md`.

## Чего не следует считать готовым

Не выполнена буквальная полная замена каждой из существующих процедурных построек; сохранены рабочие проёмы, триггеры и коллизии. Не все 48 SCP IDs/69 профилей имеют новые реалистичные модели. Отдельный Rust-полигон имеет голод/жажду, основной Expedition сохраняет свои реальные RPG ресурсы. Неозвученные декоративные механизмы без существующей игровой логики не притворяются работающими. Плотность микродеталей в фокусе повышена, но 10× стабильный FPS на любом ПК не гарантирован и не измерен как универсальный показатель. Реальный удалённый мультиплеер и физический микрофон не проверялись в ночных loopback тестах.
