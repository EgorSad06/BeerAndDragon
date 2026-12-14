# Enemies: скелеты, фурри, зоны появления

[← К оглавлению](README.md) · Сценарий: [здоровье, предметы, враги](scenarios.md#4-здоровье-предметы-инвентарь-враги)

Папка `Assets/Game/Scripts/Enemies/`, модуль **Enemies** (12 файлов). Два вида врагов:
- **скелеты** — 3D-модели с `Animator` (анимации Mixamo), три роли: крип (`Melee`), щитовик (`Shield`), лучник (`Archer`);
- **фурри** — плоская картинка-билборд, бегает и бьёт вблизи.

Здоровье у всех — общий `Damageable` из GunScript ([weapons.md](weapons.md#damageablecs)), поэтому дробовик, меч, подкат и удар с неба бьют врагов одинаково. Префабы собирают редакторные инструменты (`SkeletonCreepBuilder`, `FurrySetupTool`, см. [editor-tools.md](editor-tools.md)); модели скелетов — скрипты Blender `tools/blender/skeleton_psx.py`, `skeleton_archer.py`, `skeleton_shield.py`.

## Граф

```mermaid
graph TD
  EventZone["EventZone.onEnter (MainKnight)"] -.может вызвать.-> SSZ
  CastleSection["CastleSection (Level)"] -->|Spawn, Manual| SSZ[SkeletonSpawnZone]
  SSZ -->|Instantiate| Creep[SkeletonCreep]
  SSZ -.триггер по дистанции.-> PH["PlayerHealth (Player)"]
  FSZ[FurrySpawnZone] -->|PickPoints| SSZ
  FSZ -->|Instantiate| Furry[FurryEnemy]
  AI[SkeletonAI] --> Creep
  AI --> Tactics[SkeletonTactics]
  AI -->|читает IsSwinging, SwingProgress| Sword["Sword (GunScript)"]
  AI -->|AttackHit: TakeDamage| PH
  AI -->|ArrowReleased: Launch| Arrow[SkeletonArrow]
  Arrow -->|IDamageable.TakeDamage| PH
  Creep -->|Died| Death[SkeletonDeath]
  Death --> Remains[SkeletonRemains]
  Death --> BowRig
  Creep -->|AttackStarted, ArrowReleased| Sounds[SkeletonSounds]
  Creep --> Dmg["Damageable (GunScript)"]
  Furry --> FurryTactics
  Furry --> Dmg
  Furry -->|TakeDamage| PH
  Furry -.MazeNav.Current.-> MazeNav["MazeNav (Level)"]
  Player["PlayerSlide, PlayerSlam (Player)"] -->|Shove, Freeze| AI
  KickStreak["KickStreak (Player)"] -.считает сбитых.-> AI
```

---

## SkeletonCreep.cs

**Назначение.** Тело скелета: оружие, анимации, щит, смерть. `[RequireComponent(typeof(Animator))]`.

**Что делает.**
- Оружие: на кости `WeaponSocket.R` (`SocketName`) лежат все одноручные из пака (`Weapon_*`), включается заданное в `weapon` или случайное (`CurrentWeapon`, `WeaponNames`).
- Анимации (`<модель>.controller`): параметры `Speed`/`Strafe`, триггеры `Attack` (случайный из `attackClips`), `Hit`, `Fidget`, `Die` (случайная из `deathVariants`).
- Щит (меш `ShieldMesh`): раскраска `shieldPaints`/`SetShieldPaint`; `SetBlocking(on)` — проходит только `blockedDamage`; `Parry()` — первые `parryTime` секунд урон 0 (через `Damageable.damageMultiplier`).
- События: **`AttackStarted(float до удара)`** (свист в `SkeletonSounds`), **`AttackHit`** (удар достал — слушает `SkeletonAI`), **`ArrowReleased`** (стрела выпущена).
- Смерть по `Damageable.Died`: коллайдеры выключаются, `SkeletonDeath.Play()` (кости или рэгдолл) или анимация смерти; тело удаляет `Damageable` (`destroyDelay`).

**Используют:** `SkeletonAI`, `SkeletonDeath`, `SkeletonSounds`, `SkeletonArrow`, `SkeletonSpawnZone`, `SkeletonArmy`, `CastleSection`, `DialogueNpc`, `KickStreak`, `SkeletonCreepBuilder`.

## SkeletonAI.cs

**Назначение.** ИИ скелетов, одна логика на три роли (`enum Role { Melee, Shield, Archer }`; роль и скорости ставит `SkeletonCreepBuilder`). `[RequireComponent(typeof(SkeletonCreep), typeof(CharacterController))]`.

**Поведение.**
- Замечает игрока в `sightRange` при прямой видимости или когда его ранили; теряет дальше `loseRange`.
- Крип: бежит/идёт к игроку, в `attackRange` бьёт; урон — по событию `AttackHit`, если игрок в досягаемости (`SkeletonTactics.InStrike`, `InReachHeight`).
- Щитовик: между ударами обходит боком; следит за мечом игрока (`Sword.IsSwinging`, `SwingProgress`) в `threatRange`: замах — щит (`SetBlocking`), начало удара — иногда парирование и ответный удар (`SkeletonTactics.ReactToThreat`).
- Лучник: держит дистанцию `minRange..maxRange` (`ArcherMove`), смещается боком, стреляет `SkeletonArrow` с упреждением и навесом (`AimDirection`).
- Вздрагивает от удара (не чаще `hitReactCooldown`), в покое крип «почёсывается».
- Движение — `CharacterController` с гравитацией; если запечён NavMesh — по пути, иначе напрямую. Скелеты расталкиваются (`personalSpace`).

**Публичное для игрока.** `Shove(Vector3 velocity)` (отброс от подката/удара с неба, гасится `shoveDamping`), `Freeze(float seconds)` (удар в голову, `PlayerSlam`). Путь по NavMesh — `NavMesh.CalculatePath` с `SamplePosition` у концов.

**Цель.** Игрока находит через `FindFirstObjectByType<PlayerHealth>()`.

## SkeletonTactics.cs

Чистые расчёты ИИ (без сцены, тесты `SkeletonTacticsTests`): `AimDirection` (упреждение и навес), `ArcherMove` → `enum RangeMove`, `InReachHeight`, `InStrike`, `ReactToThreat` → `enum ShieldReaction`.

## SkeletonArrow.cs

Стрела лучника: летит с гравитацией, попадание — лучом от наконечника. По `IDamageable` (игрок) — урон и исчезает; в стену — втыкается и исчезает через `stuckTime`. Других скелетов не ранит, сквозь `InvisibleWall` пролетает. `Launch(velocity, damage, shooter)`. Модель — `Arrow.fbx`.

## SkeletonDeath.cs

Смерть физикой (вызывает `SkeletonCreep`). `enum Mode { Bones, Ragdoll, RagdollThenBones, Animation }`. `Bones` — меш режется по весам костей на куски с `Rigidbody` (кеш один раз на модель, вложенный `PieceBuilder`); куски у точки удара (`Damageable.LastHitPoint/LastHitImpulse`) разлетаются. `Ragdoll` — `Rigidbody` + `CharacterJoint` на кости, `Animator` выключается. Оружие падает отдельно, лук сбрасывается через `BowRig`. Останки лежат `remainsTime`, потом `SkeletonRemains`. С игроком останки не сталкиваются. `Play()`, `Shattered`, `IsRagdoll`, `Remains`.

**Подводный камень.** Нарезка меша — при первой смерти модели, это заметная разовая работа на кадре смерти.

## SkeletonRemains.cs

Останки: лежат `lifetime`, затем физика выключается, они уходят под землю за `sinkTime` на `sinkDepth` и удаляются. `Init(lifetime, sinkTime)`.

## SkeletonSounds.cs

3D-звуки скелета (клипы — `Assets/Game/Assets/Sounds/Skeleton`, назначает `SkeletonCreepBuilder`): хруст костей раз в `rattleInterval`, свист оружия, рассчитанный на кадр удара (`AttackStarted`), скрип тетивы (событие анимации `OnArrowNock`), выстрел (`ArrowReleased`), хруст при смерти (`Damageable.Died`).

## BowRig.cs

Тетива и стрела лучника: анимации Mixamo двигают тело, а кости лука — этот скрипт по событиям клипов `OnArrowTake`, `OnArrowNock`, `OnArrowRelease` (события вставляет `MixamoClipImporter`). Прерванная атака — сброс.

## SkeletonSpawnZone.cs

**Назначение.** Круг радиуса `radius`, в нём **один раз** появляются `creeps`, `shields`, `archers` в случайных точках на земле (луч сверху вниз с высоты `castFrom`), не ближе `minSpacing`. `enum When`: при старте, когда игрок ближе `triggerDistance`, или только по вызову `Spawn()` (`Manual` — для `CastleSection`).

**API.** `Spawn()`, `HasSpawned`, `Spawned`, `Cleared` (все убиты), статическая чистая `PickPoints(count, radius, spacing, rng)` (её же использует `FurrySpawnZone`). Меню GameObject › BeerAndDragon › Skeleton Spawn Zone, радиус — маркером в сцене (`SkeletonSpawnZoneEditor`). Тест — `SkeletonSpawnZoneTests`.

**Подводный камень.** Враги создаются `Instantiate` и удаляются `Destroy` — пул объектов для них не используется.

## FurryEnemy.cs

**Назначение.** Фурри: билборд со случайной картинкой из `skins`, бег — подпрыгивания (`FurryTactics.RunPose`), удар вблизи с замахом `windup`, звук «НЯЯ» и надпись `shout` над головой (шрифт `Resources/UI/Menu/PirataOne-Regular`), упёрся — обходит, от ударов отлетает (`Damageable.LastHitImpulse`), смерть — крик и падение плашмя. `[RequireComponent(typeof(CharacterController), typeof(Damageable))]`; `enum State`.

**Статика.** `ViewCamera()` — камера, к которой поворачиваются все билборды. Её используют много «плоских» объектов вне модуля: `FaceCamera`, `Flipbook`, `SpriteCrowd`, `PartyDancer`, `SkyMoon`, `ExplosionFx`, `FogPatch`, `FirePatch`, `SkateSummoner`, диалоги — отсюда зависимости многих модулей от Enemies.

**Связи.** В лабиринте (`Lvl2_Boombox`) ходит по `MazeNav.Current` (Level). Префаб — `Assets/Game/Prefabs/Enemies/Furry` (Tools › BeerAndDragon › Build Furry Enemy). Тест — `FurryTests`.

## FurryTactics.cs

Чистые расчёты фурри (тесты `FurryTests`): `InReach`, `ChaseDirection` (с обходом `sidestep`), `Stuck`, `RunPose`.

## FurrySpawnZone.cs

Как `SkeletonSpawnZone`, но для `count` фурри; `When.OnStart`/`PlayerNear`. На уровне «Лес» (Lvl1) зоны ставит Tools › BeerAndDragon › Place Furry Zones In Level (`FurrySetupTool`); радиус в сцене — `FurrySpawnZoneEditor`.
