# Weapons и BulletHoles: оружие, магазин, декали

[← К оглавлению](README.md) · Сценарий: [оружие](scenarios.md#3-оружие-стрельба-перезарядка-декали), [пробы](scenarios.md#6-диагностические-пробы)

Папка `Assets/Game/Scripts/GunScript/`. По карте модулей:

| Модуль | Файлы |
|---|---|
| **Weapons** | `Weapon.cs` (+ интерфейс `IDamageable`), `AmmoMagazine.cs`, `WeaponSounds.cs`, `Sword.cs`, `SwordTrail.cs`, `WeaponSwitcher.cs`, `WeaponSway.cs`, `Damageable.cs`, `RandomSpin.cs`, `RifleControls.cs` |
| **BulletHoles** | `BulletHoles.cs`, `BulletHoleProbe.cs` |
| **Lab** | `ShotTable.cs` (+ `ShotTableRace`), `ShotTableJobs.cs` |

## Иерархия объектов игрока

Её собирает редакторный инструмент `WeaponSetupTool` (меню Tools › BeerAndDragon, см. [editor-tools.md](editor-tools.md)):

```
PlayerCam (Camera + CameraPOV)
  WeaponHolder (WeaponSwitcher, WeaponSway)
    Shotgun (Weapon)
      Kick   ← recoilTransform: отдача и наклон при перезарядке
        Model
        Muzzle ← muzzlePoint
    Sword (Sword)
      Pivot  ← swingPivot
        Model
```

## Граф зависимостей

```mermaid
graph LR
  Inventory["Inventory (Items)"] -->|Equip имя| WeaponSwitcher
  WeaponSwitcher -->|SetActive| Weapon
  WeaponSwitcher -->|SetActive| Sword
  Weapon --> AmmoMagazine
  Weapon -->|SetupBulletHoles| ObjectPoolFactory["ObjectPoolFactory (Core)"]
  Weapon --> GameConfig["GameConfig: decalPool, decalLimit"]
  Weapon --> BulletHoles
  BulletHoles --> IObjectPool["IObjectPool (Core)"]
  Weapon -->|Start| BulletHoleProbe
  BulletHoleProbe --> ProbeRunner["ProbeRunner (Diagnostics)"]
  Weapon --> WeaponSounds
  Weapon -->|AddRecoil| CameraPOV["CameraPOV (MainKnight)"]
  Weapon -->|IsGrounded| KnightMovement["KnightMovement (MainKnight)"]
  Weapon -->|DamageMultiplier| PlayerStatusEffects["PlayerStatusEffects (Player)"]
  Weapon -->|TakeHit / TakeDamage| IDamageable
  Sword -->|TakeHit / TakeDamage| IDamageable
  Sword --> SwordTrail
  Damageable -.реализует.-> IDamageable
  RifleControls -->|fireMode| Weapon
  AmmoPickup["AmmoPickup (Items)"] -->|AddAmmo| Weapon
  GameHUD["GameHUD, WeaponFrame (UI)"] -->|CurrentAmmo, ReserveAmmo| Weapon
  Weapon -.проверка.-> Lock["PlayerInputLock, ItemWheel.IsOpen"]
```

---

## Weapon.cs

**Назначение.** Универсальное огнестрельное оружие: дробовик, мушкет, пистолет, АК — один компонент с разными значениями в инспекторе. В том же файле объявлен интерфейс **`IDamageable { void TakeDamage(float amount); }`** — общий контракт урона для всего проекта.

**Режимы огня** (`enum FireMode`): `Automatic` (держать), `SemiAuto` (клик — выстрел), `Manual` (после выстрела передёрнуть `manualCycleKey = Q`, или `autoCycleAfterFire`).

**Группы настроек.** Скорострельность (`roundsPerMinute`); выстрел (`pelletsPerShot` > 1 — дробь, `damage` на дробину, `range`, `hitMask`, `hitForce`); падение урона (`falloffStart/End`, `minDamageMultiplier`); разброс (`baseSpreadAngle`, рост `spreadPerShot` до `maxSpreadAngle`, восстановление); отдача камеры и модели; толчок игрока назад `selfKnockback` (shotgun jump) с ослаблением в воздухе (`airKnockbackFalloff`, `maxKnockbackRiseSpeed`); магазин (`ammoType`, `magazineSize`, `reserveAmmo`, `maxReserveAmmo`, `infiniteReserve`, `reloadTime`, `reloadOneByOne`, `autoReloadWhenEmpty`); трассеры; VFX/SFX; декали (`bulletHolePrefab`, `decalOffset`, `decalLifetime`, `decalIgnoreLayers`); триггеры аниматора.

**Жизненный цикл.**
- `Awake()` — создаёт `AmmoMagazine` из полей; неверные настройки (`ArgumentOutOfRangeException`) → `[ERROR][Weapon]`, `enabled = false`, игра продолжается (FR-WPN-04.1). Находит камеру, `CameraPOV`, `Rigidbody` и `KnightMovement` владельца. Вызывает `SetupBulletHoles()`.
- `SetupBulletHoles()` — **точка сборки пула декалей**: `ObjectPoolFactory.Create(GameConfig.DecalPoolKind, …, GameConfig.DecalLimit, PoolOverflow.ReuseOldest, onGet: SetActive(true), onRelease: SetActive(false))`, `Prewarm(limit)`, затем `new BulletHoles(pool, decalOffset, decalLifetime, flipDecalNormal)`. Декали создаются под объектом `[BulletHoles] <имя оружия>`.
- `Start()` — `BulletHoleProbe.RunIfRequested(bulletHoles, args)`.
- `Update()` — сброс `airShots` на земле, `TickReload()`, `HandleInput()`, `bulletHoles.Tick(Time.time)`, спад разброса, `UpdateViewKick()`.
- `OnDisable()` — смена оружия: `StopAllCoroutines`, `CancelReload()`, сброс отдачи (FR-WPN-07).

**Выстрел.** `HandleInput` (выходит при `PlayerInputLock.Locked` или `ItemWheel.IsOpen`; клавиши через `KeyBindings.Map`) → `TryFire()` → `AmmoMagazine.TryFire()`:
- `Blocked` — ничего; `Empty` — щелчок (`PlayEmptyFeedback`, не чаще `EmptyClickInterval = 0.2 с`) и автоперезарядка;
- `Fired` → `Fire()`: для каждой дробины `SpreadDirection(forward, конус)` → `FireSinglePellet` → `RaycastIgnoringOwner` (`RaycastNonAlloc` в буфер на 16, пропуск своих коллайдеров и `InvisibleWall.Is`) → урон `damage × FalloffMultiplier × PlayerStatusEffects.DamageMultiplier`: у `Damageable` — `TakeHit(dmg, point, impulse)`, у других `IDamageable` — `TakeDamage(dmg)`; толчок `Rigidbody`; `impactPrefab`; `SpawnBulletHole` → `bulletHoles.Place(...)`. Потом `ApplyRecoil` (`CameraPOV.AddRecoil`, отдача модели, `SelfKnockback`) и `PlayFireFeedback` (звук, вспышка).

**Публичное API.** `CurrentAmmo`, `ReserveAmmo`, `MagazineSize`, `MaxReserveAmmo`, `InfiniteReserve`, `IsReloading`, `BulletHoles`; `AddAmmo(n)` → сколько взято; `SetAmmo(mag, reserve)` (чекпоинт/сохранение); статические `SpreadDirection`, `FalloffMultiplier`, `CreateEmptyClick`, `SelfKnockback(aimDir)`.

**Используют.** `Inventory`/`InventorySnapshot` (патроны в сохранении), `AmmoPickup`, `GameHUD`, `RifleControls`, `KnightAnimator`, `WeaponGift`, `Level3Castle`, тесты `WeaponTests`. `IDamageable` реализуют `Damageable`, `PlayerHealth`, `TrainingDummy` (туториал) и `WendigoBoss`.

**Подводные камни.**
- У каждого оружия **свой** пул декалей на `decalLimit` объектов: при двух огнестрельных оружиях с префабом в сцене может стоять до `2 × decalLimit` декалей. Поле `maxDecals` с CR-001 не используется.
- Вспышки, трассеры, эффекты попадания создаются `Instantiate` + `Destroy` — пул только для декалей.
- `Start()` (и `-decalProbe`) выполняется при первом включении объекта. `WeaponSwitcher` выключает всё оружие в `Awake`, поэтому проба запускается, когда оружие впервые достают.
- Декаль не ставится на `Rigidbody`, на `CharacterController` (капсула врага) и на слои `decalIgnoreLayers`.
- `AmmoMagazine` создаётся лениво через свойство `Ammo`: в EditMode-тестах `Awake` не вызывается.

## AmmoMagazine.cs

**Назначение.** Правила магазина и запаса (FR-WPN-01, 03, 03.1, 04, 07) на чистом C# без Unity: время приходит параметром `now`, поэтому всё проверяется тестами без сцены. Содержит `enum FireResult { Fired, Empty, Blocked }`.

**API.** Конструктор `(magazineSize ≥ 1, reserve ≥ 0, maxReserve ≥ 0, reloadTime — конечное ≥ 0, infiniteReserve, oneByOne)` бросает `ArgumentOutOfRangeException`; `TryFire()`; `TryStartReload(now)` (не начинается, если уже идёт, магазин полон или запас пуст); `Tick(now)` → сколько патронов перенесено (граница включается: при `now == start + ReloadTime` патроны уже в магазине; в режиме «по одному» — по патрону за `ReloadTime`); `CancelReload()` (перенесённые патроны остаются); `AddAmmo(n)` → сколько влезло до `MaxReserve`; `Restore(mag, reserve)`.

**Подводный камень.** Исправленный дефект DEF-1: `reloadTime = +∞` проходил проверку `≥ 0`, и перезарядка не завершалась; теперь это ошибка. Стартовый запас может быть больше `MaxReserve` — тогда коробки не подбираются, пока запас не уменьшится.

**Тесты.** `AmmoMagazineTests` (и пограничные случаи в `ZoneDiagnosticsTests`).

## BulletHoles.cs

**Назначение.** Потребитель пула: ставит декаль в точку попадания и снимает по истечении `lifetime`. Знает только `IObjectPool<GameObject>`.

**Как устроен.** Кольцевой буфер `ring`/`expireAt` на `pool.Capacity` элементов (без аллокаций). `Place(point, normal, spin, now)`: `pool.Get()`; если буфер полон — пул уже забрал самую старую декаль (политика `ReuseOldest`), и она же первая в очереди, поэтому голова сдвигается; позиция `point + normal × offset`, поворот `LookRotation(±normal) × spin`. `Tick(now)` возвращает в пул истёкшие с головы очереди. `lifetime = 0` — декаль живёт, пока пул не заберёт её.

**Подводный камень.** Работает правильно, только если пул создан с `ReuseOldest` и **используется только этим объектом**: иначе порядок выдачи пула и порядок очереди расходятся. Проба `-decalProbe` пользуется тем же объектом, что и выстрелы, — это сделано намеренно.

## BulletHoleProbe.cs

**Назначение.** Воспроизводимый прогон модуля-кандидата ПЗ-2 (ADR-002): `-decalProbe N`. Ставит N декалей через тот же `BulletHoles` в фиксированные точки сетки под уровнем (`y = -500`).

**API.** `RunIfRequested(holes, args)`: без аргументов серии — один замер в журнал (`Run`, формат ПЗ-2); с `-probeRepeat/-probeOut/-probeQuit/-probeDelay/-probeWarmup` — серия через `ProbeRunner.Begin("decalProbe", Header, …)`. `Measure(holes, n, now)` — прогрев на `Capacity` постановок, `GC.Collect()`, замер `Profiler.GetMonoUsedSizeLong()` и `Stopwatch` на N постановок. Столбцы: `rep, pool, n, capacity, created, active, recycled, heapPlusBytes, timeMs`.

**Подводный камень.** `GC.GetAllocatedBytesForCurrentThread` в Mono плеера всегда 0, поэтому меряется прирост кучи. Если сборщик мусора сработал во время прогона — `heapPlusBytes = -1` («н/д»).

## Damageable.cs

**Назначение.** Простое здоровье для врагов, бочек, манекенов; реализует `IDamageable`.

**API.** `maxHealth`, `destroyOnDeath`, `destroyDelay`, `deathEffectPrefab`; `damageMultiplier` (щит в блоке < 1, парирование 0); `Health`, `IsDead`, `LastHitPoint`, `LastHitImpulse`; `TakeDamage(amount)`, `TakeHit(amount, point, impulse)`; события **`Damaged(float)`** (каждое попадание, урон до множителя) и **`Died`** (один раз).

**Используют.** Враги (`SkeletonAI`, `SkeletonCreep`, `SkeletonDeath`, `SkeletonSounds`, `FurryEnemy`, `SkeletonArmy`), `DialogueNpc`, `PlayerSlam`, `PlayerSlide`, `Sword`, `Weapon`, редакторные инструменты.

**Подводный камень.** Вспышка урона через `MaterialPropertyBlock`; при выключении вспышки `SetPropertyBlock(null)` стирает **все** свойства блока на рендерере, не только цвет.

## Sword.cs

**Назначение.** Меч ближнего боя с процедурной анимацией (без аниматора): пивот проходит позы `start → mid → end`, удары чередуются справа/слева.

**Фазы удара.** `StartSwing(multiplier)` → замах (`windupTime`) → `BeginStrike()` (свист, `CameraPOV.AddRecoil`, шлейф `SwordTrail.Emitting = true`) → дуга (`swingDuration`, в момент `hitMoment` — `DoHit()`) → возврат с перехлёстом (`EaseOutBack`, `recoveryTime`). Зажатый удар дольше `chargeTime` — тяжёлый, `chargedMultiplier = 2`.

**`DoHit()`.** `Physics.OverlapSphereNonAlloc` перед камерой, фильтр по дистанции `attackRange` и углу `attackAngle`; каждого `IDamageable` и каждый `Rigidbody` — один раз за взмах (`hitThisSwing`); урон × `PlayerStatusEffects.DamageMultiplier`. При попадании — звук, **пого** (`TryPogo`: удар вниз в воздухе подбрасывает игрока), при попадании по врагу — толчок камеры и стоп-кадр `HitStop` (`Time.timeScale = hitStopScale`).

**Члены для других.** `IsSwinging`, `IsCharging`, `SwingProgress`, `SwingMirrored` — их читает `KnightAnimator` (руки рыцаря), `TutorialDirector`, `SkeletonAI` (реакция на удар).

**Подводные камни.** `HitStop` трогает `Time.timeScale`: возвращает 1, только если масштаб всё ещё равен `hitStopScale` (не сбивает паузу). `ClosestPoint` не работает с невыпуклыми `MeshCollider` и террейном — для них берутся `bounds`.

## SwordTrail.cs

Шлейф клинка: лента между основанием и кончиком за последние `lifetime` секунд, точки в пространстве объекта меча (не размазывается при беге). Создаётся из `Sword` через `SwordTrail.Attach(меч, пивот)`; свойство `Emitting`. Материал делает прозрачным `ItemUser.SetupTransparent` (из модуля Items).

## WeaponSwitcher.cs

**Назначение.** На `WeaponHolder`; все прямые дети — оружие. В `Awake` запоминает позы покоя и выключает всех детей.

**API.** `Equip(имя)` — включает ребёнка с этим именем (остальных выключает), ставит его ниже на `equipDropDistance` и в `Update` поднимает к позе покоя; пустое имя — убрать оружие. `Register(transform)` — новое оружие посреди игры (АК от Астольфо, `WeaponGift`). `CurrentWeapon`, `CurrentName`.

**Связи.** Решает, что достать, **`Inventory`** (клавиши 1..9, колесо). В `Start`, если в сцене нет `Inventory`, достаёт первое оружие. Из-за этого цикл Items ↔ Weapons на карте модулей. Читают: `GameHUD`, `WeaponFrame`, `KnightAnimator`, `ThirdPersonCamera`, `SkaterController`, `ItemUser`, `TutorialDirector`, `LarpArtillery`, `WendigoFight`.

## WeaponSway.cs

Покачивание оружия: отставание от мыши (sway) и качание при беге (bob). На `WeaponHolder`; находит `Rigidbody` и `KnightMovement` сам; молчит при `PlayerInputLock` и открытом `ItemWheel`.

## WeaponSounds.cs

Звуки дробовика, синтезированные в коде, пока нет записей. `SynthShot(seed)`, `SynthReload()` возвращают отсчёты (моно −1..1) и не трогают аудиосистему — их проверяет `WeaponSoundsTests`; `RandomShot()`, `Reload`, `ToClip(...)` оборачивают в `AudioClip`. `ReloadEvents` — моменты щелчков перезарядки. Шум с фиксированным seed. В batch-режиме (`Application.isBatchMode`, CI) `Weapon` звуки не создаёт. Экспорт в WAV — редакторный `WeaponSoundsExport`.

## RandomSpin.cs

Для вспышки выстрела: при появлении случайный поворот вокруг оси ствола и размер из `scaleRange`. Вешается на префаб вспышки, который делает `GeneratedAssets` (Editor).

## RifleControls.cs

**Назначение.** Управление АК-47 (Lvl3) поверх `Weapon`, `[RequireComponent(typeof(Weapon))]`. ПКМ (`aimKey`) — прицеливание: `aimPivot` едет к центру экрана, FOV чуть меньше (`PlayerStatusEffects.AimFovScale`), разброс и отдача меньше, перекрестие гаснет. `modeKey = V` — одиночные/очередь (`Weapon.fireMode`), подпись через `HudMessages`.

**Статика.** `Current` (включённый экземпляр), `AimAmount` (0..1) — его читают `GameHUD` и `ThirdPersonCamera` (пока в руках автомат, V не переключает вид). `ForceAim`, `SetAim(amount)`, `ToggleMode()`, `Automatic`. Настраивает `Level3Castle` (Editor).

## ShotTable.cs

Модуль **Lab** (МДК.01.04 ПЗ-4). Два статических класса.

**`ShotTable`** — таблица кучности дробовика методом Монте-Карло: для дистанций 1…32 м (`DefaultDistances`) считает попадания 12 дробин (`Pellets`) из S выстрелов в круглую мишень. Модель разброса — та же, что в `Weapon.SpreadDirection` (θ = √u · конус, φ = 2πv). Случайные числа выводятся из номера выстрела и дробины хеш-функцией (`Hash` — lowbias32), поэтому результат не зависит от числа потоков: последовательная и параллельные версии дают одинаковые целые счётчики. Методы: `PelletOffset`, `Hits`, `Accumulate(from, to, …)` (ядро без общих данных), `Sequential`, `Bound(shots, parts, part)`, `Checksum`.

**`ShotTableRace`** — опыт с разделяемым изменяемым состоянием: потоки (`Thread`) складывают попадания и промахи в общую сводку. Варианты `Racy` (чтение → пауза `windowSpins` → запись, теряет обновления), `Lock`, `Interlocked`, `Local` (своя сводка у потока, объединение под одной блокировкой). `Summary.InvariantHolds`: попадания + промахи = выстрелы × 12 × число дистанций.

## ShotTableJobs.cs

Параллельная версия на Unity Job System. `IJobParallelFor` `ChunkJob`: S выстрелов делятся на `parts` непрерывных диапазонов, каждый индекс задачи пишет только свою строку `Partial` (`[NativeDisableParallelForRestriction]`), объединение — в главном потоке после `Complete()`. `Parallel(shots, coneDeg, radius, distances, threads, parts)` временно ставит `JobsUtility.JobWorkerCount = threads − 1` и возвращает прежнее значение в `finally`. Без Burst: внутри то же управляемое ядро `ShotTable.Accumulate` (в комментарии объяснено: чтение `NativeArray` во внутреннем цикле в Mono без Burst дороже). `Workers` — текущее число рабочих потоков для журнала условий.

**Тесты.** `ShotTableTests` (совпадение версий, инвариант гонки).
