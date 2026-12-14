# Модульная карта BeerAndDragon

Источник — [`modules.json`](modules.json); этот файл и `module-map.png` генерирует `python tools/pz02/render_map.py`.
Соответствие карты коду проверяет `python ci/check_module_map.py` (и CI, `_checks.yml`).

**Легенда.** `A --> B` — исходный код A зависит от контракта или типов B (ссылается на них в коде). Направление вызова может отличаться: `Weapons` вызывает реализацию пула, но зависит только от `IObjectPool` и фабрики. Двойная стрелка — цикл (объяснён ниже). Статус: «работает» — код есть и вызывается; «план» — модуля ещё нет. Жирная рамка — модули ПЗ-2.

![Модульная карта](module-map.png)

```mermaid
graph TD
  ObjectPool["ObjectPool<br/>работает"]
  BulletHoles["BulletHoles<br/>работает"]
  Config["Config<br/>работает"]
  Diagnostics["Diagnostics<br/>работает"]
  Weapons["Weapons<br/>работает"]
  Movement["Movement<br/>работает"]
  Player["Player<br/>работает"]
  Items["Items<br/>работает"]
  Skate["Skate<br/>работает"]
  UI["UI<br/>работает"]
  Core["Core<br/>работает"]
  Rendering["Rendering<br/>работает"]
  Dialogue["Dialogue<br/>работает"]
  Quests["Quests<br/>работает"]
  Enemies["Enemies<br/>работает"]
  Level["Level<br/>работает"]
  Boss["Boss<br/>работает"]
  EditorTools["EditorTools<br/>работает"]
  BatchRaycast(["BatchRaycast<br/>план"])
  Lab["Lab<br/>работает"]
  BulletHoles --> ObjectPool
  BulletHoles --> Diagnostics
  Config --> ObjectPool
  Config --> Diagnostics
  Diagnostics --> Config
  Weapons --> ObjectPool
  Weapons --> BulletHoles
  Weapons --> Config
  Weapons --> Diagnostics
  Weapons --> Movement
  Weapons --> Player
  Weapons --> Items
  Weapons --> UI
  Weapons --> Core
  Movement --> Weapons
  Movement --> Player
  Movement --> UI
  Movement --> Core
  Player --> Diagnostics
  Player --> Weapons
  Player --> Movement
  Player --> Items
  Player --> Skate
  Player --> Core
  Player --> Rendering
  Player --> Enemies
  Items --> Diagnostics
  Items --> Weapons
  Items --> Movement
  Items --> Player
  Items --> Skate
  Items --> UI
  Items --> Core
  Items --> Dialogue
  Items --> Quests
  Skate --> Diagnostics
  Skate --> Weapons
  Skate --> Movement
  Skate --> Player
  Skate --> Items
  Skate --> UI
  Skate --> Core
  Skate --> Dialogue
  Skate --> Quests
  Skate --> Enemies
  Skate --> Level
  UI --> Diagnostics
  UI --> Weapons
  UI --> Movement
  UI --> Player
  UI --> Items
  UI --> Core
  UI --> Dialogue
  UI --> Quests
  UI --> Enemies
  UI --> Level
  Core --> Diagnostics
  Core --> Movement
  Core --> Player
  Core --> Items
  Core --> UI
  Core --> Quests
  Core --> Level
  Dialogue --> Weapons
  Dialogue --> Movement
  Dialogue --> Player
  Dialogue --> Items
  Dialogue --> UI
  Dialogue --> Core
  Dialogue --> Quests
  Dialogue --> Enemies
  Dialogue --> Level
  Quests --> Movement
  Quests --> Player
  Quests --> Items
  Quests --> UI
  Quests --> Dialogue
  Quests --> Level
  Quests --> Boss
  Enemies --> Weapons
  Enemies --> Movement
  Enemies --> Player
  Enemies --> Core
  Enemies --> Level
  Level --> Diagnostics
  Level --> Weapons
  Level --> Movement
  Level --> Player
  Level --> Items
  Level --> Skate
  Level --> UI
  Level --> Core
  Level --> Dialogue
  Level --> Quests
  Level --> Enemies
  Level --> Boss
  Boss --> Diagnostics
  Boss --> Weapons
  Boss --> Movement
  Boss --> Player
  Boss --> Items
  Boss --> UI
  Boss --> Core
  Boss --> Dialogue
  Boss --> Quests
  Boss --> Enemies
  Boss --> Level
  EditorTools --> Diagnostics
  EditorTools --> Weapons
  EditorTools --> Movement
  EditorTools --> Player
  EditorTools --> Items
  EditorTools --> Skate
  EditorTools --> UI
  EditorTools --> Rendering
  EditorTools --> Dialogue
  EditorTools --> Quests
  EditorTools --> Enemies
  EditorTools --> Level
  EditorTools --> Boss
  Lab --> Diagnostics
  classDef focus stroke-width:4px,stroke:#d97706
  classDef plan stroke-dasharray: 5 5
  class BulletHoles,ObjectPool focus
  class BatchRaycast plan
```

