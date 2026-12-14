# Quests: флаги сюжета, книга и журнал заданий, мишура к цели

[← К оглавлению](README.md) · Сценарий: [уровни и квесты, UI и пауза](scenarios.md#5-уровни-и-квесты-ui-и-пауза)

Папка `Assets/Game/Scripts/Quests/`, модуль **Quests** (6 файлов). Состояние сюжета — **флаги** (`GameFlags`) и **ключи** (`QuestKeys`, лежит в Level). Задания не хранятся отдельно: `QuestBook` описывает их как функции от флагов, а `QuestDirector` пересчитывает журнал `QuestLog` при каждом изменении.

## Граф

```mermaid
graph TD
  Dialogue["Dialogue.Line.setFlag, DialogueBox talked_* (Dialogue)"] -->|Set| GameFlags
  Level["события уровней: TicketBooth, BridgeRun, CastleLever, KeyPickup… (Level)"] -->|Set / QuestKeys.Add| GameFlags
  GameFlags -->|Changed| QuestDirector
  QuestKeys["QuestKeys (Level)"] -->|Changed| QuestDirector
  QuestDirector -->|visited_сцена| GameFlags
  QuestDirector -->|Sync| QuestBook
  QuestBook -->|start, step, done, failed| GameFlags
  QuestBook -->|Put, SetStatus, Remove| QuestLog
  QuestDirector -->|Message| HudMessages["HudMessages (Items)"]
  QuestLog -->|Changed| UI["InventoryPaper, GameHUD (UI)"]
  InventoryPaper["InventoryPaper (UI, J)"] -->|Toggle| QuestTracker
  QuestTracker -->|Tracked| QuestGuide
  QuestGuide -->|Entry.target| QuestBook
  SaveGame["SaveGame (Core)"] -->|All, Tracked| GameFlags
  SaveGame --> QuestTracker
```

---

## GameFlags.cs

**Назначение.** Флаги сюжета («Арлекино обиделся», «друзья освободились»…): одни на всю игру, переживают смену сцен, новая игра — пустые. Статический `HashSet<string>`.

**API.** `Has(flag)`, `Set(list)` (через запятую; `true`, если что-то добавилось), `Unset(flag)`, `Clear()`, `All`, `Check(condition)` — «a,b,!c»: все без `!` должны стоять, с `!` — отсутствовать, пустое условие — да. Событие **`Changed(string)`**.

**Ставят:** реплики диалогов (`Dialogue.Line.setFlag`), `DialogueBox` (`talked_<диалог>`), `QuestDirector` (`visited_<сцена>`), сюжетные скрипты уровней и боссов. **Читают:** `Dialogue` (`condition`), `DialogueNpc` (`requiredFlag`), `QuestBook`, `LevelMusic`, `SceneEntrance`, `SkateSummoner` (`skate_unlocked`), `HarlequinMood`, `YogaClass`, `CheckpointState`, `SaveGame`. Тесты — `QuestLogTests`, `Level2Tests`, `Lvl2StoryTests`.

## QuestBook.cs

**Назначение.** Книга сюжетных заданий — таблица `Entry[] All`. У каждой записи: `id`, `title`, уровень `LevelUiStyle level` (из `UI/LevelUiTheme.cs`), делегаты `start`, `done`, `failed` (`Func<bool>`), `step` (`Func<string>` — текст шага), `target` (`Func<Vector3?>` — куда вести мишуру в текущей сцене), `doneText`, `failedText`; `Status`, `Text(status)`.

**Как считается.** По флагам, ключам (`QuestKeys`), `talked_*`, `visited_*` и состоянию объектов сцены (например, `TicketBooth`, `BridgePhone`, `CastleLever`, `PigBoss`, `WendigoBoss` — их ищет через `FindFirstObjectByType`). `Sync(QuestLog)` приводит журнал в соответствие и возвращает список `Change` (`enum ChangeKind { Taken, Updated, Completed, Failed }`); `Message(change)` — текст для угла экрана. Вспомогательный статический класс `Where` — хелперы для `target` (например, `Where.First(...)` — первая известная точка из нескольких).

**Константы.** `TalkedPrefix = "talked_"`, `VisitedPrefix = "visited_"`, `Talked(name)`, `Visited(scene)`, флаги поезда `lvl2_train_waiting`, `lvl2_train_boarded`.

**Новое задание** — дописать строку в `All` (так сказано в комментарии).

**Подводный камень.** Из-за поиска объектов Level и Boss этот файл создаёт циклы Quests ↔ Level, Quests ↔ Boss на карте модулей. Делегаты `start`/`done` вызываются при каждом `Sync`; тяжёлый поиск в них сказывается на кадре пересчёта.

## QuestLog.cs

**Назначение.** Модель журнала заданий. Три типа: `enum QuestStatus { Active, Completed, Failed }`, класс `Quest` (`id`, `title`, `description`, `status`, `level`) и `QuestLog`.

**`QuestLog`.** Один на всю игру: `QuestLog.Current` (ленивый синглтон, не `MonoBehaviour`). `Add`, `Find`, `Contains`, `SetStatus`, `Put` (добавить или обновить), `Remove`, `Clear`, `Quests`, `Count`, событие `Changed`, статическое `VisibleOn(quest, level)` — бумажка уровня показывает задания своего уровня и общие (`LevelUiStyle.Default`).

**Используют:** `QuestBook`, `QuestDirector`, `QuestGuide`, `InventoryPaper` и `GameHUD` (UI), `PigBossFight`, `Level2Tool`, тесты `QuestLogTests`.

## QuestDirector.cs

**Назначение.** Ведёт журнал по книге. Создаётся сам: `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`, живёт между сценами (`Instance`).

**Что делает.** При входе в сцену ставит `visited_<сцена>`; на `GameFlags.Changed` и `QuestKeys.Changed` откладывает пересчёт **в конец кадра** (`QuestBook.Sync`, счётчик `Syncs`); новые/изменённые задания — сообщение через `HudMessages`, в первый раз с подсказкой `TabHint` «J — задания» (кнопка картинкой через `KeyText`). `SyncNow()` — пересчитать сразу. Сообщения копятся в `Pending` и показываются, только когда на экране есть `GameHUD` и не виден экран загрузки (`LoadingScreen.Visible`).

## QuestTracker.cs

Какое задание выбрано в журнале (клик по названию): `Tracked`, `IsTracked(id)`, `Track(id)`, `Toggle(id)`, `Clear()`, событие `Changed`. Одно на игру, попадает в сохранение. Выполнено или провалено — выбор снимает `QuestGuide`.

## QuestGuide.cs

**Назначение.** Подсказка «куда идти»: полупрозрачная жёлтая мишура от игрока к цели выбранного задания (`QuestBook.Entry.target`). Путь по NavMesh, если он есть (иначе напрямую), точки ложатся на землю, длина до `maxLength`, пересчёт каждые `refresh` секунд. Вид — `enum Look { Ribbon, Garland, Pompoms }`, по умолчанию `Pompoms` (статическое `Style`). Сверху — название задания или «цель в другом месте». Нет мишуры в разговоре (`DialogueBox.IsOpen`), в кат-сценах (`CutscenePlayer`), во время перехода (`SceneTransition`).

**Создаётся сам** (`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`, `Instance`, между сценами). Текстуры рисуются кодом (`Tinsel`, `Pompom`), прозрачность — `ItemUser.SetupTransparent`. Свойства для проверок: `Visible`, `Target`, `PathLength`, `OnNavMesh`, `Points`, `ForceRefresh()`.
