# Dialogue: разговоры с NPC и мини-игра йоги

[← К оглавлению](README.md) · Сценарий: [уровни и квесты, UI и пауза](scenarios.md#5-уровни-и-квесты-ui-и-пауза)

Папка `Assets/Game/Scripts/Dialogue/`, модуль **Dialogue** (10 файлов). Диалог — ассет `Dialogue` (ScriptableObject); NPC — `DialogueNpc` (картинка-билборд); окно — `DialogueBox` (одно на сцену, строится кодом); постановка камеры — `DialogueStage`. Здесь же сюжетные компоненты Lvl2: Арлекино (`HarlequinMood`) и класс йоги (`YogaClass`, `YogaFriend`, `YogaMiniGame`, `YogaRhythm`).

## Последовательность разговора

```mermaid
sequenceDiagram
  participant P as Игрок (E)
  participant N as DialogueNpc
  participant B as DialogueBox
  participant R as DialogueRunner
  participant S as DialogueStage
  participant F as GameFlags
  participant T as SceneTransition
  P->>N: E рядом (PlayerReach), не Locked
  N->>N: враги ближе enemyRadius? → OpenScream
  N->>N: IDialogueTalkHook.OnTalk (HarlequinMood может перехватить)
  N->>B: Open(dialogue, npc) или OpenScream
  B->>B: timeScale = 0, PlayerInputLock, KnightMovement.enabled = false, HUD спрятан
  B->>R: начало: первая реплика с выполненным condition
  B->>F: talked_<диалог>
  loop реплики
    R-->>B: Current (текст, voice, choices)
    B->>F: setFlag
    B->>S: Show(line): cameraShot / picture
    P->>B: Space/E/клик, 1..9, W/S+Enter
    B->>R: Next / Choose
  end
  alt у реплики или ответа loadScene
    B->>T: SceneTransition (затемнение, cutscene)
  else конец
    B->>S: End()
    B->>B: вернуть timeScale, управление, HUD
  end
```

## Граф зависимостей

```mermaid
graph TD
  DialogueNpc --> DialogueBox
  DialogueNpc -->|requiredFlag| GameFlags["GameFlags (Quests)"]
  DialogueNpc -->|враги рядом| Enemies["SkeletonAI, SkeletonCreep, FurryEnemy (Enemies)"]
  DialogueNpc --> PlayerReach["PlayerReach (Level)"]
  DialogueBox --> Dialogue
  DialogueBox --> DialogueStage
  DialogueBox -->|loadScene| SceneTransition["SceneTransition (Level)"]
  DialogueBox --> QuestBook["QuestBook: talked_ (Quests)"]
  DialogueBox --> KeyText["KeyText (UI)"]
  DialogueStage --> DialogueCameraShot
  DialogueStage -->|Yaw, Pitch| CameraPOV["CameraPOV (MainKnight)"]
  HarlequinMood -.IDialogueTalkHook.-> DialogueNpc
  HarlequinMood -->|грамота| Inventory["Inventory (Items)"]
  YogaClass --> YogaMiniGame
  YogaClass --> YogaFriend
  YogaMiniGame --> YogaRhythm
  YogaMiniGame -->|exercising| KnightAnimator["KnightAnimator (Player)"]
  YogaMiniGame --> LevelMusic["LevelMusic (Level)"]
```

---

## Dialogue.cs

**Назначение.** Ассет диалога (`[CreateAssetMenu("BeerAndDragon/Dialogue")]`) и его исполнитель. В файле: `Dialogue` с вложенными `Line` и `Choice`, и класс `DialogueRunner`.

**`Line`.** `id`, `speaker` (кто говорит, если не NPC, например «Ты»), `text`, `voice` (нет — бормотание-заглушка), `choices` или `next` (пусто — конец), `loadScene` + `cutscene` (после реплики загрузить сцену с видео — через `SceneTransition`), `cameraShot` + `picture` (постановка `DialogueStage`), `condition` (с какой реплики начинать по `GameFlags.Check`), `setFlag` (флаги при показе). **`Choice`**: `text`, `next`, `loadScene`, `cutscene`.

**`DialogueRunner`.** Ходит по репликам: начало — первая реплика с выполненным условием (иначе первая без условия), `Current`, `Finished`, переходы по `next` и выбору. Посреди разговора условия не мешают.

**Голоса** подставляет Tools › BeerAndDragon › Build Dialogue NPC (`NpcSetupTool`) из `Sounds/Dialogue/<имя диалога>/<id реплики>`. Тесты — `DialogueTests`, `CorridorTests`, `Lvl2StoryTests`.

## DialogueNpc.cs

**Назначение.** NPC-картинка, с которой можно поговорить. В файле также интерфейс **`IDialogueTalkHook { bool OnTalk(DialogueNpc npc); }`** — компонент на NPC может перехватить разговор (`true` — окно не открывать).

**Поведение.** Картинка (`sprite`) повёрнута к камере вокруг вертикали и «дышит»; игрок ближе `talkDistance` и смотрит на NPC (`PlayerReach`) — подсказка `promptText` «[E] Поговорить»; E (`KeyBindings.Map(talkKey)`) — разговор. Живые враги ближе `enemyRadius` → вместо разговора крик `screamText`. `silent` — говорить больше нельзя; `requiredFlag` — только при выполненном условии, иначе `lockedPrompt`. Пока говорит — качается (`SetTalking`, время реальное). `Locked`, `Talking`.

**Используют:** `DialogueBox`, `DialogueStage`, `QuestBook`, `HarlequinMood`, `YogaClass`, `TicketBooth`, `TetoPrincess`, `BridgeCallout`, `CorridorReturn`, редакторные `NpcSetupTool`, `Level2Tool`, `Level3Tool`.

## DialogueBox.cs

**Назначение.** Окно разговора — одно на сцену, создаётся при первом разговоре или подсказке (`Get()`, `Instance`, статический `IsOpen`).

**Что делает при открытии.** Игра замирает (`Time.timeScale = 0`, звуки на паузе, а фоновая музыка уровня — 2D-звук по кругу — играет дальше, см. `MusicKept`), управление и оружие заблокированы (`PlayerInputLock`, `KnightMovement.enabled = false`), курсор свободен, HUD прячется; пауза (Esc), журнал (J), колесо (Tab) не открываются. Реплика печатается по буквам (`charsPerSecond`), голос или бормотание (`blipEvery`, `playerVoicePitch`). Space/Enter/E/клик — допечатать, затем дальше; ответы — 1..9, W/S или стрелки + Enter, мышь (Space и E ответ не выбирают). `OpenScream` — одна реплика-крик, закрывается сама через `screamHold`. `RequestPrompt(text)` — подсказка внизу экрана (ей пользуются двери, рычаги, кнопки уровней).

**Флаги.** В `Open(dialogue, speaker)` ставит `talked_<диалог>` (`GameFlags.Set(QuestBook.Talked(dialogue.name))`), при показе реплики — её `setFlag`. При закрытии возвращает прежние `Time.timeScale` и `PlayerInputLock.Locked` (запоминает их при открытии).

**Используют:** NPC и почти все интерактивные объекты уровней (`ExitDoor`, `ButtonDoor`, `CastleLever`, `MazeButton`, `BridgePhone`, `TicketBooth`, `BossExitDoor`…), `Inventory`, `ItemWheel`, `PauseMenu`, `SkateSummoner`, `QuestGuide` (проверяют `IsOpen`).

**Подводный камень.** Разговор держит `timeScale = 0`, поэтому всё, что должно двигаться в разговоре (качание NPC, йога друзей, камера `DialogueStage`), считает по `Time.unscaledDeltaTime`.

## DialogueStage.cs

Постановка (живёт на окне `DialogueBox`, `[DefaultExecutionOrder(1000)]` — поверх скриптов, двигающих камеру). `Focus(target)` — взгляд плавно наводится на лицо NPC через `CameraPOV.Yaw/Pitch` и после разговора остаётся (без рывка). `Show(line)`: `cameraShot` — камера улетает на точку `DialogueCameraShot` (на время прячет оружие у камеры — `ViewModelHidden`), `picture` — фотокарточка сверху. `End()` — всё на место. Время реальное.

## DialogueCameraShot.cs

Точка обзора для реплики (`Dialogue.Line.cameraShot = id`): положение и поворот объекта. `Find(id)`. В окне Scene — голубая пирамидка. Ставит `Level2Tool`.

## HarlequinMood.cs

Арлекино (Lvl2), реализует `IDialogueTalkHook`. Флаги: `harlequin_asked` → задание «Позвать друзей Арлекино»; `harlequin_insulted` → в инвентарь грамота «Почётный идиот» (`SpecialItemReveal`), разговор начинается с «ПШЁЛ ОТСЮДА!», а после `kickAfter` попыток он пинает игрока (`Kick()`: урон `kickDamage`, отброс на `kickDistance`); `yoga_done` → окна дома светятся, Арлекино прыгает, задание «Вечеринка у Арлекино», вход в дом открыт; `harlequin_party` → NPC молчит. Чистые функции `ShouldKick`, `PartyColor`, `KickTarget`. Тест — `Lvl2StoryTests`.

## YogaClass.cs

Класс йоги на Lvl2. Флаг `yoga_mat_ready` — коврик игрока светится; игрок встал на него (`OnMat`) → `Begin()` → `YogaMiniGame`. Доиграл с любым счётом → `yoga_done`, +`healthBonus` к здоровью и максимуму (`AddHealth`), надпись через `ScreenCaption`; друзья уходят (`FriendsLeave`). Погиб посреди игры — коврик ждёт снова. `Playing`, `LastScore`, `MatActive`. Тест — `YogaClassTests`.

## YogaFriend.cs

Друг Арлекино на занятии: билборд как у `DialogueNpc`, но без разговора. Поза `enum Pose` (дыхание, наклон, стойка на голове, левитация, скрутка, тянется вверх), общее дыхание `BreathPeriod = 6 с` в реальном времени. E рядом — надпись `busyText` «Невозможно отвлечь от глубокой йоги»; откликается ближайший (`Nearest`). Чистая `Evaluate(...)`.

## YogaMiniGame.cs

Ритм-мини-игра на коврике (897 строк): камера улетает и смотрит на рыцаря со стороны, рыцарь принимает асаны (`KnightAnimator.exercising`), поверх мира — круги со сжимающимися кольцами и тянулки; ЛКМ, Z или X; «SCORE n/10000», лимон с шутками (`jokes`, `hindi`, `praise`). Фоновое «ОМ», щелчки попадания. Время игровое (Esc ставит на паузу), HUD спрятан, ходьба выключена. Конец — `onDone(очки)`, смерть игрока — `onDone(-1)`. `autoPlay` — для проверок. `[DefaultExecutionOrder(1000)]`. Правила — `YogaRhythm`.

**Подводный камень.** Z и X читаются напрямую, не через `KeyBindings` (это отмечено и в `KeyBindings.cs`).

## YogaRhythm.cs

Правила мини-игры без картинок (тесты `YogaRhythmTests`): `struct Note { time, pos, number, slider, ctrl, end, length }` (тянулка — кривая Безье), окна оценки `PerfectWindow = 0.07`, `GoodWindow = 0.15`, `MehWindow = 0.25`, `ReleaseGrace`, цель `Goal = 10000`, `ComboCap = 10` (дальше очки двойные); `enum Grade`; `Score`, `Combo`, `MaxCombo`, `Hits`, `Next`.