## Модули

| Модуль | Ответственность | Контракт | Зависит от | Где | Статус | Автор записи |
|---|---|---|---|---|---|---|
| **ObjectPool** | Выдача и переиспользование объектов с жёстким лимитом; правило переиспользования самого старого | IObjectPool<T>: Get / Release / Prewarm / IsActive, счётчики; ошибки — docs/modules/object-pool.md | — | `Assets/Game/Scripts/Core/` | работает | EgorSad06 |
| **BulletHoles** | Постановка дырок от пуль на поверхность и снятие по истечении времени; прогон -decalProbe | BulletHoles(IObjectPool<GameObject>, offset, lifetime, flip): Place(point, normal, spin, now), Tick(now) | ObjectPool, Diagnostics | `Assets/Game/Scripts/GunScript/BulletHoles.cs` | работает | EgorSad06 |
| **Config** | Чтение и проверка game-config.json (targetFps, logLevel, decalPool, decalLimit — CR-001) | GameConfig.TryParse(json) -> Values | ошибка; Load(args); Apply() | ObjectPool, Diagnostics | `Assets/Game/Scripts/Diagnostics/GameConfig.cs` | работает | EgorSad06 |
| **Diagnostics** | Журнал, версия сборки, запуск/завершение с кодом, smoke-прогон для CI | GameLog.Info/Warn/Error/Verbose, Quit(code); BuildInfo.Full; -version, -ciSmoke N | Config | `Assets/Game/Scripts/Diagnostics/` | работает | EgorSad06 |
| **Weapons** | Стрельба, меч, переключение оружия; точка сборки пула декалей | Weapon: магазин, перезарядка, AddAmmo; WeaponSwitcher.Equip(name); Damageable | ObjectPool, BulletHoles, Config, Diagnostics, Movement, Player, Items, UI, Core | `Assets/Game/Scripts/GunScript/` | работает | EgorSad06 |
| **Movement** | Передвижение рыцаря, камера | KnightMovement, CameraPOV (Yaw, AddRecoil) | Weapons, Player, UI, Core | `Assets/Game/Scripts/MainKnight/` | работает | EgorSad06 |
| **Player** | Здоровье, эффекты, блокировка ввода, анимация рыцаря, вид от 3-го лица | PlayerHealth.TakeDamage/Heal, PlayerStatusEffects, PlayerInputLock, KnightAnimator | Diagnostics, Weapons, Movement, Items, Skate, Core, Rendering, Enemies | `Assets/Game/Scripts/Player/` | работает | EgorSad06 |
| **Items** | Инвентарь (стопки, обмен), подбор, использование предметов | Inventory.Add/Swap/Use/CompleteUse; ItemDefinition; ItemUser | Diagnostics, Weapons, Movement, Player, Skate, UI, Core, Dialogue, Quests | `Assets/Game/Scripts/Items/` | работает | EgorSad06 |
| **Skate** | Катание, трюки, грайнд, очки, звуки | SkaterController (состояния, события TrickAdded/ComboLanded), GrindRail, Skateboard | Diagnostics, Weapons, Movement, Player, Items, UI, Core, Dialogue, Quests, Enemies, Level | `Assets/Game/Scripts/Skate/` | работает | EgorSad06 |
| **UI** | HUD: здоровье, спидометр, патроны, колесо предметов | GameHUD (строится из кода), ItemWheel (колесо предметов), InventoryPaper (журнал заданий), UISprites | Diagnostics, Weapons, Movement, Player, Items, Core, Dialogue, Quests, Enemies, Level | `Assets/Game/Scripts/UI/` | работает | EgorSad06 |
| **Core** | Общие службы игры: настройки, раскладка клавиш, сохранения, хост корутин, отладочные гизмо | GameSettings; KeyBindings.Get/Down/Held; SaveGame.Save/Load/Slots; CoroutineHost.Run | Diagnostics, Movement, Player, Items, UI, Quests, Level | `Assets/Game/Scripts/Core/` | работает | EgorSad06 |
| **Rendering** | Пост-эффекты URP: ретро-палитра и тошнота | RetroColorFeature/RetroColorVolume, NauseaFeature (ScriptableRendererFeature) | — | `Assets/Game/Scripts/Rendering/` | работает | EgorSad06 |
| **Dialogue** | Диалоги с NPC: окно, ветки ответов, мини-игры по ходу диалога | DialogueNpc.Talk(); DialogueBox.Show(stage); DialogueStage (ScriptableObject) | Weapons, Movement, Player, Items, UI, Core, Quests, Enemies, Level | `Assets/Game/Scripts/Dialogue/` | работает | EgorSad06 |
| **Quests** | Задания: журнал, выбор задания, указатель-мишура к цели | QuestLog.Add/Complete; QuestBook; QuestGuide; QuestTracker | Movement, Player, Items, UI, Dialogue, Level, Boss | `Assets/Game/Scripts/Quests/` | работает | EgorSad06 |
| **Enemies** | Враги: скелеты и фурри, их тактики и зоны появления | SkeletonAI, SkeletonTactics, SkeletonSpawnZone; IDamageable | Weapons, Movement, Player, Core, Level | `Assets/Game/Scripts/Enemies/` | работает | EgorSad06 |
| **Level** | Сценарии уровней: двери, переходы, музыка, станция, мост, замок, туториал | SceneTransition/LoadingScreen, LevelMusic, ExitDoor, QuestKeys, TutorialDirector | Diagnostics, Weapons, Movement, Player, Items, Skate, UI, Core, Dialogue, Quests, Enemies, Boss | `Assets/Game/Scripts/Level/` | работает | EgorSad06 |
| **Boss** | Боссы и финал: свинья, Вендиго, вертолёт, финальный экран | PigBossFight, WendigoFight/WendigoBoss, TetoPrincess, EndingScreen.Play() | Diagnostics, Weapons, Movement, Player, Items, UI, Core, Dialogue, Quests, Enemies, Level | `Assets/Game/Scripts/Boss/` | работает | EgorSad06 |
| **EditorTools** | Инструменты редактора: сборка в двух режимах, генерация ассетов, настройка сцены (в игру не входят) | BuildTool.BuildDevelopment/BuildRelease; меню Tools > BeerAndDragon | Diagnostics, Weapons, Movement, Player, Items, Skate, UI, Rendering, Dialogue, Quests, Enemies, Level, Boss | `Assets/Game/Scripts/Editor/` | работает | EgorSad06 |
| **BatchRaycast** | Пакетные лучи дроби через Job System (направление B, SP-2) | будет определён в ПЗ по параллелизму | — | `—` | план | EgorSad06 |
| **Lab** | Эксперименты МДК.01.04 ПЗ-4 в собранной игре: таблица кучности дробовика (последовательная, Job System, разделяемая сводка), чтение набора файлов | -cpuProbe S -threads p [-parts n]; -raceProbe S -threads p -raceVariant racy|lock|interlocked|local; -ioPrepare / -ioProbe каталог -ioConcurrency k -ioCache warm|cold; -scene имя | Diagnostics | `Assets/Game/Scripts/Diagnostics/, Assets/Game/Scripts/GunScript/` | работает | EgorSad06 |

