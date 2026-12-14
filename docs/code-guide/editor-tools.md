# Editor: инструменты редактора, сборка, импорт

[← К оглавлению](README.md)

Папка `Assets/Game/Scripts/Editor/` — 60 файлов, ~19,5 тыс. строк (треть всего кода). Всё компилируется в сборку **`Assembly-CSharp-Editor`** (особая папка `Editor`, своих `.asmdef` нет) и в игру не попадает. Почти все инструменты — статические классы с `[MenuItem("Tools/BeerAndDragon/...")]`: они **процедурно строят сцены, префабы, материалы и ассеты** — в проекте уровни не «рисуются руками», а собираются кодом. Поэтому файлы уровней здесь большие (`Level2Tool` — 2260 строк, `Level3Tool` — 1324).

Общие свойства инструментов:

- работают в **открытой сцене** (`EditorSceneManager`), отмечают её изменённой, а не сохраняют молча;
- повторный запуск безопасен: группа объектов (`"Forest Walls"`, `"Furry Zones"`, `"Sky Moon"`…) находится по имени и пересоздаётся;
- создают ассеты в `Assets/Game/Assets/...`, `Assets/Game/Prefabs/...`, `Resources/...`;
- имена объектов, которые они создают, иногда — **контракт с рантайм-кодом** (например, `RoofWreck` ломает объекты по именам из `Level3Tower`; `Lvl2Daylight` ищет ночные огни по именам).

Тесты, проверяющие логику инструментов без окна, — `ForestLayoutTests`, `TerrainPaintTests`, `TreeScatterTests`, `Level2Tests` и др. ([tests.md](tests.md)).

## Карта: какой инструмент что строит

```mermaid
graph LR
  subgraph "Игрок и оружие"
    WeaponSetupTool --> GeneratedAssets
    KnightSetupTool
    PlayerToSceneTool
    ItemUseSetupTool
    WhiskeySetupTool
    SkateSetupTool
    SkateSoundsSetupTool
    ItemCatalogTool
    ArtUpgradeTool
  end
  subgraph "Сцены уровней"
    GroundSetupTool --> Lvl1
    ForestLayoutTool --> Lvl1
    ForestEdgeTool --> Lvl1
    ForestHazeTool --> Lvl1
    LevelExitTool --> Lvl1
    CorridorTool --> Lvl2_Corridor
    Level2Tool["Level2Tool (+Booth, Day, Park)"] --> Lvl2
    BoomboxLevelTool["BoomboxLevelTool (+Office, BossArena)"] --> Lvl2_Boombox
    Level3Tool["Level3Tool (+Castle, CastleDress)"] --> Lvl3
    Level3Bridge["Level3Tool: Bridge, BridgeScenery, Battery, CrowdBake"] --> Lvl3_Bridge
    Level3Tower["Level3Tool: Tower, TowerBoss"] --> Lvl3_Tower
    TutorialTool --> Tutorial
  end
  subgraph "Враги и НПС"
    SkeletonCreepBuilder
    FurrySetupTool
    NpcSetupTool
  end
  subgraph "Импорт (AssetPostprocessor)"
    EnemyModelImporter
    MixamoClipImporter
    MusicImportSettings
    PortraitTextureImporter
  end
  BuildTool --> BuildInfoGenerator
  BuildTool --> GameIconTool
  RetroLookSetupTool --> Renderers["PC_Renderer, Mobile_Renderer"]
```

---

## Сборка

### BuildTool.cs

Два класса.

**`BuildTool`** (статический) — сборка из меню и командной строки (так собирает CI, см. [tooling.md](tooling.md)):

| Метод / меню | Что делает |
|---|---|
| `BuildDevelopment` (`Tools/BeerAndDragon/Build/Development`) | `BuildOptions.Development \| AllowDebugging`: без оптимизаций, с `.pdb`, `DEVELOPMENT_BUILD`, `UNITY_ASSERTIONS` |
| `BuildRelease` (`.../Build/Release`) | `BuildOptions.None`: оптимизация, без `.pdb`, `Debug.Assert` вырезаны |
| `BuildAll` (`.../Build/Windows + Linux (Release)`) | Release в `build/Windows` и `build/Linux`, итог — `build/build_result.txt` (`ResultFile`), код выхода 0/1 |

