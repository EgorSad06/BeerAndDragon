# Level: переходы между сценами, сюжет уровней, окружение

[← К оглавлению](README.md)

Папка `Assets/Game/Scripts/Level/` (+ подпапка `Tutorial/`), модуль **Level** — 48 файлов, ~6,9 тыс. строк. Это «клей» сюжета: двери и входы, перенос инвентаря между сценами, затемнения и переходы, сюжетные режиссёры конкретных уровней, атмосферные скрипты (туман, небо, музыка). По подсчёту ссылок Level больше всего зависит от Player (~42 ссылки) и UI (~28), а его самый используемый класс — `PlayerReach` (более 30 пользователей во всех модулях).

Почти все объекты уровней в сценах расставляют редакторные инструменты (`Level2Tool`, `Level3Tool`, `CorridorTool`, `BoomboxLevelTool`, `TutorialTool`, `LevelExitTool`… — см. [editor-tools.md](editor-tools.md)); поэтому многие скрипты здесь — данные + поведение без ручной настройки в инспекторе.

Связанный сценарий: [уровни и квесты, UI и пауза](scenarios.md#5-уровни-и-квесты-ui-и-пауза).

## Маршрут игрока по сценам

Построен по сериализованным полям сцен и ассетов (`targetScene`, `nextScene`, `loadScene`, `gameScene`) и константам в коде:

```mermaid
graph LR
  MainMenu -->|"новая игра (MainMenu.tutorialScene)"| Tutorial
  MainMenu -.->|"нет Tutorial в сборке: gameScene"| SampleScene
  MainMenu -->|"слот занят: SaveGame.Load"| Any["сцена из сохранения"]
  Tutorial -->|"TutorialDirector: LoadingScreen.Load, DontCarry"| Lvl1
  Lvl1 -->|"ExitDoor (ключ lvl1_exit)"| Lvl2_Corridor
  Lvl2_Corridor -->|"диалог Npc_Cat: loadScene Lvl2 (SceneTransition)"| Lvl2
  Lvl2 <-->|"SceneEntrance / BossExitDoor"| Lvl2_Boombox
  Lvl2 -->|"TicketBooth: поезд, SceneTransition"| Lvl2_Corridor
  Lvl2_Corridor -->|"ExitDoor (CorridorReturn открыл)"| Lvl3
  Lvl3 -->|"CastleRun.endDoor: SceneTransition"| Lvl3_Bridge
  Lvl3_Bridge -->|"BridgeRun.EnterTower: ScreenFade + LoadScene"| Lvl3_Tower
  Lvl3_Tower -->|"победа над Вендиго"| Ending["EndingScreen (Boss)"]
```

`SampleScene` — тестовая сцена разработки (стартовая цель пробы `-decalProbe`, см. [diagnostics.md](diagnostics.md)).

## Три способа сменить сцену

| Способ | Кто зовёт | Что делает | Перенос инвентаря |
|---|---|---|---|
| `LoadingScreen.Load(scene)` ([ui.md](ui.md#loadingscreencs)) | `ExitDoor`, `TutorialDirector`, меню, пауза, смерть | экран загрузки → `LoadSceneAsync` → `Settle` → убрать | `SceneCarry.Capture` |
| `SceneTransition.Load(scene, video)` | `DialogueBox` (реплика с `loadScene`), `SceneEntrance`, `TicketBooth`, `CastleRun`, `CorridorReturn`, `QuestGuide`, `SaveGame` | спираль-воронка, необязательное видео, предзагрузка с `allowSceneActivation = false` | `SceneCarry.Capture` |
| `ScreenFade.Run(onBlack)` + `SceneManager.LoadScene` | `BridgeRun.EnterTower` | затемнение внутри сцены, в темноте — действие | `SceneCarry.Save` вручную |

```mermaid
sequenceDiagram
  participant Src as Источник (дверь, диалог)
  participant ST as SceneTransition
  participant SC as SceneCarry
  participant LS as LoadingScreen
  participant New as Новая сцена
  Src->>ST: Load(scene, video?)
  ST->>SC: Capture(scene)
  ST->>ST: Busy=true, PlayerInputLock.Locked=true, LevelMusic.FadeOutAll
  ST->>ST: Preload: LoadSceneAsync, allowSceneActivation=false
  ST->>ST: кадр игры закручивается в воронку (видео, если есть)
  ST->>LS: Show(0.2)
  ST->>New: allowSceneActivation = true
  New-->>SC: sceneLoaded
  SC->>SC: ApplyLater: кадр спустя CheckpointState.Restore или Restore(snapshot)
  ST->>LS: Settle(), Hide(0.3)
  ST->>ST: первый кадр раскручивается, Locked=false, Busy=false
```

---

## Инфраструктура переходов и состояния

### InventorySnapshot.cs

Файл содержит **пять** типов:

- `InventorySnapshot` — снимок предметов по слотам и патронов каждого оружия (`Slot`, `Rounds`): `Capture(inv)`, `Apply(inv)` (оружие, которое есть в руках, но нет в снимке, остаётся), `CountOf(item)`, `Write(outSlots, outAmmo)` / `Read(...)` — сериализация для сохранения.
- `SavedSlot`, `SavedAmmo` — `[Serializable]` классы для JSON сохранения (`SaveGame`).
- `SceneCarry` (статический) — «что взять с собой в следующую сцену»: предметы, патроны, здоровье. Ключевая логика:
  - `Capture(scene)` — перед переходом; пропускает перезагрузку **той же** сцены (смерть → остаётся снимок входа) и мёртвого игрока; при `DontCarry` очищает снимок (выход из сна-обучения);
  - `Save(inv, scene)` / `Set(snapshot, hp, scene)` — явно (мост → башня; загрузка сохранения);
  - подписка на `SceneManager.sceneLoaded` (в `SubsystemRegistration`) → корутина `ApplyLater` через `CoroutineHost` **кадром позже** (инвентарь уже выдал стартовый набор): сначала `CheckpointState.Restore` (сохранение у двери замка важнее), иначе `Restore(inv, scene)`;
  - здоровье переносится только при первом приходе (`arrivals == 0`); после смерти — полное, «иначе можно застрять с 5 HP»;
  - `appliedThisLoad` — за одну загрузку раскладывается один раз (сцены с `WeaponGift` зовут `Restore` сами в нужный момент).

Пользователи: `LoadingScreen`, `SceneTransition`, `SaveGame`, `CheckpointState`, `CastleRun`, `BridgeRun`, `TowerRoof`, `TutorialDirector`, `EndingScreen`.

**Подводные камни.** Порядок «кадром позже» — неявный контракт с `Inventory.Start`: если инвентарь начнёт выдавать стартовый набор позже (корутиной), снимок будет перетёрт. Сравнение сцены — по имени (`toScene == scene.name`). `DontCarry` сбрасывается на любой загрузке `Single`.

### CheckpointState.cs

Статическое «сохранение у двери» секции замка: `Save(inv, checkpointFlag)` хранит `InventorySnapshot` + флаг + сцену, `Restore(inv)` применяет, только если активна та же сцена и `GameFlags.Has(flag)` (новая игра чистит флаги — снимок тогда не применяется). `HasSave`, `Clear()`; сброс в `SubsystemRegistration`. Пишет `CastleSection`, читают `SceneCarry.ApplyLater`, `CastleRun`, `SaveGame`.

### QuestKeys.cs

Статическое множество подобранных ключей по id (`"lvl1_exit"`, `"lvl2_music"`…): `Has`, `Add` (событие `Changed(id)` только при новом ключе), `All`, `Clear` (событие `Changed(null)`). Сброс статики и **подписчиков** (`Changed = null`) в `RuntimeInitializeOnLoadMethod`. Подписчик — `QuestDirector` (помечает журнал «грязным»). Попадает в сохранение (`SaveGame`). Тесты — `LevelExitTests`, `QuestLogTests`.

### PlayerReach.cs

Статическая проверка «игрок может взаимодействовать с точкой»: `CanReach(point, distance)` = не `PlayerInputLock.Locked`, не `PauseMenu.IsPaused`, не `DialogueBox.IsOpen`; игрок жив; по горизонтали ближе `distance`; и смотрит в сторону точки (скалярное произведение > 0,5) — вплотную (< 1,2 м) смотреть не нужно. Камера — `FurryEnemy.ViewCamera()`. Свойство `Player` кэширует `PlayerHealth`, повторный поиск — не чаще раза в 0,5 с.

**Подводный камень.** Класс лежит в Level, но используется Boss, Enemies, Dialogue, Skate, UI — это одна из причин циклов на карте модулей. «Камера взгляда» берётся из `FurryEnemy` (Enemies) — исторически там появился первый общий поиск камеры; многие скрипты Level зависят от Enemies только из-за этого метода.

### SceneTransition.cs

Переход «спиралью» (шейдер `Resources/UI/Transition/Swirl`), 346 строк. `Load(scene, cutscene)` запоминает `LastScene`, при `Busy` выходит, делает `SceneCarry.Capture`, создаёт `DontDestroyOnLoad`-канву (порядок 500) и корутину `Run`:

1. `Busy = true`, `PlayerInputLock.Locked = true`, `LevelMusic.FadeOutAll(SwirlIn)`;
2. `Preload(scene)` — `LoadSceneAsync` с `allowSceneActivation = false` (нет сцены в Build Settings → `null`);
3. кадр камеры (`CaptureView`) закручивается в воронку; если есть видео — `VideoPlayer` в `RenderTexture`, по бокам радужные надписи `LeftCaption/RightCaption` (`RainbowText`); пропуск — Space/Enter/E/Esc или `SkipVideo()`;
4. `LoadingScreen.Show` → активация сцены → `LoadingScreen.Settle()`; сцены нет → `Debug.LogError` и `HudMessages.Post("Уровень ... ещё не готов")`;
5. первый кадр новой сцены раскручивается из воронки, `LoadingScreen.Hide`, `Locked = false`, `Busy = false`, объект уничтожается.

`OnDestroy` при прерванном переходе снимает `Busy` и `Locked`. Статика сбрасывается в `SubsystemRegistration`.

**Подводный камень.** Ошибка «сцены нет в сборке» пишется через `Debug.LogError` с префиксом `[BeerAndDragon]`, а не через `GameLog` — формат строки отличается от `[ERROR][area]`. В логе она всё равно окажется (`GameLog` перехватывает `Application.logMessageReceivedThreaded`), а смоук-проход `DiagnosticsRunner` посчитает её ошибкой (`LogType.Error`).

### ScreenFade.cs

Одно затемнение на сцену (создаётся само): `Run(onBlack, fadeOut, hold, fadeIn)` — темнеет, в темноте вызывает `onBlack`, светлеет. Время реальное. `Busy`, `Alpha`. Пользователи: `CastleRun` (перенос в замок), `BridgeRun`, `LarpArtillery`, `TowerRoof`, `WendigoFight`.

### SceneEntrance.cs

Неоновый куб «Вход»: игрок зашёл в границы куба (+`reach`) → `SceneTransition.Load(targetScene)`; сцены нет, но есть `UnityEvent entered` — вызывается он (дом Арлекино: вечеринка в той же сцене); ни того ни другого — запись в лог. `requiredFlag` — условие `GameFlags.Check("a,b,!c")`, пока не выполнено — куб погашен и не пускает. `returnToEntrance` — запомнить `SceneArrival.From`, чтобы при возвращении игрок появился у этого входа. Свет `glow` пульсирует. Тесты — `Level2Tests`, `Lvl2StoryTests`.

### SceneArrival.cs

Статический класс «вернуться к входу»: `From` — имя сцены, откуда ушли; `FindSpot(entrance, prefer, groundLift, out spot, out facing)` выбирает одну из 8 сторон вокруг куба — свободную, на земле, не отгороженную и ближайшую к обычному старту. `[BeforeSceneLoad] Hook` подписывается на `sceneLoaded`: если `From` задан и загрузка `Single` — создаёт объект с `SceneArrivalPlacer` (`from = From`). `LastPlaced` — для тестов.

### SceneArrivalPlacer.cs

Короткоживущий `MonoBehaviour` (два кадра после загрузки): находит `SceneEntrance`, ведущий в `from`, ставит игрока (`PlayerHealth`) в найденную точку и поворачивает камеру (`CameraPOV`).

### ExitDoor.cs

Дверь на другой уровень. Игрок рядом (`PlayerReach`) и жмёт E (`KeyBindings`): есть ключ `QuestKeys.Has(keyId)` — створка `hinge` распахивается, через `openTime` → `LoadingScreen.Load(targetScene)`; нет — `HudMessages` «Заперто» (`lockedPrompt` пустой — молчит). Значения по умолчанию: `keyId = "lvl1_exit"`, `targetScene = "Lvl2_Corridor"` (так и стоит в префабе `Prefabs/Level/ExitDoor.prefab`). Тест — `LevelExitTests`.

### KeyPickup.cs

Ключ на земле (`SphereCollider`-триггер): крутится и покачивается; игрок вошёл — `Collect()`: `QuestKeys.Add(keyId)`, сообщение в HUD, звук, объект пропадает. Ставит `LevelExitTool`.

### WeaponGift.cs

Статический `Give(inv, prefab, item, equip, silent)`: выдать огнестрел посреди уровня. Копия префаба создаётся **в выключенном родителе** под `WeaponSwitcher`, ссылки (камера, тело, звук, вспышка, `BulletHoles`) копируются с уже имеющегося огнестрела, потом родитель включается — так `Weapon.Awake` видит их сразу. Предмет кладётся в `Inventory`. Пользователи: `BridgeCallout`, `BridgeRun`, `TowerRoof` (АК-47).

### LevelMusic.cs

Фоновая музыка уровней, ставится сама: `[AfterSceneLoad] Install` подписывается на `sceneLoaded` и берёт трек сцены из таблицы `Tracks` (`Resources/Music/<имя>`). Громкость трека подобрана под `TargetRms`. Особые случаи: Lvl2 — грустный/весёлый фон по флагу `lvl2_music_fixed` (смена — кроссфейдом), Lvl2_Boombox — затихает на арене (`BossArena.Inside`), Lvl3 — «горящий замок», ветер (`Wind`) вторым слоем на мосту и крыше. API: `Hush(owner, on)` (вечеринка, йога — фон затихает), `Switch` / `Ambient(bool)` (бой с Вендиго), `FadeOutAll(time)` (переход). `Current` — текущий экземпляр. Новый трек — файл в `Resources/Music` и строка в `Tracks`.

---

## Взаимодействие в коридорах

### MazeButton.cs

Кнопка на стене: «[E] Нажать кнопку» → колпачок вдавливается, лампа зеленеет, щелчок (`Click()` — статический общий звук), надпись (`ScreenCaption`); `Pressed` больше не сбрасывается. Используется в офисе/лабиринте `Lvl2_Boombox`.

### ButtonDoor.cs

Дверь, которую открывает `MazeButton`: E при нажатой кнопке — створка распахивается, `blocker` выключается; иначе — звук `lockedSound` и подсказка. Если игрок умер, пока звук играет, — звук обрывается. `oneSided` — только со стороны +Z.

### MazeNav.cs

Сетка лабиринта (строки из `'#'`/`'.'`) для врагов: `Current`, `Open(cell)`, `Center(cell)`, `CellOf(pos)`, поиск в ширину кратчайшего пути; враг замечает игрока не дальше `detectCells` клеток. Пользователь — `FurryEnemy` ([enemies.md](enemies.md)). Тест — `BoomboxMazeTests`.

### FlickerLamp.cs

Барахлящая лампа: режимы `Flicker` (в основном горит) и `Dying` (в основном не горит); гасит `Light` и `_EmissionColor` плафонов; `seed` — свой ритм. `Set(bool)`.

---

## Окружение и атмосфера (Lvl1, Lvl2)

### EdgeFog.cs

Туман у края уровня-прямоугольника `area`: ближе `fadeDistance` — с боков экрана наползают клубы (`Resources/UI/Fog/EdgeFog`), ближе `touchDistance` — экран закрывается за `coverTime`, игрок переносится на `teleportBack` м вглубь от точки, где начал подходить, туман рассеивается. `Cover`, `Approaching`. Тест — `Level2Tests`.

### FogPatch.cs

Пятно стелющегося тумана (процедурный меш клубов, шейдер `BeerAndDragon/FogPuff`, раскладка по `seed`, видна и в редакторе). Игрок внутри — туман растворяется от него за `clearTime`, вышел — возвращается за `returnTime` (дальние клубы первыми). Коллайдеров нет. Используют `Lvl2Daylight` (днём туман светлеет), `Level2Tool`.

### SkyMoon.cs

Кот-луна: квад всегда в направлении `direction` от камеры на `distance` (не дальше 90 % far plane), лицом к камере — до неё не дойти. `[DefaultExecutionOrder(2000)]` — после всех, кто двигает камеру (`CameraBob`, `DialogueStage`), чтобы не дрожать. Чистые функции `Elevation`, `AngularSize`, `PlaceFor` — для тестов (`Level2Tests`).

### SkyFish.cs

Рыбы в небе Lvl2: плоские квады плывут по эллипсам (`radiusX/Z`, `height`, `speed`), покачиваются и виляют, головой по ходу. Время игровое.

### Lvl2Daylight.cs

День на Lvl2 после победы над Свинтусом (флаг `lvl2_music_fixed`): луна → солнце, свет и окружающий цвет теплее, `dayVolume` поверх ночного, туман (`FogPatch`) светлеет, из бумбокса летят ноты. Флаг появился на уровне — переход за `transition` с; уровень загружен с флагом — сразу.

### Floater.cs

Медленно парит и вращается (`bob`, `spin`). Ставят редакторные инструменты на «сонные» предметы.

### SpriteSheet.cs

Покадровая анимация листа спрайтов через `MaterialPropertyBlock` (`_BaseMap_ST`, материал не копируется). Чистые `FrameST`, `FrameAt` — для тестов. Время реальное. Пользователи: `BossExplosion`, `WreckFire`, `Level2Tool`.

### CampfireFlicker.cs

Дрожание `Light` костра по шуму Перлина (`baseIntensity`, `amount`, `speed`). Lvl3.

---

## Сюжет Lvl2: касса, коридор, вечеринка

### TicketBooth.cs

Касса на перроне (413 строк), `IDialogueTalkHook` — перехватывает разговор с `DialogueNpc` ([dialogue.md](dialogue.md)). До флага `lvl2_boss_defeated` — закрыто (`DialogueNpc.silent`). После — продавец, разговор; реплика ставит `slamFlag` → ставня падает, `trainFlag` → после разговора приезжает поезд, камера следит; поезд ждёт — `GameFlags.Set(QuestBook.TrainWaiting)`; игрок входит в вагон → `GameFlags.Set(QuestBook.TrainBoarded)`, `QuestKeys.Add(doneKey)`, через `departDelay` — `SceneTransition.Load("Lvl2_Corridor")`. Подсказка `hint` — один раз (`hintFlag`).

### CorridorReturn.cs

Коридор перед Lvl2 при выполненном задании (`QuestKeys.Has("lvl2_music")` или флаг `lvl2_music_fixed`): убирает невидимую стену, кот отходит (`catAside`), кот благодарит (`thanks`, один раз — `autoThanks`), `ExitDoor` с тем же ключом ведёт на Lvl3. `Returned`. Пока задание не выполнено — ничего не делает.

### HarlequinParty.cs

Вечеринка в комнате Арлекино (436 строк, `[DefaultExecutionOrder(1000)]`). `Begin` (из `SceneEntrance.entered`): затемнение, игрок на танцпол, музыка (`musicBpm`, `musicOffset`; без клипа — заглушка), `KnightAnimator.dancing`, гости `PartyDancer` прыгают в долю, камера облетает всех. Зажать `skipKey` (пробел через `KeyBindings`) на `skipHoldTime` — пропустить. В конце: игрок у двери, флаги `DoneFlag` и `skate_unlocked`, показ скейта через `SpecialItemReveal`, вызов на T (`SkateSummoner`), подпись `ScreenCaption`. `Current` — идущая вечеринка (её проверяют `SpecialItemReveal`, `PartyDancer`). `LevelMusic.Hush` на время песни; пауза останавливает песню. Тест — `PartySkateTests`.

### PartyDancer.cs

Гость вечеринки: спрайт к камере, подпрыгивает `Hop(t, bpm, hop)` (чистая функция) в такт часам `HarlequinParty.Current`, `phase` — сдвиг соседей.

---

## Сюжет Lvl3: поле, замок

### BridgeCallout.cs

Мост к замку на поле Lvl3: игрок вошёл в `trigger` → окрик Астольфо (`ScreenCaption`), он подбегает (`runFrom`, `runSpeed`), диалог `callout` (`DialogueBox`), затем `SpecialItemReveal` с АК-47 → `WeaponGift.Give`, ворота замка поднимаются. Флаг `GivenFlag = "lvl3_ak"`: при перезапуске сразу АК в руках, ворота открыты.

### CastleRun.cs

Коридоры замка в той же сцене Lvl3 (далеко от поля): вход через ворота (`door`) при `GivenFlag` → `ScreenFade.Run` → `Move(start, yaw)` (статический перенос игрока + `CameraPOV`), флаг `EnteredFlag = "lvl3_castle"`. NavMesh коридоров строится при запуске (`NavMeshSurface nav`). Смерть внутри — перезапуск уровня, игрок у двери самой дальней достигнутой секции (`CheckpointState`). Конец — `endDoor` → `SceneTransition.Load(nextScene = "Lvl3_Bridge")`; если сцены нет — `endText`. Статический `Move` используют `BridgeRun`, `TowerRoof`, `LarpArtillery`, `TutorialDirector`, `WendigoFight`, `SaveGame`.

### CastleSection.cs

Секция коридоров (240 строк): игрок вошёл в одну из `areas` → во всех `SkeletonSpawnZone` секции появляются скелеты (по нескольку зон за кадр, ближние первыми) с `speedScale` и `huntRange`. Вход в секцию — `CheckpointState.Save(inv, checkpointFlag)` и «Сохранено» в HUD. Рычаг (`CastleLever`) → `Open()` → флаг `flag`, решётки `gates` поднимаются, лампы и провода зеленеют. Далёкие скелеты (`cullDistance`) выключаются — их сотни. Флаг уже стоит → скелетов нет, всё открыто. Использует `SkeletonAI`, `SkeletonCreep`, `SkeletonSpawnZone` ([enemies.md](enemies.md)).

### CastleLever.cs

Рычаг секции: «[E] Опустить рычаг» → ручка поворачивается за `pullTime`, лампа `lampOn`, звук, `section.Open()`.

### ArtillerySoldier.cs

Солдат-ларпер на поле Lvl3 (плоский спрайт к камере, высота по `Terrain`): `Job.Carry` (носит снаряды `from → to` вприпрыжку), `Job.Repair` (стучит молотком по `lookAt`), `Job.Idle` (`idleStyle` 2 — сидит). Ставит `Level3Tool`.

---

## Сюжет Lvl3_Bridge: мост, батарея

```mermaid
stateDiagram-v2
  [*] --> Walk
  Walk --> Reveal: revealTrigger (рог, ролик)
  Reveal --> Chase: армия бежит
  Chase --> Call: снял трубку BridgePhone
  Call --> Battery: LarpArtillery
  Battery --> Free: Finished(true)
  Battery --> Call: Finished(false), заново
  Free --> [*]: EnterTower → Lvl3_Tower
```

### BridgeRun.cs

Режиссёр сцены `Lvl3_Bridge` (360 строк), `enum State {Walk, Reveal, Chase, Call, Battery, Free}` — как на диаграмме. Флаги перезапуска после смерти: `RevealFlag` (сразу с середины моста), `CallFlag` (задание про пушку в журнале), `WonFlag` (мост уже взорван — сразу у телефона, `BridgeCollapse.Instant`). Подписан на `LarpArtillery.Finished(bool)`. Погоня — `SkeletonArmy.Chase`, «гора» — `SpriteCrowd`, звонок — `BridgePhone.Ring`. Победа: `BridgeCollapse.Blast`, `SkeletonArmy.Fall`, взрывы `ExplosionFx`. `EnterTower()`: `ScreenFade.Run(() => { SceneCarry.Save(inv, scene); SceneManager.LoadScene(scene); })` — `bossScene` или `TowerRoof.SceneName`. АК — по флагу `BridgeCallout.GivenFlag` через `WeaponGift`.

### BridgePhone.cs

Красный телефон: `Ring()` — звон по кругу, тряска (`Shaking`), подсказка E (`KeyText`); E рядом (`PlayerReach`) → `Answered`, событие `OnAnswered`; `HangUp` — можно звонить снова.

### BridgeCollapse.cs

Обрушение моста: `Blast(x0, x1, from)` — куски `pieces` в диапазоне X отваливаются (`Fall`: скорость + вращение) и падают до `bottomY`; `Instant()` — сразу рухнувший. `Fallen`, `Total`.

### SkeletonArmy.cs

Армия скелетов на мосту (293 строки): `SkeletonAI` выключен, двигает скрипт. `Chase(target)`, `Halt(front)` (строй шеренгами `perRow`, `rowGap`), `KillAround(center, radius)` (урон с толчком через `Damageable`), `Fall(x0, x1)`, `Reinforce`. Вложенный `Soldier`.

### SpriteCrowd.cs

Толпа плоских спрайтов-скелетов (снимки — `Level3Tool.BakeCrowdSprites`): `count`, `heap` («гора» у ворот), `running`, `Arrange`, `Drop`. На записи `DroneFeed` всегда «огромная армия» — сколько бы настоящих ни накрыло.

### LarpArtillery.cs

Мини-игра «батарея ларперов» — самый большой файл модуля (713 строк). Игрок-солдат в окопе: ящик → E → снаряд в руках → к пушке → E → наводка: `TimingNotebook` (три кольца-тайминга) → выстрел. Помехи: лужи (`MudPuddles.Moved`) — поскользнуться и выронить снаряд; гильзы (`CasingRain.Landed`) — по каске; лежащие гильзы — споткнуться. Подкат — нога солдата (`PlayerSlide.SetLegSprite`). Отдача — `CameraBob.Shake`. Дрон (`DroneFeed.Show`), счёт (`ShotCounter`), донесение (`TelegraphTape.Print`). Попадание (все три тайминга в окне) — снаряд в армию (`SkeletonArmy.KillAround`, `SpriteCrowd`), промах — в пропасть. Конец — событие `Finished(bool)`. Соседние пушки `LarpGun` стреляют, пока `firing`. Компоненты игрока (`WeaponSwitcher`, `KnightMovement`, `ThirdPersonCamera`) находит в корне игрока, `GameHUD` — через `FindFirstObjectByType`; на время падения/выроненного снаряда выключает `KnightMovement` (`enabled = false`); бег проверяет по `movement.state == sprinting`; музыка — через `LevelMusic`. Тест — `LarpArtilleryTests`.

**Подводный камень.** Мини-игра трогает много чужого состояния (движение, оружие, камеру, HUD через `FindFirstObjectByType<GameHUD>`), и восстанавливает его сама в конце; прерывание сменой сцены посреди игры полагается на то, что новая сцена создаёт всё заново.

### LarpGun.cs

Соседняя пушка: пока `firing`, стреляет раз в `every` с — `ExplosionFx` (пламя, дым), звук, тряска камеры рядом (`nearShake`). `Shots`.

### CasingRain.cs

Гильзы с неба: за `warn` с до падения — тень на земле; гильза звякает, катится, лежит (не больше `maxLying`). События/данные для `LarpArtillery`: `Landed` (по каске?), список лежащих (споткнулся?). `aimAtTarget` — часть летит к игроку; `keepClear` — у пушки и ящика не падают.

### MudPuddles.cs

Лужи на тропе ящик → пушка: живут `life` с, высыхают (`dryTime`), появляются в новом месте коридора (`corridor`, `minGap`, `moveAway`, `keepClear`). Скользко только при `Wetness > 0.35`. Событие `Moved`.

### ExplosionFx.cs

Покадровый взрыв из атласа 6×3 (17 кадров), спрайт к камере, одноразовый, со вспышкой света. `Spawn(atlas, at, size, fps, tint, camera, light, startFrame)`, `Frames(atlas)`. Им же — дульное пламя и дым пушек.

### TowerRoof.cs

Сцена `Lvl3_Tower` — арена финального босса: игрок у башенки (`start`), АК всегда в руках (`WeaponGift` с `akPrefab`/`akItem`), инвентарь — из `SceneCarry`. Упал (`killY`) или умер — снова у башенки. `BossDownFlag = "lvl3_boss_down"` ставит бой; сам бой — `WendigoFight` ([boss.md](boss.md)).

---

## Обучение (`Level/Tutorial/`)

### TutorialDirector.cs

Сон-обучение (сцена `Tutorial`, строит `TutorialTool`), 402 строки. `enum Step {Wake, Move, Jump, Slide, Shotgun, Sword, Slam, Smoke, Energy, Whisky, WakeUp, Done}`. Каждый шаг: сержант (`DrillSergeant.Yell`) — реплика и задание с клавишами (`KeyText`) → игрок делает → «ОК!» → моргание (веки), пока глаза закрыты — меняется остров (болванчик `TrainingDummy.Show/Hide`, выдача оружия и расходников в `Inventory`). Проверки шагов — по `KnightMovement`, `PlayerSlide`, `Sword`, `WeaponSwitcher`, `PlayerHealth`. Конец: `GameFlags.Set("tutorial_done")`, **`SceneCarry.DontCarry = true`**, `LoadingScreen.Load(nextScene = "Lvl1")`. Упал с острова — на старт; F (держать) — пропустить сон. Учитывает `PauseMenu.IsPaused`.

### DrillSergeant.cs

Сержант Гвоздёв: спрайт к камере, `Yell(seconds, big)` — кадры calm/yell, подбрасывание и тряска; `Yelling`, `Yells`.

### TrainingDummy.cs

Болванчик, реализует `IDamageable` ([weapons.md](weapons.md#weaponcs), интерфейс объявлен в `Weapon.cs`): `TakeDamage` считает `Hits`, событие `Hit(amount)`, качается на пружине, хрустит (`cracks`), но не умирает. `Show(at, face)`, `Hide()`.

---

## Итог по зависимостям

```mermaid
graph TD
  Level --> Player
  Level --> UI
  Level --> Items
  Level --> Quests
  Level --> Dialogue
  Level --> Enemies
  Level --> GunScript
  Level --> Core
  Level --> Boss
  Boss --> Level
  UI --> Level
  Dialogue --> Level
  Enemies --> Level
  Quests --> Level
  Core --> Level
```

Обратные стрелки — это `PlayerReach` (все), `SceneTransition` (Dialogue, Quests, Core/`SaveGame`), `QuestKeys` и `SceneCarry` (Quests, Core/`SaveGame`), `MazeNav` (Enemies), `LevelMusic`/`ScreenFade`/`TowerRoof` (Boss). Список циклов — в [карте модулей](../architecture/module-map.md#циклические-зависимости).