## Циклические зависимости

Циклы — в игровом коде, где компоненты одного игрока обращаются друг к другу напрямую. Модули ПЗ-2 (`ObjectPool`, `BulletHoles`) в циклах не участвуют: `ObjectPool` не зависит ни от чего, `BulletHoles` — только от `ObjectPool` и `Diagnostics`.

| Модули | Почему |
|---|---|
| Config ↔ Diagnostics | GameLog при старте загружает конфигурацию (GameConfig.Load), а GameConfig пишет в журнал и берёт аргументы через GameLog. Оба — инфраструктура старта; разорвать можно выносом разбора аргументов в отдельный CommandLine. |
| Movement ↔ Player | Передвижение читает PlayerInputLock (лежит в Player), а KnightAnimator и ThirdPersonCamera читают состояние передвижения. Исторически блокировка ввода живёт в Player; план — вынести её в общий модуль ввода. |
| Items ↔ Player | Предметы применяют эффекты к PlayerHealth/PlayerStatusEffects, а KnightAnimator проигрывает позы ItemUser (курение, питьё). |
| Items ↔ Weapons | Inventory выбирает оружие через WeaponSwitcher, а WeaponSwitcher проверяет наличие Inventory (FindFirstObjectByType) для выбора оружия по умолчанию. |
| Items ↔ Skate | ItemUser смотрит на SkaterController (IsRiding): вид от третьего лица на скейте и не доставать оружие обратно, пока игрок едет; ItemCatalog хранит префаб скейта (Skateboard) для общего SkateSummoner. SkaterController и SkateSummoner в свою очередь берут Inventory (не ехать при открытом инвентаре) и ItemCatalog.Skateboard. |
| Player ↔ Skate | KnightAnimator ставит ноги по доске (SkaterController), а SkaterController наносит урон при падении (PlayerHealth) и учитывает ускорение (PlayerStatusEffects). |
| Player ↔ Weapons | KnightAnimator анимирует руки по состоянию Sword/Weapon, а оружие проверяет PlayerInputLock. |
| Boss ↔ Level | Boss обращается к CastleRun, CorridorReturn, LevelMusic и др. из Level, а Level — к BossArena из Boss. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Boss ↔ Quests | Boss обращается к GameFlags, QuestLog, QuestStatus из Quests, а Quests — к AttackHelicopter, BossExitDoor, PigBoss и др. из Boss. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Core ↔ Items | Core обращается к Inventory из Items, а Items — к KeyBindings из Core. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Core ↔ Level | Core обращается к CastleRun, CheckpointState, InventorySnapshot и др. из Level, а Level — к CoroutineHost, KeyBindings из Core. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Core ↔ Movement | Core обращается к CameraPOV из Movement, а Movement — к DebugGizmos, GameSettings, KeyBindings из Core. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Core ↔ Player | Core обращается к PlayerHealth, PlayerInputLock из Player, а Player — к DebugGizmos, GameSettings, KeyBindings из Core. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Core ↔ UI | Core обращается к ItemWheel, LoadingScreen из UI, а UI — к GameSettings, KeyBindings, SaveGame из Core. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Dialogue ↔ Items | Dialogue обращается к Inventory, ItemDefinition из Items, а Items — к DialogueBox из Dialogue. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Dialogue ↔ Level | Dialogue обращается к LevelMusic, PlayerReach, SceneTransition из Level, а Level — к Dialogue, DialogueBox, DialogueNpc и др. из Dialogue. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Dialogue ↔ Quests | Dialogue обращается к GameFlags, QuestBook из Quests, а Quests — к DialogueBox, DialogueNpc, YogaClass из Dialogue. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Dialogue ↔ UI | Dialogue обращается к KeyText, PauseMenu, ScreenCaption и др. из UI, а UI — к DialogueBox, YogaMiniGame из Dialogue. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Enemies ↔ Level | Enemies обращается к MazeNav из Level, а Level — к FurryEnemy, SkeletonAI, SkeletonCreep и др. из Enemies. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Enemies ↔ Player | Enemies обращается к PlayerHealth из Player, а Player — к FurryEnemy, SkeletonAI, SkeletonCreep из Enemies. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Items ↔ Quests | Items обращается к Quest из Quests, а Quests — к HudMessages, ItemUser из Items. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Items ↔ UI | Items обращается к ItemWheel, PauseMenu, SpecialItemReveal из UI, а UI — к HudMessages, Inventory, ItemDefinition и др. из Items. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Level ↔ Quests | Level обращается к GameFlags, QuestBook из Quests, а Quests — к BridgePhone, BridgeRun, CastleLever и др. из Level. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Level ↔ Skate | Level обращается к SkateSummoner из Skate, а Skate — к PlayerReach из Level. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Level ↔ UI | Level обращается к Cutscene, DroneFeed, GameHUD и др. из UI, а UI — к HarlequinParty, PlayerReach, SceneCarry из Level. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Movement ↔ UI | Movement обращается к ItemWheel, PauseMenu из UI, а UI — к CameraPOV, EventZone, KnightMovement из Movement. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Movement ↔ Weapons | Movement обращается к IDamageable из Weapons, а Weapons — к CameraPOV, InvisibleWall, KnightMovement из Movement. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| Quests ↔ UI | Quests обращается к CutscenePlayer, GameHUD, LevelUiStyle и др. из UI, а UI — к Quest, QuestBook, QuestDirector и др. из Quests. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
| UI ↔ Weapons | UI обращается к RifleControls, Weapon, WeaponSwitcher из Weapons, а Weapons — к ItemWheel из UI. Модули игрового сценария связаны через MonoBehaviour-компоненты на одной сцене (поиск через FindFirstObjectByType и статические Current/Instance); развязка через события — отдельная задача, на поведение не влияет. |