Аргументы командной строки: `-buildOutput <папка>` (по умолчанию `build/dev` / `build/release`), `-buildTarget StandaloneWindows64|StandaloneLinux64` (по умолчанию Windows). `BuildTo(...)`: `GameIconTool.Apply()` → сцены из `EditorBuildSettings` (только включённые) → `BuildInfoGenerator.Write()` → `BuildPipeline.BuildPlayer` → лог `[Build] режим=... backend=... stripping=... version=...` и `[Build] результат=...`. Имя файла — `BeerAndDragon.exe` или `BeerAndDragon.x86_64`. `Fail(msg)` — `Debug.LogError("[Build] ...")`, в batch-режиме `EditorApplication.Exit(1)`, иначе `BuildFailedException`.

**`BuildInfoGenerator : IPreprocessBuildWithReport`** — пишет `Assets/Game/BuildInfo/Resources/build_info.json` (папка в `.gitignore`) с `commit` (7 символов SHA), `dirty`, `builtAt` (UTC). Источник SHA: `git rev-parse --short=7 HEAD`; без git — переменная `GITHUB_SHA`; иначе остаётся файл, заранее записанный шагом CI; иначе `"unknown"`. `dirty` — есть ли изменения в `git status --porcelain`, кроме самого `build_info.json`. Читает файл в игре `BuildInfo` ([diagnostics.md](diagnostics.md#buildinfocs)).

**Подводные камни.** При сборке через `BuildTool` `Write()` вызывается дважды (явно и как `IPreprocessBuildWithReport`) — безвредно. `dirty = true` почти всегда на машине разработчика с незакоммиченными файлами (в т. ч. чужими) — смотрите на это поле только в CI-сборках.

### GameIconTool.cs

`Apply()` ставит `Assets/Game/Assets/Icon/game_icon.png` (рисует `tools/sprites/game_icon.py`) иконкой по умолчанию в Player Settings. Меню `Tools/BeerAndDragon/Build/Apply Game Icon`; `BuildTool` зовёт сам.

### WeaponSoundsExport.cs

`Export()` — сохраняет синтезированные звуки дробовика (`WeaponSounds`) в WAV (`build/sounds`), из меню или `-executeMethod WeaponSoundsExport.Export`.

---

## Игрок, оружие, предметы

### WeaponSetupTool.cs

`Tools/BeerAndDragon/Setup Player` — собирает всё на игроке: `WeaponHolder` под камерой (дробовик + меч, `Weapon`, `Sword`, `WeaponSwitcher`, `WeaponSway`, `BulletHoles`), `Inventory`, `PlayerHealth`, `PlayerStatusEffects`, `GameHUD`. Генерирует иконки, предметы и префабы подбираемых штук через `GeneratedAssets`. Повторный запуск пересоздаёт `WeaponHolder` и HUD. `Spawn Test Stuff` — манекены, ящики, расходники, патроны, колючки перед игроком (для `SampleScene`). Связан с [weapons.md](weapons.md).

### GeneratedAssets.cs

Генерация ассетов для `WeaponSetupTool` в `Assets/Game/Assets/guns/Generated`: материалы, иконки, процедурные меши (меч, банка, ящик патронов), префабы декали пулевого отверстия, дульной вспышки, подбираемых предметов. Отсюда префаб декали, который пулит `BulletHoles`.

### KnightSetupTool.cs

`Setup Knight Model` — модель рыцаря вместо капсулы в `Player/Model` (её крутит `KnightMovement`), подгон роста, разворот, `KnightAnimator` и `ThirdPersonCamera` (V — вид от третьего лица).

### PlayerToSceneTool.cs

`Add Player To Scene` — дублирует игрока из `SampleScene` (рыцарь со всем, `CameraHold`, `GameHUD`, `EventSystem`) **одним дублированием** — ссылки между объектами сохраняются; ставит в центр Terrain. `SampleScene` не меняется. Так появился игрок на Lvl1 и других уровнях.

### ItemUseSetupTool.cs

`Setup Item Use Animations` — префабы «в руке» (сигарета, банка), материалы дыма и огонька, задержка применения, `ItemUser` на игроке ([items.md](items.md)).

### WhiskeySetupTool.cs

`Setup Whiskey` — бутылка из PS1 Bottles Asset Pack (ищет ту, где больше развёртки на этикетке), `Held_Whiskey`, `Pickup_Whiskey`, иконка, предмет `Whiskey.asset` (`ConsumableEffect.DamageBoost`: урон ×1,5 на 12 с).

### ItemCatalogTool.cs

`Refresh Item Catalog` — собирает все `ItemDefinition` проекта в `Resources/ItemCatalog` (по нему `SaveGame`/`InventorySnapshot` находят предметы по имени), туда же — префаб скейта (вызов на T). **Новый предмет без обновления каталога не восстановится из сохранения.**

### ArtUpgradeTool.cs

`Apply New Art` — пиксельные полоски HP/энергетика/спидометр из Pixel UI pack в `GameHUD`/`SkateHUD`, банка Red Bull из PS1 Cans, меч из Medieval Weapons, слой `Grind` (любой коллайдер на нём — перила для скейта), материал искр.

### SkateSetupTool.cs

Два класса: `SkateSetupTool` и `PendingSceneSetup`. `Setup Skateboard` — префаб скейта, `SkaterController` на игроке, доска и мини-скейтпарк рядом. `Place Level Pickups` — сигареты, энергетики, патроны по уровню. Упоминает удалённые паркурные компоненты (см. [movement.md](movement.md)).

### SkateSoundsSetupTool.cs

`Setup Skate Sounds` — `SkateSounds` на игроке, звуки трюков `spray*` и `success` из `Sounds/JetSet`.

### AssetPrepTool.cs

`Prepare New Asset Packs` — подготовка паков (добавлены 20.11): PS1-импорт текстур (без сглаживания), карты нормалей `*_N`, `alphaIsTransparency`; поиск текстур для материалов моделей (по имени материала/модели/таблице), вырез по альфе и двусторонность у листвы, перевод материалов на URP.

---

## Враги и НПС

### SkeletonCreepBuilder.cs

`Build Skeleton Enemies` — собирает префабы скелетов из моделей `tools/blender/skeleton_psx.py`, `skeleton_archer.py`, `skeleton_shield.py` и анимаций Mixamo: `AnimatorController` (blend tree по `Speed`/`Strafe`, триггер `Attack` + `AttackIndex`, цепочка лучника), префаб: модель + `Animator` + `SkeletonCreep` + `Damageable` + `CharacterController` + `SkeletonDeath` + `SkeletonAI` (роль `SkeletonAI.Role`, здоровье, скорости — из таблицы в начале файла). `Spawn Skeletons Near Player` — для проверки. См. [enemies.md](enemies.md).

### FurrySetupTool.cs

`Build Furry Enemy` — материал на каждую картинку `enemies/Furries/furry_N.png` (URP Unlit, вырез по альфе) и префаб `Prefabs/Enemies/Furry`: `CharacterController + Damageable + FurryEnemy` + квадрат-спрайт, звуки. `Place Furry Zones In Level` — зоны `FurrySpawnZone` на Lvl1.

### FurrySpawnZoneEditor.cs / SkeletonSpawnZoneEditor.cs

`Editor`-инспекторы (`[CustomEditor]`) зон появления: маркер на краю круга тянет радиус; пункты `GameObject/BeerAndDragon/Furry Spawn Zone` и `.../Skeleton Spawn Zone`.

### NpcSetupTool.cs

`Build Dialogue NPC` — НПС в вышиванке на Lvl1: материал из картинки, префаб `Prefabs/NPC/Npc_Vyshyvanka` (`DialogueNpc` + капсула + спрайт), диалог `Assets/Dialogues/Npc_Vyshyvanka` (создаётся с заглушками, существующий не перезаписывается). См. [dialogue.md](dialogue.md).

### EnemyModelImporter.cs (`AssetPostprocessor`)

Импорт моделей врагов из `Assets/Game/Assets/enemies`: Humanoid-риг, короткие имена клипов (`"Rig|Rig|Walk"` → `"Walk"`), зацикливание Idle/Walk/Block, root motion запекается в позу (врага двигает скрипт).

### MixamoClipImporter.cs (`AssetPostprocessor`)

Анимации Mixamo в `enemies/Animations/Mixamo`: Humanoid, аватар из файла, без материалов, один клип на файл (имя = имя файла), `shield_strafe` → `_left` и зеркальный `_right`, горизонтальное продвижение — в root motion (выключенный).

---

## Уровни

Крупные инструменты разбиты на `partial class`: одно имя класса — несколько файлов.

| Класс | Файлы | Меню | Сцена |
|---|---|---|---|
| `BoomboxLevelTool` | `BoomboxLevelTool.cs`, `BoomboxLevelOffice.cs`, `BoomboxBossArena.cs` | `Boombox Maze Level`, `Build Censor Enemy` | `Lvl2_Boombox` |
| `Level2Tool` | `Level2Tool.cs`, `Level2ToolBooth.cs`, `Level2ToolDay.cs`, `Level2ToolPark.cs` | `Level 2 Station` | `Lvl2` |
| `Level3Tool` | `Level3Tool.cs`, `Level3Castle.cs`, `Level3CastleDress.cs`, `Level3Bridge.cs`, `Level3BridgeScenery.cs`, `Level3Battery.cs`, `Level3CrowdBake.cs`, `Level3Tower.cs`, `Level3TowerBoss.cs` | `Level 3`, `Level 3 Bridge`, `Level 3 Tower Roof (Boss)`, `Tools/Level 3/Bake skeleton crowd sprites` | `Lvl3`, `Lvl3_Bridge`, `Lvl3_Tower` |

### BoomboxLevelTool.cs

Сцена `Lvl2_Boombox`: лабиринт 17×17 по картинке `tools/sprites/src/boombox_maze.png` (строки `Maze` → `MazeNav`), стены в ткани динамика, лампы; игрок в тамбуре; `MazeButton`/`ButtonDoor`; враг-«цензор» (`Build Censor Enemy`). Ноты песни для `PigBossFight` считает часть `BoomboxBossArena.cs` (`PigRhythm.Mono` + `PigRhythm.Detect`) и сохраняет в сцене. Тест — `BoomboxMazeTests`.

### BoomboxLevelOffice.cs

`partial BoomboxLevelTool`: интерьер «ретро-офис 70-х в хаосе» — лампы-диски (часть мигает — `FlickerLamp`), столы с ЭЛТ, мебель у стен, разбитые окна, бумаги; кнопки и двери лабиринта.

### BoomboxBossArena.cs

`partial BoomboxLevelTool`: арена Свинтуса — многоярусная библиотека с атриумом, галереями, стеллажами (`Breakable`), стеклянной крышей; `BossArena`, `PigBossFight`, `PigBoss`, `FlyingCarpet`, `BossExitDoor` ([boss.md](boss.md)).

### Level2Tool.cs

Сцена `Lvl2` «в голове у кота» (2260 строк): тёмная площадка, туман `FogPatch`, вокзал с перроном, НПС-спрайты (Тесерик и др.), кот-луна `SkyMoon`, рыбы `SkyFish`, `EdgeFog`, дом Арлекино (`SceneEntrance` + `HarlequinParty` + `PartyDancer`), класс йоги, вход в бумбокс. Тесты — `Level2Tests`, `Lvl2StoryTests`.

### Level2ToolBooth.cs / Level2ToolDay.cs / Level2ToolPark.cs

Части `Level2Tool`: касса и поезд (`TicketBooth`, диалог `Npc_Jolygolf`); день после победы (`Lvl2Daylight`, кот-солнце, `Settings/Lvl2DayProfile`, ноты-частицы) в группе `Sky Moon`; скейт-парк (рампы со своей сеткой, слой `Ground`/`Grind`), мини-лесок и дорожки.

### Level3Tool.cs

Сцена `Lvl3` «Война» (1324 строки): поле с травой (`GroundSetupTool.ApplyLook`), дорожки, лагерь артиллеристов (`ArtillerySoldier`, `CampfireFlicker`), батарея, мост к замку. Вход — дверь из коридора с котом (`CorridorTool.NextLevel`).

### Level3Castle.cs / Level3CastleDress.cs

Части `Level3Tool`: АК-47 (модель `tools/blender/ak47_to_fbx.py`, префаб `AK47`, `Item_AK47`, коробки `Pickup_RifleAmmo`), `BridgeCallout`, коридоры замка (`CastleRun`, `CastleSection`, `CastleLever`, `SkeletonSpawnZone`, `NavMeshSurface`); «одежда» коридоров — мебель, ковры, канделябры, картины, разрушения.

### Level3Bridge.cs / Level3BridgeScenery.cs / Level3Battery.cs / Level3CrowdBake.cs

Сцена `Lvl3_Bridge`: мост над пропастью (`BridgeCollapse.pieces`), телефон `BridgePhone`, `BridgeRun`, `SkeletonArmy`, `SpriteCrowd`; декорации (замок и башня «бесконечно» уходят вниз); батарея ларперов (окоп, `LarpArtillery`, `LarpGun`, `MudPuddles`, `CasingRain`); `BakeCrowdSprites` — снимки скелетов ортокамерой на чёрном и белом фоне, альфа по разнице → `Lvl3/Bridge/skeleton_crowd_N.png` (нужен графический режим, не batch).

### Level3Tower.cs / Level3TowerBoss.cs

Сцена `Lvl3_Tower`: круглая крыша `RoofR = 40` м, ритуальный круг, парапет (`Merlon` — имена важны для `RoofWreck`), `TowerRoof`; финальный бой — `WendigoFight`, `WendigoBoss`, `AttackHelicopter`, `TetoPrincess`, материалы огня, звуки.

### CorridorTool.cs

`Level 2 Corridor (Cat)` — сцена `Lvl2_Corridor`: мультяшный коридор, кот-НПС с диалогом `Npc_Cat` (реплика с `loadScene: Lvl2`), невидимая стена, дверь (`ExitDoor`, `targetScene = NextLevel = "Lvl3"`; комментарий в коде «пока такой сцены нет» устарел — сцена `Lvl3` есть), `CorridorReturn`.

### LevelExitTool.cs

`Key, Exit Door & Level 2` — префабы `Prefabs/Level/ExitKey` (`KeyPickup`) и `ExitDoor` (`ExitDoor`, каменная арка из PSX_Dungeon), расстановка на Lvl1, добавление сцен в Build Settings. Тест — `LevelExitTests`.

### TutorialTool.cs

`Tutorial (Dream Island)` — сцена `Tutorial`: летающий остров, облака, циновка, флажок, `DrillSergeant`, `TrainingDummy`, точки, `TutorialDirector` со ссылками на предметы.

### Лес (Lvl1)

- **GroundSetupTool.cs** — `Make Grass Ground`: Terrain 200×200 м, ровная площадка в центре, холмы и вал по краям; `ApplyLook` (слои травы, пятна земли, пучки) — используют и другие уровни. `Refresh Grass Look`.
- **ForestLayout.cs** — только данные и геометрия: контуры лесов `Forests`, точки фурри `FurrySpots`, спавн игрока (−72, 69). Тест — `ForestLayoutTests`.
- **ForestLayoutTool.cs** — `Lay Out Forest Level`: густой лес в контурах, кусты по краю, лесная земля, зоны фурри; `Place Furry Loot`.
- **ForestEdgeTool.cs** — `Forest Walls, Hedges, Paths & Lamps`: невидимые стены по контурам (`InvisibleWall`: держат игрока и врагов, пули пропускают), живые изгороди, дорожки, фонари.
- **ForestHazeTool.cs** — `Forest Blue Haze`: глобальный `Volume` с профилем `Settings/ForestHazeProfile`, перекрывающим только дымку `RetroColorVolume` ([rendering.md](rendering.md)). Тест — `ForestHazeTests`.

---

## Окружение, кисти, общие помощники

- **RetroLookSetupTool.cs** — `Setup PS1 Look`: во все рендереры URP (`PC_Renderer`, `Mobile_Renderer`) — фичи Retro FX Lite (REEBOO) и `RetroColorFeature` в нужном порядке; значения — в `Settings/DefaultVolumeProfile` (Pixel Resolution 240, Colour Levels 32…). См. [rendering.md](rendering.md).
- **InvisibleWallTool.cs** — префаб `InvisibleWall`, пункт `GameObject/BeerAndDragon/Invisible Wall` (ставит туда, куда смотрит окно сцены), `Wall In Terrain Edges`.
- **EventZoneTool.cs** — префаб `EventZone`, пункт `GameObject/BeerAndDragon/Event Zone`, пример в 10 м перед игроком. `EventZone` лежит в папке `MainKnight` ([movement.md](movement.md)).
- **TexturePaintBrush.cs** (`EditorWindow`) — кисть-текстура для Terrain: слой `TL_<имя>` создаётся сам, «Размер плитки», ЛКМ — красить. Логика — в **TerrainPaint.cs** (без окна и мыши, тест `TerrainPaintTests`).
- **TreeBrushTool.cs** — `Add Tree Brush`: префабы деревьев из `tree_pack_1.1` с `LODGroup` и коллайдером ствола, прототипы во все Terrain.
- **TreeMixBrush.cs** (`EditorWindow`) — кисть смеси деревьев (галочками), ЛКМ — сажать, Shift — стирать. Логика — в **TreeScatter.cs** (тест `TreeScatterTests`).
- **SurfaceTextures.cs** — текстуры поверхностей Screaming Brain Studios (CC0) и развёртка «по коробке» (метры на повтор) для блоков из кубов — общий помощник инструментов уровней.
- **VfxShowcaseTool.cs** — `Place VFX Showcase`: витрина эффектов VFX Pack (дождь, снег, листопад), перевод материалов на URP Particles/Unlit.
- **SpecialItemTestTool.cs** — `Special Item Test`: золотая банка в `SampleScene` для проверки `SpecialItemReveal`.
- **PlayModeGizmos.cs** — `[InitializeOnLoad]`: на время Play Mode выключает кнопку Gizmos в окне Game (наши гизмо из `DebugGizmos` и значки Unity), после — возвращает; галочка `Tools/BeerAndDragon/Gizmos In Play Mode`.
- **ParkourCleanupTool.cs** — снимает «missing script» компоненты, оставшиеся от удалённых `WallClimb`/`WallRunSurface`, с объектов с `KnightMovement` во всех сценах (задача метки `noparkour`).

## Импорт ассетов (`AssetPostprocessor`)

| Файл | Папка | Что настраивает |
|---|---|---|
| `EnemyModelImporter.cs` | `Assets/Game/Assets/enemies` | Humanoid, имена клипов, root motion в позу |
| `MixamoClipImporter.cs` | `enemies/Animations/Mixamo` | клипы Mixamo, зеркальный strafe |
| `MusicImportSettings.cs` | `Resources/Music` | потоковое чтение, Vorbis, без предзагрузки |
| `PortraitTextureImporter.cs` | `Resources/UI/Portrait`, `Resources/UI/Death` | спрайты UI, мип-карты Kaiser для рамки, текстуры шлема |

**Подводный камень.** Постпроцессоры срабатывают по пути: перенос папки отключит настройки импорта без ошибок.
