# Player: здоровье, эффекты, подкат, удар с неба, анимация

[← К оглавлению](README.md) · Сценарии: [передвижение](scenarios.md#2-передвижение-игрока-и-скейт), [здоровье и враги](scenarios.md#4-здоровье-предметы-инвентарь-враги)

Папка `Assets/Game/Scripts/Player/`, модуль **Player** (15 файлов). Почти все компоненты висят на корне игрока; пять из них (`PlayerFootsteps`, `PlayerSlide`, `CameraBob`, `KickStreak`, `PlayerSlam`) добавляет `KnightMovement.Start()`, настраивать в сцене не нужно.

## Граф

```mermaid
graph TD
  KM["KnightMovement (MainKnight)"] -->|AddComponent| Added["PlayerFootsteps, PlayerSlide, CameraBob, KickStreak, PlayerSlam"]
  KM -->|Slammed, SlamStarted| PlayerSlam
  PlayerSlam -->|Pin, SlamHoming| KM
  PlayerSlam -->|Freeze, Shove, TakeHit| Enemies["SkeletonAI, Damageable (Enemies/GunScript)"]
  PlayerSlam --> SurfaceColor
  PlayerSlam -->|HeadCrushed| CrushText["CrushText (UI)"]
  PlayerSlide -->|KickedTarget| KickStreak
  PlayerSlide -->|TakeHit, Shove| Enemies
  KickStreak --> KickStreakTiers
  KickStreak -->|SetStreak| PlayerStatusEffects
  KickStreak -->|incomingDamageMultiplier| PlayerHealth
  KickStreak --> StreakSmoke
  KickStreak -->|Spawned| SpeedLines["SpeedLines (UI)"]
  PlayerStatusEffects -->|_NauseaIntensity| Nausea["NauseaFeature (Rendering)"]
  PlayerStatusEffects -->|FOV| Camera
  Items["ItemUser, Inventory (Items)"] -->|Heal, HealOverTime| PlayerHealth
  Items -->|ApplySpeedBoost, ApplyDrunk| PlayerStatusEffects
  Hit["враги, ловушки, боссы"] -->|TakeDamage| PlayerHealth
  PlayerHealth -->|Died| DeathScreen["DeathScreen (UI)"]
  DeathScreen --> DeathCamera
  PlayerHealth -->|Health, Damaged| HUD["GameHUD, PlayerPortrait, LowHealthSign (UI)"]
  KnightAnimator -->|читает| Read["KnightMovement, SkaterController, Sword, WeaponSwitcher, ItemUser"]
  CameraBob --> PlayerFootsteps
  ThirdPersonCamera -->|V| Camera
```

---

## PlayerHealth.cs

**Назначение.** Здоровье игрока, реализует `IDamageable`. На корне игрока.

**Члены.** `maxHealth = 100`, `Health`, `IsDead`, `CanHeal`; `TakeDamage(amount)`, `SetHealth(value)` (переход между сценами и загрузка; не меньше 1, мёртвого не поднимает), `Heal(amount)`, `HealOverTime(amount, duration)` (корутина, `pendingHeal`); события **`Damaged(float снято)`** и **`Died`**. Скрытые поля: `incomingDamageMultiplier` (ставит `KickStreak`), `invulnerable` (ставит `PlayerSlam` на время добивания). `Clock` — подменяемые часы для тестов.

**Окно слияния попаданий** `hitMergeWindow = 0.3 с`: первое попадание открывает окно, остальные в нём не наносят урона, а если какое сильнее — снимается только разница (залп из трёх стрел = одна стрела).

**Смерть (`Die`).** `IsDead = true`, `[INFO][Player] Игрок погиб`, `PlayerInputLock.Locked = true`, `KnightMovement.enabled = false`, событие `Died` → `DeathScreen` (UI) показывает экран и вешает `DeathCamera`.

**Используют:** ~60 файлов: все источники урона (враги, снаряды, огонь, туман, ловушки, боссы), HUD, `Inventory`/`ItemUser` (лечение), `SaveGame` и `InventorySnapshot` (сохранение здоровья), `PlayerReach` и сюжетные скрипты (проверка «жив ли игрок»). Тесты — `PlayerHealthTests`, `HeadCrushTests`.

## PlayerInputLock.cs

Статический флаг «игрок в меню/инвентаре/диалоге/мёртв»: `Locked` (оружие не стреляет, камера не крутится) и `WeaponsBlocked` (оружие доставать нельзя, расходники можно — например, на скейте). Сброс в `SubsystemRegistration`. Ставят: `PauseMenu`, `Inventory`, `ItemWheel`, `DialogueBox`, `PlayerHealth`, `SceneTransition`, `SaveGame.Load`, сюжетные сцены; читают `Weapon`, `Sword`, `CameraPOV`, `WeaponSway`, `SkaterController`, `GameHUD` и др. (≈45 файлов).

**Подводный камень.** Это один общий `bool`, без счётчика владельцев: если два окна поставили `Locked`, а одно сняло — блокировка снята для обоих. Код окон обычно запоминает прежнее значение сам.

## PlayerStatusEffects.cs

**Назначение.** Временные эффекты на игроке.
- Энергетик: `ApplySpeedBoost(multiplier, duration)` — скорость `KnightMovement` × и +`boostFovAdd` к FOV, стакается до `maxBoostTime`.
- Стрик подката: `SetStreak(speed, fovAdd, damage)` (вызывает `KickStreak`).
- Виски: `ApplyDrunk(damageMultiplier, duration)`; `Drunkenness` 0..1 плавно нарастает и спадает (`TickDrunk`) — по нему качает `CameraBob`, «дышит» FOV и крутит кадр `NauseaFeature` через глобальное `_NauseaIntensity`.
- `DamageMultiplier` = стрик × виски — его берут `Weapon`, `Sword`, `PlayerSlide`, `PlayerSlam`.
- Статический `AimFovScale` — прицел автомата (`RifleControls`).
- Базовый FOV — `GameSettings.FieldOfView`.

**Используют:** `Inventory`/`ItemUser` (эффекты предметов), `KickStreak`, оружие, `GameHUD` (полоски эффектов), `SkaterController`, `WendigoFight`. Тесты — `WhiskeyTests`, `ItemWheelTests`, `KickStreakTests`.

## KnightAnimator.cs

**Назначение.** Процедурная анимация костей рыцаря без `Animator` (у рига нет позвоночника — Humanoid-ретаргет не подходит). Повороты задаются в пространстве персонажа (+Z вперёд). На корне модели (`KnightVisual`), `[DefaultExecutionOrder(200)]`.

**Читает:** `Rigidbody`, `KnightMovement` (скорость, прыжок, подкат), `SkaterController` (ноги по доске: `FootFramePosition`, `DeckLift`), `WeaponSwitcher`, `Sword` (`IsSwinging`, `SwingProgress`, `SwingMirrored`), `Weapon`, `PlayerHealth`, `ItemUser` (позы курения и питья), `CameraPOV`. Режимы: `exercising` + `exercisePose` (асаны йоги, 8 поз), `dancing` + `danceBpm`/`danceTime` (танец у Арлекино), `showInCutscene`, `forceAirborne`. `HeadBone`, `HandBone` — для других скриптов.

**Используют:** `HarlequinParty`, `YogaMiniGame`, `PigBossFight`, `WendigoFight`, `PlayerPortrait`, `PlayerSlide`, `ItemUser`, `KnightSetupTool`. Тест — `PartySkateTests`.

**Подводный камень.** Из-за ссылок на Skate, Items и Weapons этот файл — основной источник циклов Player ↔ Skate, Items ↔ Player, Player ↔ Weapons на карте модулей.

## CameraBob.cs

**Назначение.** «Живая» камера от первого лица: качание в такт шагам (`PlayerFootsteps.StepProgress`), пружина при приземлении, опускание в подкате (`KnightMovement.IsCrouched`), шатание при опьянении (`PlayerStatusEffects.Drunkenness`), встряска `CameraBob.Shake(0..1)` (статический `Trauma`, гаснет со временем). Всё × `GameSettings.CameraKick`. Владеет `localPosition` камеры; углы отдаёт в `CameraPOV.Shake`. От третьего лица и на скейте камерой управляют `ThirdPersonCamera` / `SkaterController`. Чистая функция `ShakeOffset(...)`.

**Вызывают `Shake`:** `LarpArtillery`, `LarpGun`, `BridgeRun`, `RoofWreck`, `WendigoFight`, `TutorialDirector`.

## DeathCamera.cs

Камера при смерти: «голова падает» на землю с креном и парой отскоков. `[DefaultExecutionOrder(10000)]` — работает после всех, кто двигает камеру. Создаётся `DeathCamera.Begin(cam, player)` из `DeathScreen`; прячет оружие у камеры.

## HurtZone.cs

Колючки, лава, кактус: пока игрок касается (триггер или обычный коллайдер), `PlayerHealth.TakeDamage(damagePerTick)` каждые `tickInterval` секунд.

## KickStreak.cs

**Назначение.** Стрик подката: сбил врага ногой (`PlayerSlide.KickedTarget`) — рыцарь едет на ноге дальше, пока держишь Shift; каждый сбитый продлевает заезд на `rideWindow` (+`rideWindowPerLevel` за ступень). Не сбил вовремя, отпустил Shift, погиб — сброс (`ResetStreak`).

**Данные и события.** `Kicks`, `Level`, `Tier`, `Riding`; события `Changed(int)`, `LevelUp(int)`, статическое `Spawned(KickStreak)` (UI `SpeedLines` строит полоски). Бонусы раздаёт через `PlayerStatusEffects.SetStreak` и `PlayerHealth.incomingDamageMultiplier`; дым — `StreakSmoke.Create`. Пишет в журнал (`GameLog`).

**Связи с врагами.** Распознаёт `SkeletonAI`, `SkeletonCreep`, `FurryEnemy` как «сбитых».

## KickStreakTiers.cs

Чистые данные ступеней стрика: `struct Tier { kicks, label, smoke, fovAdd, speed, damageDealt, damageTaken, lines }`, таблица `All` (1 — «kill», 3 — «not bad», 6 — «amazing», 9 — «WHO ARE YOU?»), `None`, `LevelFor(kicks)`, `For(kicks)`. Тест — `KickStreakTests`.

## PlayerFootsteps.cs

Шаги: каждые `stepDistance = 1.7 м` по земле — случайный звук из `Resources/Sounds/Player/Steps`. Тихо в воздухе, в подкате и на скейте. `StepProgress` и `StepCount` читает `CameraBob`.

## PlayerSlam.cs

**Назначение.** «Удар с неба» после падения (само падение — `KnightMovement`).

**Как работает.** На `SlamStarted` ищет живого скелета в `homingRange` (голова видна и не выше нас) и наводит падение на голову (`KnightMovement.SlamHoming`). Коснулись головы → `Pin`, скелет замирает (`SkeletonAI.Freeze`), игрок неуязвим (`PlayerHealth.invulnerable`), через `crushTime` — `crushDamage` по голове, событие **`HeadCrushed`** (UI `CrushText` пишет «SHATTERED!»). На `Slammed(высота)` — урон по кругу (`Damage`, `Radius`, `Falloff` — чистые функции), отброс, `SkeletonAI.Shove`, толчок камеры, пыль цвета поверхности (`SurfaceColor.Sample`). Звуки `Resources/Sounds/Player/Slam/head_crush`, `slam_land` (синтез — `tools/audio/slam_sounds.py`).

**Тесты.** `PlayerSlamTests`, `HeadCrushTests`.

## PlayerSlide.cs

**Назначение.** Удар ногой в подкате (движение — `KnightMovement`). Каждому `IDamageable` перед ногами — урон и отброс один раз за подкат (× `PlayerStatusEffects.DamageMultiplier`); толпа скелетов расступается (`SkeletonAI.Shove`), столкновения с их капсулами отключены до конца подката. От первого лица снизу выезжает правая нога (кусок модели) или спрайт ноги (`SetLegSprite` — солдат в берцах на `Lvl3_Bridge`).

**Событие.** `KickedTarget(Collider, bool)` → `KickStreak`. Свойства `FootVisible`, `FootWorld`, `SpriteLeg`, `IsSliding` (читают `StreakSmoke`, `TutorialDirector`, `LarpArtillery`).

## StreakSmoke.cs

Дым стрика в аниме-стиле: клубы с контуром и цветные штрихи цвета ступени. От первого лица — у ноги в кадре (система частиц в координатах камеры), от третьего — шлейф в мире; `Burst(point, color, levelUp)` на каждом сбитом. Текстуры рисуются кодом; материал — копия `ItemUser.smokeMaterial` (чтобы шейдер точно попал в сборку). Создаётся `StreakSmoke.Create(streak)`.

## SurfaceColor.cs

Цвет поверхности в точке попадания луча: цвет материала × пиксель текстуры (если текстура читаемая и это `MeshCollider`) или средний цвет текстуры (уменьшение на GPU до 8×8, кеш); для нескольких материалов — по треугольнику. Нет рендерера или графики (headless) — `fallback`. `Sample(hit, fallback)`, `Tint(material)`, `Dust(surface)`. Используют `PlayerSlam`, `PlayerSlamTests`.

## ThirdPersonCamera.cs

V (`toggleKey`, через `KeyBindings`) — вид от 1-го/3-го лица; на скейте камера и так от третьего. В 3-м лице модели оружия у камеры прячутся, стрельба идёт по центру экрана. `[DefaultExecutionOrder(150)]`. Пока в руках автомат (`RifleControls.Current`), V занят переключением режима огня. Читают `CameraBob`, `ItemUser`, `PlayerSlide`, `LarpArtillery`.
