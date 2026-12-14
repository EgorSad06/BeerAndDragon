# Movement (MainKnight): передвижение рыцаря и камера

[← К оглавлению](README.md) · Сценарий: [передвижение и скейт](scenarios.md#2-передвижение-игрока-и-скейт)

Папка `Assets/Game/Scripts/MainKnight/`, модуль **Movement**. Шесть файлов: `KnightMovement.cs`, `CameraPOV.cs`, `CameraPosition.cs`, `EventZone.cs`, `InvisibleWall.cs`, `SpeedMotionBlur.cs`.

> **Расхождение с картой.** В `modules.json` контракт Movement описан как «KnightMovement, CameraPOV (Yaw, AddRecoil), WallClimb, WallRunSurface». Классов `WallClimb` и `WallRunSurface` в коде больше нет: в `Editor/ParkourCleanupTool.cs` написано, что паркур удалён, так как на уровнях не использовался. Инструмент только убирает их следы из сцен.

## Как устроен объект игрока

Схема по компонентам (имена объектов — как в `Lvl1.unity`):

```
игрок (Rigidbody, CapsuleCollider, KnightMovement, PlayerHealth, Inventory, SkaterController,
       ThirdPersonCamera, PlayerStatusEffects, …)
  + добавляются сами из KnightMovement.Start: PlayerFootsteps, PlayerSlide, CameraBob, KickStreak, PlayerSlam
  orientation            ← KnightMovement.orientation, его поворачивает CameraPOV
  Model / KnightVisual   ← KnightAnimator (процедурная анимация костей)
  CameraPos              ← точка, за которой следует держатель камеры
CameraHold (CameraPosition → каждый кадр в позицию CameraPos)
  PlayerCam (Camera, CameraPOV; SpeedMotionBlur добавляется сам)
    WeaponHolder (WeaponSwitcher, WeaponSway) → оружие, см. weapons.md
```

Настройку игрока делают редакторные `KnightSetupTool`, `WeaponSetupTool`, перенос в сцену — `PlayerToSceneTool` ([editor-tools.md](editor-tools.md)).

## Граф

```mermaid
graph TD
  KB["KeyBindings (Core)"] --> KM[KnightMovement]
  KM -->|AddComponent в Start| Extras["PlayerFootsteps, PlayerSlide, CameraBob, KickStreak, PlayerSlam (Player)"]
  KM -->|события Slammed, SlamStarted| PlayerSlam["PlayerSlam (Player)"]
  PlayerSlam -->|SlamHoming, Pin/Unpin| KM
  PSE["PlayerStatusEffects (Player)"] -->|множители скорости| KM
  CameraPOV -->|orientation.rotation| KM
  GS["GameSettings (Core)"] --> CameraPOV
  Lock["PlayerInputLock, ItemWheel.IsOpen, PauseMenu.IsPaused"] -.-> CameraPOV
  Weapon["Weapon, Sword (GunScript)"] -->|AddRecoil| CameraPOV
  CameraBob["CameraBob (Player)"] -->|Shake| CameraPOV
  EventZone -->|TextRequested| ScreenCaption["ScreenCaption (UI)"]
  EventZone -->|onEnter/onExit UnityEvent| Any["что угодно на сцене, напр. SkeletonSpawnZone"]
  InvisibleWall -.Is.-> Weapon
  SpeedMotionBlur -->|скорость Rigidbody| URP["URP MotionBlur"]
```

---

## KnightMovement.cs

**Назначение.** Передвижение рыцаря на `Rigidbody`: ходьба, бег (Ctrl), прыжок, подкат (Shift), «удар с неба» (Shift в воздухе), присед под низким потолком. Самый используемый компонент игрока (на него ссылаются ~45 файлов).

**Цикл.**
- `Start()` — `freezeRotation`, физ. материал без трения (`ApplyNoFriction`: к стенам не липнем), запоминает размеры капсулы и **сам добавляет** `PlayerFootsteps`, `PlayerSlide`, `CameraBob`, `KickStreak`, `PlayerSlam`, если их нет.
- `Update()` — `grounded` (луч вниз по `whatIsGround` или `StandsOnSolid()`), `MyInput()` (оси `KeyBindings.Horizontal/Vertical`, прыжок `KeyBindings.Map(jumpKey)`), `SlideHandler()`, `SlamHandler()`, `SpeedControl()`, `StateHandler()`, сопротивление `groundDrag` на земле.
- `FixedUpdate()` — `MovePlayer()` (сила по `orientation`, учёт склона `maxSlopeAngel`), `RotateModel()` (модель смотрит по скорости), `Unstick()` в подкате/приседе.

**Состояние.** `enum MovementState { walking, sprinting, air, croaching, sliding }` в поле `state`.

**Подкат.** `StartSlide()` / `ExtendSlide(sec)` / `EndSlide()`; впереди каст капсулой: вещь под углом — скользим вдоль, в лоб — отскок `slideBounce` и конец подката (`SlideBounces`); на подкате — непрерывные столкновения, влезли в коллайдер — `Unstick()` (`Unsticks`). Враги и подвижные предметы — не помеха: их бьёт `PlayerSlide`.

**Удар с неба.** `StartSlam()` → событие **`SlamStarted`** (PlayerSlam ищет цель); падение со скоростью `slamSpeed`, можно навести на точку `SlamHoming` + `SlamHomingOffset`; `Pin(position)`/`Unpin()` — стоим на голове врага; при приземлении `LandSlam()` → событие **`Slammed(высота падения)`**.

**Публичное.** `IsGrounded()`, `IsCrouched`, `IsSliding`, `IsSlamming`, `Pinned`, `FeetPosition`, `state`, поля скоростей.

**Зависит от:** `KeyBindings`, `PlayerStatusEffects` (множители скорости), компонентов Player, которые добавляет. **Используют:** `Weapon` (сброс выстрелов в воздухе, `IsGrounded`), `Sword` (пого), `KnightAnimator`, `CameraBob`, `PlayerFootsteps`, `PlayerSlam`, `PlayerSlide`, `KickStreak`, `SkaterController` (выключает на время катания), `PlayerHealth` (выключает при смерти), `DialogueBox`, `YogaMiniGame`, `PigBossFight`, `WendigoFight` (выключают на время сцены), `EventZone.IsPlayer`, `QuestGuide`, `SpeedMotionBlur`, многие редакторные инструменты.

**Подводные камни.**
- `KnightMovement` **сам не проверяет `PlayerInputLock`**. Ходьбу запрещают снаружи: `movement.enabled = false` (смерть, диалог, йога, боссы, скейт). Камера (`CameraPOV`) и оружие блокировку читают.
- Имена `croaching`, `maxSlopeAngel` — опечатки в коде; на них ссылаются другие скрипты и сериализованные сцены, переименовывать опасно.
- Переход на скейт меняет физ. материал коллайдеров; `SkaterController` при слезании возвращает сохранённые материалы.

## CameraPOV.cs

**Назначение.** Мышиный взгляд от первого лица. Без шапки-комментария, но с комментариями к членам.

**Члены.** `sensX`, `sensY`, `orientation` (поворачивается по горизонтали — по нему идёт `KnightMovement`); `Yaw` и `Pitch` (читают/пишут скейт, диалоги, загрузка сохранения); статический `FreeLook` (бой с Вендиго: время стоит, а мышь крутит); `Shake` (кивок/поворот/крен от `CameraBob`); `Flip` (кувырок); `AddRecoil(pitch, yaw)` — отдача, умножается на `GameSettings.CameraKick`.

**`Update()`.** Выходит при `PlayerInputLock.Locked` или `ItemWheel.IsOpen` (если не `FreeLook`); чувствительность × `GameSettings.MouseSensitivity`, инверсия `GameSettings.InvertY`; отдача сглаживается (`recoilSnappiness`, `recoilReturnSpeed`). `Start()` прячет и запирает курсор.

**Используют:** ~20 файлов — оружие, `CameraBob`, `ThirdPersonCamera`, `KnightAnimator`, `SkaterController`, `DialogueStage`, `SaveGame` (сохранить `Yaw`), `CastleRun`, `BridgeRun`, `WendigoFight`, `DeathScreen`.

**Подводный камень.** `Start()` запирает курсор безусловно; меню и окна, которым нужен курсор, открывают его сами и должны вернуть замок.

## CameraPosition.cs

16 строк: каждый кадр ставит свой объект в позицию `cameraPosition` (держатель камеры следует за точкой головы на игроке). Ссылается `PigBossFight` (переносит камеру на время боя).

## EventZone.cs

**Назначение.** Невидимая зона-активатор (`[RequireComponent(typeof(BoxCollider))]`): игрок вошёл → показать текст (`message` на `duration` секунд) и/или вызвать `UnityEvent onEnter`/`onExit`. `once` или `cooldown`. Реагирует только на игрока: `IsPlayer(c)` = есть `KnightMovement` выше по иерархии.

**События.** Статическое `TextRequested(string, float, Color)` — его слушает `ScreenCaption` (UI). Свойство `Fired`, метод `Enter()` (для тестов). В редакторе — жёлтый ящик с текстом (`DebugGizmos.Hidden` скрывает во время игры).

**Где взять.** Префаб `Assets/Game/Prefabs/Level/EventZone`, меню GameObject › BeerAndDragon › Event Zone (`EventZoneTool`). Тест — `EventZoneTests`.

## InvisibleWall.cs

**Назначение.** Невидимая стена (`BoxCollider` на слое `Layer = 2`, Ignore Raycast): не пускает игрока и врагов, но пули (`Weapon`) и стрелы (`SkeletonArrow`) проходят насквозь, лучи камеры и взгляда врагов её не видят. `InvisibleWall.Is(collider)` — проверка для оружия. В редакторе — красный ящик. Меню GameObject › BeerAndDragon › Invisible Wall (`InvisibleWallTool`). Тесты — `InvisibleWallTests`, `ForestLayoutTests`.

## SpeedMotionBlur.cs

**Назначение.** Размытие URP `MotionBlur` по скорости игрока, а не по движению камеры: стоя можно крутить мышью без смаза; на подкате — слегка, на скейте и в падении — сильно (`startSpeed = 9`, `fullSpeed = 25`).

**Как подключается.** Сам: `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` вешает компонент на главную камеру (находит `KnightMovement`). Если компонент уже стоит на Main Camera вручную — второй не создаётся. Чистая функция `IntensityForSpeed(...)` покрыта `SpeedMotionBlurTests`.
