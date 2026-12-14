# Core и ObjectPool: общие службы и пул объектов

[← К оглавлению](README.md) · Сценарии: [запуск и настройки](scenarios.md#1-запуск-игры-и-загрузка-конфигурации), [декали и пул](scenarios.md#3-оружие-стрельба-перезарядка-декали)

Папка `Assets/Game/Scripts/Core/`. На карте модулей это два модуля:

| Модуль | Файлы | Зависит от |
|---|---|---|
| **ObjectPool** | `IObjectPool.cs`, `BoundedPool.cs`, `LinkedPool.cs`, `ObjectPoolFactory.cs` | ни от чего (чистый C#) |
| **Core** | `CoroutineHost.cs`, `DebugGizmos.cs`, `GameSettings.cs`, `KeyBindings.cs`, `SaveGame.cs` | Diagnostics, Movement, Player, Items, UI, Quests, Level (это всё — `SaveGame`) |

Полная спецификация пула (ответственность, ошибки, решения) — [docs/modules/object-pool.md](../modules/object-pool.md), API — [object-pool-api.md](../modules/object-pool-api.md), решения — [ADR-002](../adr/ADR-002-decal-pool.md), [ADR-003](../adr/ADR-003-decal-pool-limit.md).

## Граф

```mermaid
graph LR
  subgraph ObjectPool
    IObjectPool["IObjectPool‹T› + PoolOverflow"]
    BoundedPool --> IObjectPool
    LinkedPool --> IObjectPool
    Factory["ObjectPoolFactory + PoolKind"] --> BoundedPool
    Factory --> LinkedPool
  end
  GameConfig["GameConfig (Config)"] -->|TryParse имени| Factory
  Weapon["Weapon (GunScript)"] -->|Create| Factory
  BulletHoles["BulletHoles (GunScript)"] -->|Get/Release| IObjectPool
  subgraph Core
    GameSettings
    KeyBindings
    SaveGame --> CoroutineHost
    DebugGizmos
  end
  MenuSettingsPage["MenuSettingsPage (UI)"] --> GameSettings
  MenuSettingsPage --> KeyBindings
  CameraPOV["CameraPOV, CameraBob, PlayerStatusEffects"] --> GameSettings
  Input["~30 скриптов ввода"] --> KeyBindings
  MainMenu["MainMenu, PauseMenu (UI)"] --> SaveGame
  SaveGame --> Level["CastleRun, CheckpointState, QuestKeys, SceneCarry, InventorySnapshot (Level)"]
  SaveGame --> Quests["GameFlags, QuestTracker (Quests)"]
  SaveGame --> LoadingScreen["LoadingScreen (UI)"]
  SaveGame --> Player["PlayerHealth, PlayerInputLock (Player)"]
```

---

## IObjectPool.cs

**Назначение.** Контракт пула с жёстким лимитом (модуль SP-1). Содержит `enum PoolOverflow { ReuseOldest, Fail }` и интерфейс `IObjectPool<T> where T : class`.

**Члены интерфейса.** `Capacity`, `CountActive`, `CountInactive`, `CountAll`, `CreatedTotal`, `Recycled`; `Get()`, `Release(item)`, `Prewarm(count)`, `IsActive(item)`.

**Правила (из XML-документации).**
- Инвариант: `CountActive + CountInactive == CountAll <= Capacity`.
- `Get()`: свободный объект (последний возвращённый) → новый, пока `CountAll < Capacity` → при исчерпании по политике: `ReuseOldest` забирает самый давно выданный (для него вызывается `onRelease`, `Recycled++`), `Fail` возвращает `null`. Для выданного объекта всегда вызывается `onGet`. Фабрика вернула `null` → `InvalidOperationException`.
- `Release(item)`: ошибки проверяются по порядку: `null` → `ArgumentNullException`; не из этого пула → `InvalidOperationException`; уже возвращён → `InvalidOperationException`. При ошибке состояние не меняется.
- Не потокобезопасен, только главный поток Unity. Пул владеет объектами: после `Release` или принудительного переиспользования ссылку держать нельзя.

## BoundedPool.cs

**Назначение.** Реализация без выделений памяти после прогрева. Свободные — `Stack<T>`, выданные — `Dictionary<T, long>` (объект → номер выдачи), все созданные — `HashSet<T>`. Все коллекции создаются сразу ёмкостью `Capacity`.

**Цена.** Поиск самого старого (`Oldest()`) — линейный проход по выданным, O(Capacity); `foreach` по `Dictionary` использует struct-энумератор, без аллокаций. Отсутствие аллокаций проверяет `BoundedPoolTests.SteadyState_GetRelease_DoesNotAllocate`.

## LinkedPool.cs

**Назначение.** Вторая реализация: порядок выдачи — `LinkedList<T>`, поэтому переиспользование самого старого — O(1) (`order.First`). Цена — новый `LinkedListNode<T>` на каждую выдачу (аллокация). Поведение то же; проверяется общим набором `ObjectPoolContractTests`.

## ObjectPoolFactory.cs

**Назначение.** Точка сборки — единственное место, которое знает реализации. `enum PoolKind { Bounded, Linked }`, `Create<T>(kind, create, capacity, overflow, onGet, onRelease)`, `TryParse(name, out kind)` (`"bounded"`/`"linked"` без учёта регистра).

**Используют:** `Weapon.SetupBulletHoles` (создание пула декалей), `GameConfig.TryParse` (ключ `decalPool`), тесты.

**Подводный камень.** Неизвестный `PoolKind` (например, приведённое число) → `ArgumentOutOfRangeException`; `TryParse` при неудаче возвращает `Bounded` и `false`.

---

## CoroutineHost.cs

**Назначение.** Невидимый объект `CoroutineHost` (`DontDestroyOnLoad`, `HideInHierarchy`), на котором статические системы запускают корутины: `CoroutineHost.Run(routine)`. Создаётся при первом вызове.

**Используют:** `SaveGame` (автосохранение и применение загрузки через 4 кадра), `InventorySnapshot`/`SceneCarry` (раскладка инвентаря в новой сцене).

## DebugGizmos.cs

**Назначение.** Флаг `DebugGizmos.Hidden`: в редакторе во время игры отладочные фигуры видны только в окне Scene (`SceneView.currentDrawingSceneView != null`), в сборке всегда скрыты. Используют `OnDrawGizmos` невидимых стен, зон событий и спавна, рельсов, радиусов атак (`EventZone`, `InvisibleWall`, `FurrySpawnZone`, `SkeletonSpawnZone`, `GrindRail`, `PlayerSlide`, `Sword`).

## GameSettings.cs

**Назначение.** Настройки игрока (страница SETTINGS меню), хранятся в `PlayerPrefs` с префиксом `bd.settings.`: `volume`, `sensitivity`, `invertY`, `fov`, `kick`.

**Члены.** Свойства `MasterVolume` (0..1, применяется к `AudioListener.volume`), `MouseSensitivity` (0.1..3), `InvertY`, `FieldOfView` (60..100), `CameraKick` (0..1); сеттеры `Set*` сразу сохраняют; `ResetToDefaults()`; чистые `Clamp*` (NaN → значение по умолчанию); событие `Changed`. Загрузка — `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] Init()`.

**Используют:** `MenuSettingsPage` (UI), `CameraPOV` (чувствительность, инверсия, отдача), `CameraBob` (сила качания), `PlayerStatusEffects` (базовый FOV). Тест — `GameSettingsTests`.

**Подводный камень.** `Load()` не вызывает `Changed`; подписчики должны прочитать значения сами при включении.

## KeyBindings.cs

**Назначение.** Переназначаемые клавиши (страница CONTROLS). `enum Act` — 16 действий: `Forward, Back, Left, Right, Jump, Sprint, Slide, Interact, Attack, Aim, Reload, Pump, View, Journal, ItemWheel, Skate`; таблица `All` с подписью и клавишей по умолчанию. Хранение — `PlayerPrefs` `bd.keys.<Act>`.

**Главная идея — `Map(KeyCode)`.** Скрипты по-прежнему держат в полях клавиши по умолчанию (`useKey = E`, `fireKey = Mouse0`) и спрашивают `Input.GetKeyDown(KeyBindings.Map(fireKey))`. `Map` возвращает клавишу, назначенную сейчас на действие, у которого эта клавиша по умолчанию. Клавиши не из таблицы (Esc, Z/X в йоге, F11) не меняются.

**Остальные члены.** `Key(act)`, `Default(act)`, `Of(act)`, `ActOfDefault(key)`, `Down/Held/Up(act)`, оси `Horizontal()/Vertical()` (стрелки работают всегда), `Rebind(act, key)` (занятая клавиша меняется местами, возвращается действие, которому досталась старая), `ResetToDefaults()`, `IsDefault()`, `Bindable(key)` (не `None`, не Esc, не джойстик), `Candidates()` (что ждёт страница при назначении), `Glyph(key)` (имя картинки в `Resources/UI/Hud/Keys`, их рисует `tools/sprites/key_glyphs.py`), `Name(key)`, событие `Changed`.

**Используют:** около 30 скриптов ввода — `KnightMovement`, `Weapon`, `Sword`, `RifleControls`, `Inventory`, `ItemWheel`, `SkaterController`, `SkateSummoner`, `ThirdPersonCamera`, `DialogueBox`, `DialogueNpc`, двери и рычаги уровней, `KeyText` (подсказки), `MenuSettingsPage`. Тест — `KeyBindingsTests`.

**Подводный камень.** `FixDuplicates()` после загрузки: два действия с одной клавишей → второму возвращается его клавиша по умолчанию; если и после этого есть повтор — сброс всего. Код, который читает `Input.GetKey*` с константой и без `Map`, переназначение не увидит.

## SaveGame.cs

**Назначение.** Сохранения: три слота (`SlotCount = 3`), файл `persistentDataPath/saves/slotN.json` (`JsonUtility`), `Version = 1`.

**Что в файле (`Data`).** `scene`, позиция и `yaw`, `health`, слоты инвентаря и патроны (`SavedSlot`, `SavedAmmo` через `InventorySnapshot`), флаги сюжета (`GameFlags.All`), ключи (`QuestKeys.All`), выбранное задание (`QuestTracker.Tracked`), `savedAt`. Журнал заданий не хранится — его пересчитывает `QuestDirector` по флагам.

**Операции.**
- `NewGame(slot)` → `ResetWorld()` (чистит `GameFlags`, `QuestKeys`, `CheckpointState`, `SceneCarry`, `QuestTracker`) и запоминает слот.
- `CanSave(out why)` — нельзя в `MainMenu` и `Tutorial` (`NoSave`), без игрока, мёртвым, во время перехода (`SceneTransition.Busy`, `LoadingScreen.Loading`).
- `Capture()` → `Data` из текущей сцены; `Save(slot)` → `Write(slot, data)` (сначала `.tmp`, потом замена — оборванная запись не портит старый файл).
- `Load(slot)` → `LoadingScreen.Load(scene)`, затем `Apply(d)`: флаги, ключи, задание — сразу; инвентарь и здоровье — через `SceneCarry.Set(...)`; позиция — `pending`.
- `OnSceneLoaded` (подписка в `ResetOnStart`, `SubsystemRegistration`): через `CoroutineHost.Run(AfterLoad(...))` и 4 кадра либо ставит игрока на сохранённое место (`CastleRun.Move`), либо делает **автосохранение** при входе в новую сцену.
- `Peek`, `Exists`, `Delete`, `PathOf`; для тестов `FolderOverride`, счётчики `Saves`/`Loads`, `LastError`.

**Используют:** `MainMenu` (слоты SAVE I/II/III), `PauseMenu` (QUICK SAVE / QUICK LOAD).

**Подводные камни.**
- В `Lvl3_Bridge` и `Lvl3_Tower` (`SceneStartOnly`, сцены с роликами и погоней) позиция не восстанавливается — игрок встаёт в начало сцены.
- Задержка в 4 кадра — расчёт на то, что сцена успела поставить игрока и разложить `SceneCarry`. Если сцена делает это позже, позиция будет перезаписана.
- Ошибка записи пишется `Debug.LogWarning("[BeerAndDragon] …")`, а не `GameLog.Warn` — в журнале она без тега `[WARN][…]`.
- Сообщения `CanSave` — на английском: они выводятся в интерфейсе паузы.
