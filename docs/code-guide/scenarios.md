# Ключевые сценарии: как файлы работают вместе

[← К оглавлению](README.md)

Шесть сценариев «сквозь модули»: кто кого вызывает и какие данные передаются. Подробности по каждому классу — в разборах модулей (ссылки в тексте).

1. [Запуск игры и загрузка конфигурации](#1-запуск-игры-и-загрузка-конфигурации)
2. [Передвижение игрока и скейт](#2-передвижение-игрока-и-скейт)
3. [Оружие: стрельба, перезарядка, декали](#3-оружие-стрельба-перезарядка-декали)
4. [Здоровье, предметы, инвентарь, враги](#4-здоровье-предметы-инвентарь-враги)
5. [Уровни и квесты, UI и пауза](#5-уровни-и-квесты-ui-и-пауза)
6. [Диагностические пробы](#6-диагностические-пробы)

---

## 1. Запуск игры и загрузка конфигурации

В сценах нет объекта «GameManager»: игра стартует со статических методов с `[RuntimeInitializeOnLoadMethod]`, которые Unity вызывает сама. Первой грузится сцена `MainMenu` (первая в Build Settings).

```mermaid
sequenceDiagram
  participant U as Unity
  participant GL as GameLog
  participant LS as LogSinkClient
  participant GC as GameConfig
  participant DR as DiagnosticsRunner
  participant GS as GameSettings / KeyBindings
  participant MM as MainMenu (сцена MainMenu)
  U->>GL: SubsystemRegistration: ResetStatics (а также SaveGame, SceneCarry, PlayerInputLock, QuestKeys… — сброс статики)
  U->>GL: BeforeSceneLoad: Bootstrap()
  GL->>GL: аргументы, -diag, файл logs/game_<время>.log
  GL->>LS: ConnectIfRequested(args) (-logSink)
  GL->>GL: подписка logMessageReceivedThreaded, UnhandledException, quitting
  alt -version
    GL->>U: Debug.Log(BuildInfo.Full), Quit(0)
  end
  GL->>GC: Load(args): -config или StreamingAssets/game-config.json
  alt ошибка конфигурации
    GC-->>GL: error
    GL->>U: [ERROR][Config] …, Quit(2)
  else ок
    GL->>GC: Apply(): vSyncCount=0, targetFrameRate, logLevel
  end
  GL->>DR: Create(args) — объект [Diagnostics], DontDestroyOnLoad
  U->>GS: BeforeSceneLoad: GameSettings.Init, KeyBindings.Init (PlayerPrefs)
  U->>U: BeforeSceneLoad: QuestDirector, CrushText, SpeedLines, ScreenCaption, SceneArrival подписываются на события
  U->>MM: загрузка сцены MainMenu, Start(): снять PlayerInputLock, построить страницы
  U->>U: AfterSceneLoad: ExperimentProbes.Init, LevelMusic.Install, QuestGuide, SkateSummoner, SpeedMotionBlur
```

**Данные.** `game-config.json` → `GameConfig.Values {targetFps, logLevel, decalPool, decalLimit}` → `Application.targetFrameRate`, `GameLog.VerboseEnabled`, позже — `Weapon.SetupBulletHoles` (тип и размер пула декалей). Настройки игрока (громкость, мышь, FOV, клавиши) — отдельно, в `PlayerPrefs` через `GameSettings`/`KeyBindings` ([core.md](core.md)); их меняет `MenuSettingsPage` в меню и в паузе ([ui.md](ui.md#menusettingspagecs)).

**Из меню в игру** ([ui.md](ui.md#mainmenucs)):

```mermaid
graph TD
  Slot["клик по слоту N"] --> Exists{"SaveGame.Exists(N)?"}
  Exists -->|да| Load["SaveGame.Load(N)"]
  Load -->|ок| LSLoad["LoadingScreen.Load(сцена из файла)"]
  LSLoad --> Apply["SaveGame.Apply: GameFlags, QuestKeys, QuestTracker сразу, инвентарь и HP — SceneCarry.Set, позиция — после загрузки"]
  Load -->|"не читается"| New
  Exists -->|нет| New["SaveGame.NewGame(N): ResetWorld"]
  New --> First{"Tutorial в сборке?"}
  First -->|да| Intro["LoadSceneAsync(Tutorial), allowSceneActivation=false + CutscenePlayer.Play(IntroCutscene)"]
  First -->|нет| Sample["gameScene (SampleScene)"]
  Intro -->|"кат-сцена кончилась"| Cover["LoadingScreen.CoverNextLoad, активация сцены"]
```

Коды завершения: `0` — успех, `1` — smoke нашёл ошибки, `2` — ошибка конфигурации, `3` — ошибка отчёта пробы, `4` — превышен лимит времени пробы. Подробно — [diagnostics.md](diagnostics.md#порядок-инициализации).

---

## 2. Передвижение игрока и скейт

Игрок — это иерархия «рыцарь + камера» (см. [movement.md](movement.md)). Движение — физика `Rigidbody` с силами, камера — отдельный объект, который следует за игроком.

```mermaid
sequenceDiagram
  participant KB as KeyBindings
  participant POV as CameraPOV
  participant KM as KnightMovement
  participant RB as Rigidbody
  participant Extra as PlayerSlide / PlayerSlam / CameraBob / PlayerFootsteps / KickStreak
  participant KA as KnightAnimator
  Note over POV: Update: мышь × GameSettings.mouseSensitivity<br/>не крутится при PlayerInputLock.Locked, ItemWheel.IsOpen, PauseMenu.IsPaused
  POV->>KM: orientation.rotation (yaw)
  KB->>KM: Update: оси Horizontal/Vertical, Map(jumpKey)
  KM->>KM: grounded, SlideHandler, SlamHandler, SpeedControl, StateHandler (walking/sprinting/air/…)
  KM->>RB: FixedUpdate: MovePlayer — сила по orientation, склоны
  KM-->>Extra: события Slammed, SlamStarted, компоненты добавлены в Start
  Extra->>POV: Shake, наклон, FOV (через PlayerStatusEffects)
  KA->>KM: читает state, скорость — процедурная анимация модели
```

Отключение движения — не флагом, а `KnightMovement.enabled = false`: так делают `PlayerHealth.Die`, `DialogueBox`, мини-игры (йога, батарея), бои (`PigBossFight`, `WendigoFight`) и `SkaterController`. `PlayerInputLock.Locked` камера и оружие проверяют, а `KnightMovement` — нет (см. подводный камень в [movement.md](movement.md)).

**Скейт** ([skate.md](skate.md)):

```mermaid
graph TD
  T["T: SkateSummoner"] -->|"флаг skate_unlocked, не в паузе, диалоге, PlayerInputLock"| Cloud["SkateCloud: тучка роняет доску"]
  Cloud --> Board["Skateboard (префаб из ItemCatalog)"]
  E["E рядом с доской"] --> Mount["SkaterController.Mount"]
  Mount --> Off["KnightMovement.enabled = false, WeaponSwitcher.Equip(null), PlayerInputLock.WeaponsBlocked = true"]
  Mount --> HUD["SkateHUD (рамка оружия WeaponFrame темнеет сама)"]
  Ride["езда: свой Rigidbody-контроллер"] --> Grind["GrindRail.BuildForLayer('Grind'), ClosestPoint"]
  Ride -->|TrickAdded, ComboLanded, LandingRated| HUD
  Ride -->|те же события| Sounds["SkateSounds"]
  Ride -->|Bail| Dmg["PlayerHealth.TakeDamage"]
  Dismount["слез"] --> Back["KnightMovement.enabled = true, оружие назад, WeaponsBlocked = false"]
```

Флаг `skate_unlocked` ставит вечеринка Арлекино (`HarlequinParty`, Lvl2), там же показ скейта через `SpecialItemReveal`.

---

## 3. Оружие: стрельба, перезарядка, декали

Подробно — [weapons.md](weapons.md), пул — [core.md](core.md).

**Сборка пула декалей (один раз на оружие, в `Awake`).**

```mermaid
sequenceDiagram
  participant W as Weapon.Awake
  participant GC as GameConfig
  participant F as ObjectPoolFactory
  participant P as BoundedPool / LinkedPool
  participant BH as BulletHoles
  W->>W: new AmmoMagazine(поля инспектора) — неверные значения → [ERROR][Weapon], enabled=false
  W->>GC: DecalPoolKind, DecalLimit
  W->>F: Create(kind, create: Instantiate(bulletHolePrefab), capacity, ReuseOldest, onGet: SetActive(true), onRelease: SetActive(false))
  F-->>W: IObjectPool<GameObject>
  W->>P: Prewarm(limit)
  W->>BH: new BulletHoles(pool, offset, lifetime, flip)
```

**Выстрел.**

```mermaid
sequenceDiagram
  participant In as Weapon.HandleInput
  participant AM as AmmoMagazine
  participant W as Weapon.Fire
  participant Phys as Physics.RaycastNonAlloc
  participant T as Цель
  participant BH as BulletHoles
  participant P as IObjectPool
  Note over In: выход, если PlayerInputLock.Locked или ItemWheel.IsOpen<br/>кнопка — KeyBindings.Map, режим Automatic / SemiAuto / Manual
  In->>AM: TryFire()
  alt Blocked (идёт перезарядка, не передёрнуто)
    AM-->>In: ничего
  else Empty
    AM-->>In: щелчок, autoReloadWhenEmpty → TryStartReload(now)
  else Fired
    AM-->>W: патрон списан
    loop pelletsPerShot
      W->>W: SpreadDirection(forward, конус)
      W->>Phys: луч (буфер 16), пропуск своих коллайдеров и InvisibleWall
      Phys-->>W: ближайшее попадание
      W->>T: Damageable.TakeHit(dmg, point, impulse) или IDamageable.TakeDamage(dmg)
      Note right of T: dmg = damage × FalloffMultiplier(dist) × PlayerStatusEffects.DamageMultiplier
      W->>BH: Place(point, normal, spin, now)
      BH->>P: Get() — переполнен: забирает самую старую декаль
    end
    W->>W: ApplyRecoil (CameraPOV.AddRecoil, SelfKnockback), звук, вспышка
  end
```

**Перезарядка и время.** Каждый кадр `Weapon.Update` → `AmmoMagazine.Tick(Time.time)` переносит патроны (сразу все или по одному за `reloadTime`) и `BulletHoles.Tick(Time.time)` возвращает в пул истёкшие декали. `OnDisable` (смена оружия в `WeaponSwitcher`) отменяет перезарядку. Патроны подбираются `AmmoPickup` → `Weapon.AddAmmo` у всех стволов с тем же `ammoType` ([items.md](items.md)); UI читает `CurrentAmmo`, `ReserveAmmo`, `IsReloading` в `GameHUD.UpdateAmmo` ([ui.md](ui.md#gamehudcs)).

**Ближний бой** — `Sword`: в момент удара `Physics.OverlapSphereNonAlloc` перед камерой, фильтр по дальности и углу, каждый `IDamageable` получает урон один раз за взмах (× `PlayerStatusEffects.DamageMultiplier`); скелеты читают `IsSwinging`/`SwingProgress` для реакции на удар, щит и парирование — через `Damageable.damageMultiplier`.

---

## 4. Здоровье, предметы, инвентарь, враги

```mermaid
graph TD
  subgraph Враги
    Zone["SkeletonSpawnZone / FurrySpawnZone"] -->|Instantiate| Enemy["SkeletonCreep + SkeletonAI / FurryEnemy"]
    Enemy --> Dmg["Damageable"]
    Enemy -->|AttackHit, стрела, удар| PH["PlayerHealth.TakeDamage"]
    Dmg -->|Died| Death["SkeletonDeath → SkeletonRemains"]
  end
  subgraph Игрок
    PH -->|Damaged| HUD["GameHUD: вспышка, PlayerPortrait, LowHealthSign"]
    PH -->|Died| DS["DeathScreen.Show → DeathCamera"]
    DS -->|"Ещё раз / В меню"| LS["LoadingScreen.Load"]
    KS["KickStreak"] -->|incomingDamageMultiplier| PH
  end
  subgraph Предметы
    Pick["ItemPickup"] -->|Add| Inv["Inventory"]
    Wheel["ItemWheel (Tab)"] -->|UseItem| Inv
    Inv -->|анимация| IU["ItemUser"]
    IU -->|CompleteUse| Inv
    Inv -->|Heal / HealOverTime| PH
    Inv -->|SpeedBoost / DamageBoost| PSE["PlayerStatusEffects"]
    PSE -->|DamageMultiplier| Weapon["Weapon / Sword"]
    PSE -->|_NauseaIntensity| Nausea["NauseaFeature"]
  end
  Weapon -->|TakeHit| Dmg
  Slide["PlayerSlide / PlayerSlam"] -->|TakeHit, Shove, Freeze| Enemy
  Slide -->|KickedTarget| KS
```

**Урон по игроку.** Все источники (скелеты, стрелы, фурри, ловушки `HurtZone`, снаряды боссов, падение со скейта) зовут `PlayerHealth.TakeDamage` через `IDamageable`. `PlayerHealth` объединяет «залп» ударов в коротком окне в один удар (более сильный добавляет только разницу), учитывает неуязвимость (`PlayerSlam`) и множитель стрика; события `Damaged` и `Died` слушают HUD, портрет, экран смерти ([player.md](player.md)). При смерти `PlayerHealth.Die` выключает движение.

**Предметы.** Подбор → `Inventory.Add` (стопки до `maxStack`), событие `Changed`. Использование — только через колесо `ItemWheel` (Tab) → `Inventory.UseItem` → анимация `ItemUser` → `CompleteUse` → эффект по `ItemDefinition.ConsumableEffect` (сигареты — лечение во времени, энергетик — скорость, виски — урон и «тошнота»). Оружие как предметы — `Inventory` → `WeaponSwitcher.Equip(weaponObjectName)`. Между сценами инвентарь, патроны и HP переносит `SceneCarry` ([level.md](level.md#inventorysnapshotcs)); в сохранение — `InventorySnapshot.Write` + `ItemCatalog` (поиск предмета по имени).

**Враги.** Появляются из зон (по дистанции до игрока, по `EventZone`, по `CastleSection`). `SkeletonAI` ведёт роли (ближний бой, лучник, щит) через `SkeletonTactics` и NavMesh, бьёт по событию анимации; `FurryEnemy` — по `FurryTactics` и `MazeNav` в лабиринте ([enemies.md](enemies.md)).

---

## 5. Уровни и квесты, UI и пауза

**Кадр уровня: что строится при загрузке сцены.**

```mermaid
sequenceDiagram
  participant SM as SceneManager.sceneLoaded
  participant HUD as GameHUD.Start
  participant QD as QuestDirector
  participant SC as SceneCarry
  participant SG as SaveGame
  participant LM as LevelMusic
  SM->>LM: OnLoaded: трек сцены из Tracks
  SM->>QD: visited_<сцена> в GameFlags
  HUD->>HUD: FindFirstObjectByType: Inventory, PlayerHealth, PlayerStatusEffects, WeaponSwitcher
  HUD->>HUD: LevelUiTheme.StyleForScene(имя) → тема
  HUD->>HUD: PlayerPortrait, LowHealthSign, патроны, сообщения
  HUD->>QD: SyncNow()
  HUD->>HUD: InventoryPaper(QuestLog.Current), WeaponFrame, ItemWheel, PauseMenu, DeathScreen
  SM->>SC: ApplyLater (кадр спустя): CheckpointState.Restore или Restore(snapshot)
  SM->>SG: AfterLoad (4 кадра): позиция из сохранения или автосохранение
```

**Сюжет и журнал заданий** ([quests.md](quests.md)):

```mermaid
graph LR
  Ev["события уровня: реплика диалога setFlag, ключ, рычаг, победа над боссом"] -->|GameFlags.Set / QuestKeys.Add| Changed["Changed"]
  Changed -->|"конец кадра"| QD["QuestDirector → QuestBook.Sync"]
  QD -->|Put / SetStatus| QL["QuestLog"]
  QD -->|сообщение| HM["HudMessages → GameHUD"]
  QL -->|Changed| Paper["InventoryPaper (J)"]
  Paper -->|клик| QT["QuestTracker"]
  QT --> QG["QuestGuide: мишура к цели"]
```

Флаги — строки (`lvl2_boss_defeated`, `lvl3_ak`, `skate_unlocked`, `tutorial_done`…), их ставят и читают скрипты разных модулей; это главный канал связи сюжета. Ключи (`QuestKeys`) открывают `ExitDoor`.

**Переходы между сценами** — `LoadingScreen.Load`, `SceneTransition.Load` (спираль, видео), `ScreenFade` + `LoadScene`; все три снимают инвентарь в `SceneCarry` ([level.md](level.md#три-способа-сменить-сцену)). Маршрут игрока по сценам — [level.md](level.md#маршрут-игрока-по-сценам).

**Пауза** ([ui.md](ui.md#pausemenucs)):

```mermaid
stateDiagram-v2
  state "Игра" as Game
  state "Пауза" as Paused
  state "Настройки" as Settings
  state "Сохранено" as Saved
  state "Загрузка сохранения" as Loading
  state "Главное меню" as Menu
  [*] --> Game
  Game --> Paused: Esc, CanPause (жив, журнал, колесо, диалог, показ предмета закрыты)
  Paused --> Game: Esc или BACK — Resume (timeScale=1, звук, Locked как был)
  Paused --> Settings: SETTINGS (MenuSettingsPage)
  Settings --> Paused: Esc или BACK (сначала HandleEscape — отмена захвата клавиши)
  Paused --> Saved: QUICK SAVE → SaveGame.Save(slot)
  Saved --> Paused
  Paused --> Loading: QUICK LOAD → SaveGame.Load(slot)
  Paused --> Menu: MAIN MENU → LoadingScreen.Load(MainMenu)
```

`Pause()`: `IsPaused = true`, `PlayerInputLock.Locked = true` (старое значение запоминается), `Time.timeScale = 0`, `AudioListener.pause = true`, курсор свободен. Камера, оружие, `PlayerReach`, колесо, скейт и мини-игры читают `PauseMenu.IsPaused`/`PlayerInputLock.Locked` сами.

---

## 6. Диагностические пробы

Пробы встроены в обычную сборку и включаются аргументами командной строки. Пример из `tools/pz03/observe.py`:

```
BeerAndDragon.exe -decalProbe 200000 -probeRepeat 12 -probeDelay 8 -probeHold 8 -probeOut obs.csv
                  -logSink 127.0.0.1:5055 -config tools/pz04/configs/decal-bounded-1000.json -probeQuit
```

```mermaid
sequenceDiagram
  participant GL as GameLog.Bootstrap
  participant Sink as LogSinkClient
  participant Py as tools/pz03/log_sink.py
  participant EP as ExperimentProbes.Init
  participant W as Weapon (SampleScene)
  participant BHP as BulletHoleProbe
  participant PR as ProbeRunner
  participant Rep as ProbeReport
  GL->>Sink: ConnectIfRequested(-logSink)
  Sink->>Py: TCP connect
  GL->>GL: GameConfig.Load(-config): decalPool, decalLimit
  Note over EP: AfterSceneLoad (активна MainMenu)
  EP->>EP: -decalProbe → LoadScene(SampleScene)
  W->>W: Awake: SetupBulletHoles (пул по конфигу)
  W->>BHP: Start (при первом включении оружия): RunIfRequested(bulletHoles, args)
  BHP->>PR: Begin("decalProbe", Header, measure, options)
  PR->>PR: пауза -probeDelay
  PR->>Rep: Open(path, header) → <путь>.tmp (ошибка → Quit(3))
  loop -probeWarmup + -probeRepeat
    PR->>BHP: measure(rep): N × BulletHoles.Place, прирост кучи, Stopwatch
    PR->>GL: [INFO][Probe] decalProbe #rep: …
    GL->>Sink: Forward(строка) → кадр [4 байта длины][UTF-8]
    PR->>Rep: Append(…)
    Note over PR: превышен -probeTimeLimit → Dispose, Quit(4)
  end
  PR->>Rep: Commit: Flush(true), File.Replace(.tmp → итог)
  PR->>PR: пауза -probeHold, Finish(0)
  PR->>GL: -probeQuit → Quit(0)
  GL->>Sink: quitting → Close (FIN)
  Sink->>Py: EOF между кадрами → приёмник выходит с кодом 0
```

Другие пробы того же механизма (`ExperimentProbes.RunIfRequested`): `-cpuProbe` (`ShotTable` / `ShotTableJobs`), `-raceProbe` (`ShotTableRace`), `-ioPrepare`/`-ioProbe` (`IoProbe`). Серии с чередованием вариантов запускает `tools/pz04/series.py`, отказы вносит `tools/mdk0302/fault_runs.py` ([tooling.md](tooling.md)).

Ещё два режима `DiagnosticsRunner` без проб: `-diag` (подробный журнал, F11 в игре) и `-ciSmoke N -diagReport файл.json` — N секунд игры и JSON-отчёт (`firstSceneLoadedSeconds`, `avgFps`, `minFps`, `errors`, `warnings`), выход 0/1 — его используют `release.yml`, `pz-checks.yml`, `ci/check_component.py`.

Как устроены отдельные классы — [diagnostics.md](diagnostics.md), [weapons.md](weapons.md#bulletholeprobecs).
