# Путеводитель по коду BeerAndDragon

PS1-шутер от первого лица на Unity **6000.3.0f1** (URP 17.3, Mono, ADR-001). Здесь описано, как устроен код в `Assets/Game/Scripts`: модули и их связи, точки входа, ключевые сценарии и разбор каждого собственного `.cs`-файла. Описание сверено с кодом ветки `feature/enemies` и с картой модулей ([module-map.md](../architecture/module-map.md), [modules.json](../architecture/modules.json)); расхождения с картой перечислены [ниже](#расхождения-с-картой-модулей).

## Содержание

| Документ | Модуль на карте | Папка | Файлов / строк |
|---|---|---|---|
| [scenarios.md](scenarios.md) — **шесть ключевых сценариев** со схемами вызовов и потоков данных | — | — | — |
| [diagnostics.md](diagnostics.md) — журнал, конфигурация, версия сборки, smoke, пробы | Diagnostics, Config, Lab | `Diagnostics/` | 9 / 1383 |
| [core.md](core.md) — пул объектов, настройки, клавиши, сохранения | ObjectPool, Core | `Core/` | 9 / 961 |
| [weapons.md](weapons.md) — оружие, магазин, декали, меч, таблица кучности | Weapons, BulletHoles, Lab | `GunScript/` | 14 / 2182 |
| [movement.md](movement.md) — передвижение, камера, зоны, невидимые стены | Movement | `MainKnight/` | 6 / 944 |
| [player.md](player.md) — здоровье, эффекты, блокировка ввода, анимация, подкат и удар с неба | Player | `Player/` | 15 / 2942 |
| [skate.md](skate.md) — скейт, трюки, грайнд | Skate | `Skate/` | 7 / 2021 |
| [items.md](items.md) — инвентарь, подбор и использование предметов | Items | `Items/` | 9 / 1408 |
| [enemies.md](enemies.md) — скелеты, фурри, тактики, зоны появления | Enemies | `Enemies/` | 12 / 2370 |
| [quests.md](quests.md) — флаги сюжета, книга и журнал заданий, мишура к цели | Quests | `Quests/` | 6 / 1028 |
| [dialogue.md](dialogue.md) — диалоги, НПС, йога | Dialogue | `Dialogue/` | 10 / 2520 |
| [ui.md](ui.md) — HUD, меню, пауза, экраны загрузки и смерти, кат-сцены | UI | `UI/` | 30 / 7111 |
| [level.md](level.md) — переходы между сценами, перенос инвентаря, сюжет уровней, обучение | Level | `Level/`, `Level/Tutorial/` | 48 / 6895 |
| [boss.md](boss.md) — бои со Свинтусом и Вендиго, финал | Boss | `Boss/` | 30 / 7126 |
| [rendering.md](rendering.md) — пост-эффекты URP | Rendering | `Rendering/` | 3 / 234 |
| [editor-tools.md](editor-tools.md) — инструменты редактора, сборка, импорт | EditorTools | `Editor/` | 60 / 19541 |
| [tests.md](tests.md) — EditMode-тесты | — | `Assets/Game/Tests/Editor/` | 49 / 6049 |
| [tooling.md](tooling.md) — `ci/`, `tools/`, `.github/workflows` | — | вне `Assets` | — |

Итого собственного кода: **268 файлов, ~58,7 тыс. строк** в `Assets/Game/Scripts` (из них 60 файлов / 19,5 тыс. строк — редактор) и 49 файлов тестов.

---

## Общая архитектура

### Сборки (assemblies)

Собственных `.asmdef` **нет**. Весь код компилируется в стандартные сборки Unity:

| Сборка | Что в неё попадает | В игре? |
|---|---|---|
| `Assembly-CSharp` | всё в `Assets/Game/Scripts`, кроме папки `Editor` | да |
| `Assembly-CSharp-Editor` | `Assets/Game/Scripts/Editor/` и `Assets/Game/Tests/Editor/` (особое имя папки `Editor`) | нет |
| `RetroPsxFxLite.Runtime`, `.Editor`, `.Demo` | сторонний пакет `Assets/REEBOO/RetroPsxFxLite` — единственные `.asmdef` в проекте | Runtime — да |

Следствия: модули — это **папки и соглашения**, а не границы компиляции; любой файл видит любой тип. Зависимости между модулями контролирует не компилятор, а скрипт `ci/check_module_map.py` ([tooling.md](tooling.md)). Тесты видят рантайм-классы напрямую, без `InternalsVisibleTo`. `UnityEditor` в рантайм-коде без `#if UNITY_EDITOR` ломает сборку игры — это ловит `ci/lint_cs.py` (E001).

### Слои и модули

По полю `layer` в `modules.json`:

```mermaid
graph TB
  subgraph tooling["tooling / tools"]
    EditorTools
    Lab
  end
  subgraph presentation
    UI
  end
  subgraph domain["domain: сюжет и мир"]
    Level
    Boss
    Quests
    Dialogue
    Enemies
    BulletHoles
  end
  subgraph gameplay["gameplay: игрок"]
    Weapons
    Movement
    Player
    Items
    Skate
  end
  subgraph core["core: инфраструктура"]
    Diagnostics
    Config
    ObjectPool
    Core
    Rendering
  end
  tooling --> presentation
  presentation --> domain
  domain --> gameplay
  gameplay --> core
  presentation -.обратные ссылки: статические флаги, поиск в сцене.-> gameplay
  domain -.-> presentation
  core -.SaveGame, KeyBindings.-> gameplay
```

Направление «сверху вниз» выдержано только для инфраструктуры (`ObjectPool`, `Config`, `Diagnostics`, `Rendering`, `Lab` — без игровых зависимостей). Игровые модули связаны почти «каждый с каждым» — см. матрицу.

### Инфраструктурное ядро (точные связи)

```mermaid
graph LR
  Diagnostics <--> Config
  Config --> ObjectPool
  BulletHoles --> ObjectPool
  BulletHoles --> Diagnostics
  Weapons --> BulletHoles
  Weapons --> ObjectPool
  Weapons --> Config
  Weapons --> Diagnostics
  Lab --> Diagnostics
  Player --> Rendering
  EditorTools --> Rendering
```

### Матрица зависимостей модулей

Строка «зависит от» столбца, по `docs/architecture/modules.json` (● — зависимость, ↔ — взаимная, входит в список циклов карты; `BatchRaycast` — план, кода нет):

| ↓ зависит от → | Pool | BH | Cfg | Diag | Wpn | Mov | Plr | Itm | Skt | UI | Core | Rnd | Dlg | Qst | Enm | Lvl | Boss |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| **ObjectPool** |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |
| **BulletHoles** | ● |  |  | ● |  |  |  |  |  |  |  |  |  |  |  |  |  |
| **Config** | ● |  |  | ↔ |  |  |  |  |  |  |  |  |  |  |  |  |  |
| **Diagnostics** |  |  | ↔ |  |  |  |  |  |  |  |  |  |  |  |  |  |  |
| **Weapons** | ● | ● | ● | ● |  | ↔ | ↔ | ↔ |  | ↔ | ● |  |  |  |  |  |  |
| **Movement** |  |  |  |  | ↔ |  | ↔ |  |  | ↔ | ↔ |  |  |  |  |  |  |
| **Player** |  |  |  | ● | ↔ | ↔ |  | ↔ | ↔ |  | ↔ | ● |  |  | ↔ |  |  |
| **Items** |  |  |  | ● | ↔ | ● | ↔ |  | ↔ | ↔ | ↔ |  | ↔ | ↔ |  |  |  |
| **Skate** |  |  |  | ● | ● | ● | ↔ | ↔ |  | ● | ● |  | ● | ● | ● | ↔ |  |
| **UI** |  |  |  | ● | ↔ | ↔ | ● | ↔ |  |  | ↔ |  | ↔ | ↔ | ● | ↔ |  |
| **Core** |  |  |  | ● |  | ↔ | ↔ | ↔ |  | ↔ |  |  |  | ● |  | ↔ |  |
| **Rendering** |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |
| **Dialogue** |  |  |  |  | ● | ● | ● | ↔ |  | ↔ | ● |  |  | ↔ | ● | ↔ |  |
| **Quests** |  |  |  |  |  | ● | ● | ↔ |  | ↔ |  |  | ↔ |  |  | ↔ | ↔ |
| **Enemies** |  |  |  |  | ● | ● | ↔ |  |  |  | ● |  |  |  |  | ↔ |  |
| **Level** |  |  |  | ● | ● | ● | ● | ● | ↔ | ↔ | ↔ |  | ↔ | ↔ | ↔ |  | ↔ |
| **Boss** |  |  |  | ● | ● | ● | ● | ● |  | ● | ● |  | ● | ↔ | ● | ↔ |  |
| **EditorTools** |  |  |  | ● | ● | ● | ● | ● | ● | ● |  | ● | ● | ● | ● | ● | ● |
| **Lab** |  |  |  | ● |  |  |  |  |  |  |  |  |  |  |  |  |  |

В карте 29 пар циклов, их причины записаны в [module-map.md](../architecture/module-map.md#циклические-зависимости). Почти все циклы появляются из-за трёх приёмов, которые проходят через весь код:

1. **Статические флаги состояния**, которые читают все: `PlayerInputLock.Locked/WeaponsBlocked`, `PauseMenu.IsPaused`, `DialogueBox.IsOpen`, `ItemWheel.IsOpen`, `SpecialItemReveal.IsOpen`, `CutscenePlayer.IsPlaying`, `LoadingScreen.Visible`, `SceneTransition.Busy`.
2. **Поиск в сцене** вместо ссылок: `FindFirstObjectByType<PlayerHealth/Inventory/WeaponSwitcher/GameHUD/CameraPOV>()`, `PlayerReach.Player`, `FurryEnemy.ViewCamera()`.
3. **Глобальное хранилище сюжета** — строковые флаги `GameFlags` и ключи `QuestKeys`, их ставят и читают скрипты любых модулей ([quests.md](quests.md), [level.md](level.md)).

### Сцены

`Assets/Game/Scenes/`, порядок в Build Settings (все включены):

| # | Сцена | Что это | Кто строит |
|---|---|---|---|
| 0 | `MainMenu` | главное меню (первая сцена сборки) | вручную: камера + `MainMenu` |
| 1 | `SampleScene` | тестовая площадка разработки, цель `-decalProbe` | `WeaponSetupTool` и др. |
| 2 | `Lvl2` | «В голове у кота»: вокзал, йога, дом Арлекино, скейт-парк | `Level2Tool` |
| 3 | `Lvl2_Corridor` | коридор с котом между уровнями | `CorridorTool` |
| 4 | `Lvl2_Boombox` | лабиринт музыкального центра и арена Свинтуса | `BoomboxLevelTool` |
| 5 | `Lvl3` | «Война»: поле, лагерь, замок | `Level3Tool` |
| 6 | `Lvl3_Bridge` | мост, погоня, батарея ларперов | `Level3Tool` (Bridge) |
| 7 | `Lvl3_Tower` | крыша башни, бой с Вендиго, финал | `Level3Tool` (Tower) |
| 8 | `Tutorial` | сон-обучение | `TutorialTool` |
| 9 | `Lvl1` | «Лес» | `GroundSetupTool`, `ForestLayoutTool`, `PlayerToSceneTool`… |

Маршрут игрока между сценами — [level.md](level.md#маршрут-игрока-по-сценам). Игрок, HUD и `EventSystem` в каждой сцене свои (дубли из `SampleScene` через `PlayerToSceneTool`); между сценами переносятся только статические данные (`SceneCarry`, `GameFlags`, `QuestKeys`…) и объекты `DontDestroyOnLoad` (`[Diagnostics]`, `LoadingScreen`, `QuestDirector`, `QuestGuide`, переход `SceneTransition`, `ProbeRunner`).

### Точки входа

В сценах нет «главного» объекта; код запускается статическими методами `[RuntimeInitializeOnLoadMethod]` (полный список по коду):

| Этап | Файлы | Назначение |
|---|---|---|
| `SubsystemRegistration` | `Core/SaveGame`, `Diagnostics/GameLog`, `Level/CheckpointState`, `Level/InventorySnapshot` (`SceneCarry`), `Level/LevelMusic`, `Level/QuestKeys`, `Level/SceneArrival`, `Level/SceneTransition`, `Player/CameraBob`, `Player/PlayerInputLock`, `Quests/GameFlags`, `Quests/QuestLog`, `Quests/QuestTracker`, `UI/ItemWheel`, `UI/LoadingScreen` | сброс статических полей (нужно при выключенной перезагрузке домена в редакторе), подписки на `sceneLoaded` |
| `BeforeSceneLoad` | `Diagnostics/GameLog` (`Bootstrap`), `Core/GameSettings`, `Core/KeyBindings`, `Quests/QuestDirector`, `Level/SceneArrival`, `UI/CrushText`, `UI/ScreenCaption`, `UI/SpeedLines` | журнал, конфигурация, настройки, подписки на игровые события |
| `AfterSceneLoad` | `Diagnostics/ExperimentProbes`, `Level/LevelMusic`, `MainKnight/SpeedMotionBlur`, `Quests/QuestGuide`, `Skate/SkateSummoner` | пробы, музыка, глобальные объекты между сценами |

Дальше игра живёт обычными `MonoBehaviour` в сценах: `GameHUD` (строит весь HUD), `KnightMovement`, `Weapon`, `Inventory`, режиссёры уровней и боёв. Последовательность старта — [scenarios.md](scenarios.md#1-запуск-игры-и-загрузка-конфигурации).

### Соглашения, которые видны во всём коде

- **Журнал** `[INFO|WARN|ERROR|DEBUG][область] сообщение` через `GameLog` ([diagnostics.md](diagnostics.md#gamelogcs)); его разбирают CI-скрипты. Часть мест пишет напрямую `Debug.Log*("[BeerAndDragon] …")` — без области.
- **Ввод** — старый `UnityEngine.Input` (в проекте включены оба обработчика, `activeInputHandler: 2`); клавиши по умолчанию записаны в коде и переводятся в назначенные через `KeyBindings.Map(key)`.
- **UI и эффекты строятся кодом**, картинки — `Resources.Load` из `Resources/UI/...`, их готовят питон-скрипты `tools/sprites`, `tools/ui`, `tools/audio`.
- **Уровни строятся редакторными инструментами** ([editor-tools.md](editor-tools.md)); имена объектов иногда — контракт с рантайм-кодом.
- **Чистая логика выносится в классы без Unity** (`AmmoMagazine`, `CutsceneFlow`, `PigRhythm`, `TimingRing`, `*Tactics`, `ForestLayout`…) — их покрывают EditMode-тесты ([tests.md](tests.md)).
- **Комментарии и тексты — на русском**, шапка каждого файла описывает назначение; шрифт меню (Pirata One) без кириллицы, поэтому часть надписей английская.

---

## Сторонний код и ассеты (не разбираются)

| Где | Что | Как используется |
|---|---|---|
| `Assets/REEBOO/RetroPsxFxLite` | Retro FX Lite — пикселизация и дрожание вершин (свои `.asmdef`) | фича рендерера рядом с `RetroColorFeature` ([rendering.md](rendering.md)); ставит `RetroLookSetupTool` |
| `Assets/TextMesh Pro` | ресурсы TextMesh Pro | стандартный пакет; собственный UI — на `UnityEngine.UI.Text` |
| `Assets/Game/Animation/Universal Animation Library*`, `Female Mannequin` | библиотеки анимаций | позы и анимации персонажей |
| `Assets/Game/Assets/PS1 Cans Asset Pack`, `PS1 Dark Fantasy Horror…`, `PSX_Dungeon`, `PSX_Forest_Level_byStarkCrafts`, `PSX_*sky_HDRI`, `tree_pack_1.1`, `vfx`, `Textures/SBS`, `Pixel UI pack`… | модели, текстуры, эффекты | подключают редакторные инструменты (`AssetPrepTool`, `TreeBrushTool`, `WhiskeySetupTool`, `VfxShowcaseTool`, `ArtUpgradeTool`…); состав и лицензии собирает `ci/sbom.py` |
| `Packages/manifest.json` | `ai.navigation` 2.0.14 (NavMesh скелетов и замка), `inputsystem` 1.16.0, `render-pipelines.universal` 17.3.0, `test-framework` 1.6.0, `testtools.codecoverage` 1.2.6, `timeline`, `ugui`, `visualscripting` и модули движка | |
| `Assets/_Recovery` | автосохранения сцен редактора | не часть игры (`check_repo.py` предупреждает) |

---

## Расхождения с картой модулей

Найдены при сверке `module-map.md`/`modules.json` с кодом. Первые три пункта в карте уже исправлены (контракты Movement и UI, причина цикла Items ↔ Skate); остальные — пояснения:

- **Movement**: в контракте указаны `WallClimb`, `WallRunSurface` и «бег по стенам» — эти компоненты удалены; о них напоминают только `ParkourCleanupTool` и упоминания в `SkateSetupTool` ([movement.md](movement.md)).
- **UI**: в контракте указан `InventorySlotView` и «сумка-инвентарь» — такого файла нет; инвентарь заменён колесом `ItemWheel` и журналом заданий `InventoryPaper` ([ui.md](ui.md)).
- **Items ↔ Skate**: причина цикла в карте — «`ItemUser` не даёт пить/курить на скейте»; в текущем коде `ItemUser` такой проверки не делает ([items.md](items.md)).
- **Items → Quests**: часть найденной `check_module_map.py` зависимости — совпадение имён (`ItemDefinition.ItemKind.Quest` и класс `Quest`), см. [items.md](items.md).
- **Lab** в карте расположен в `Diagnostics/` и `GunScript/`; файлы `ShotTable*`, `ExperimentProbes`, `IoProbe` разобраны в [weapons.md](weapons.md) и [diagnostics.md](diagnostics.md).
- Подсчёт папок: `Level` — 48 файлов (45 + 3 в `Level/Tutorial/`), `Editor` — 60.

## Как пользоваться путеводителем

- Нужно понять, **как работает функция игры** — начните со [scenarios.md](scenarios.md), затем переходите в разбор модуля.
- Нужно **изменить файл** — найдите его раздел (заголовок = имя файла) и прочитайте «Подводные камни» и «Используют»: там перечислены неочевидные связи.
- Нужно **добавить сцену, предмет или трек** — см. разделы `LevelUiTheme` (тема по имени сцены), `ItemCatalogTool` (каталог предметов для сохранений), `LevelMusic` (таблица `Tracks`), Build Settings (`LevelExitTool`, `check_repo.py`).
