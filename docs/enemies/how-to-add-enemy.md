# Как добавить новый тип врага

Инструкция для врагов на базе скелета (`Assets/Game/Scripts/Enemies/`). Новый тип — это, как правило,
новая модель + набор клипов + вариант в `SkeletonCreepBuilder` + (при необходимости) новая роль в `SkeletonAI`
и новые расчёты в `SkeletonTactics`.

## 1. Из чего состоит враг

| Скрипт | Ответственность |
|---|---|
| `SkeletonCreep` | «Тело»: включает оружие из `WeaponSocket.R`, раскрашивает щит, гоняет параметры Animator (`Speed`, `Strafe`, `Attack`, `Hit`, `Fidget`, `Die`, `Blocking`, `Parry`, `BlockHit`), поднимает события `AttackHit`, `ArrowReleased`, `AttackStarted`, обрабатывает смерть через `Damageable`. |
| `SkeletonAI` | Логика: роль (`Melee` / `Shield` / `Archer`), обнаружение игрока, движение через `CharacterController`, атаки, реакции на удар, поведение щита и лука. |
| `SkeletonTactics` | Чистые расчёты без сцены: прицел лучника, дистанция, попадание удара, реакция щита. Покрывается тестами `SkeletonTacticsTests`. |
| `SkeletonDeath` | Физическая смерть: рассыпание на кости, рэгдолл, `RagdollThenBones`, либо анимация. |
| `BowRig` | Тетива и наложенная стрела лучника (по событиям клипов `OnArrowTake` / `OnArrowNock` / `OnArrowRelease`). |
| `SkeletonCreepBuilder` | Редакторный инструмент: собирает Animator-контроллер и префаб из модели и клипов Mixamo. |

## 2. Подготовка ассетов

1. Модель положить в `Assets/Game/Assets/enemies/<Folder>/<Model>.fbx` (как `Skeleton`, `SkeletonArcher`, `SkeletonShield`).
2. Анимации Mixamo — в `Assets/Game/Assets/Animations/Mixamo/` (импортируются `MixamoClipImporter`).
   Имена клипов — по шаблону `<роль>_<действие>` (`creep_walk`, `archer_shoot`, `shield_block_idle`).
3. Свои клипы (например, `Parry`) можно держать прямо в FBX модели — `ClipFinder` сначала ищет их там.
4. Звуки — в `Assets/Game/Assets/Sounds/Skeleton/` с префиксами `bones_crack_`, `skeleton_swing_`,
   `skeleton_bow_`, `skeleton_draw_`.
5. События анимаций, которые слушает код:
   - `OnAttackHit` — удар достал цель (для ближнего боя);
   - `OnArrowRelease` — стрела выпущена (для лучника);
   - `OnArrowTake` / `OnArrowNock` / `OnArrowRelease` — для `BowRig`.

## 3. Добавление варианта в `SkeletonCreepBuilder`

В `Assets/Game/Scripts/Editor/SkeletonCreepBuilder.cs` добавьте новый элемент в массив `Variants`:

```csharp
new Variant
{
    Folder = "SkeletonBrute", Model = "SkeletonBrute", Prefab = "SkeletonBrute",
    Health = 120f, Role = SkeletonAI.Role.Melee,
    Move = new[] { ("brute_idle", 0f, 0f), ("brute_walk", 0f, 0.6f), ("brute_run", 0f, 3.5f) },
    Walk = 0.6f, Run = 3.5f, RunDistance = 5f,
    Attacks = new[] { "brute_attack1", "brute_attack2" },
    Hit = "brute_hit", Deaths = new[] { "brute_death" },
},
```

Поля `Variant`:

- `Folder`, `Model`, `Prefab` — пути внутри `Assets/Game/Assets/enemies/`;
- `Health` — `maxHealth` у `Damageable`;
- `Role` — роль в `SkeletonAI`;
- `Move` — точки BlendTree: `(клип, скорость вбок, скорость вперёд)` в м/с, **как шаг в анимации** (иначе ноги скользят);
- `Walk`, `Run`, `RunDistance`, `Strafe` — скорости для `SkeletonAI`;
- `Attacks` — имена клипов; цепочка клипов — через `+` (например, `archer_draw+archer_aim+archer_shoot`);
- `Hit`, `Fidget`, `Deaths` — клипы реакций и смертей;
- `Shield = true` — если у врага есть щит (тогда `SkeletonCreepBuilder` соберёт раскраски и выровняет щит в руке).

Затем: **Tools → BeerAndDragon → Build Skeleton Enemies**. Соберутся `<Model>.controller` и `<Prefab>.prefab`.
Проверить в сцене: **Tools → BeerAndDragon → Spawn Skeletons Near Player**.

## 4. Новая роль в `SkeletonAI`

Если поведение не сводится к `Melee` / `Shield` / `Archer`:

1. Добавьте значение в `SkeletonAI.Role`.
2. В `Update()` добавьте ветку выбора поведения рядом с `if (role == Role.Archer) ArcherUpdate(...) else MeleeUpdate(...)`.
3. Реализуйте метод `XxxUpdate(...)` по образцу `MeleeUpdate` / `ArcherUpdate`:
   - проверка `busyUntil` (анимация занята);
   - движение через `MoveTowards` / `Move` / `Circle` / `Stand`;
   - атака через `creep.Attack()` (возвращает длительность) и `nextAttack`;
   - поворот через `Face` / `TurnTo`.
4. Урон наносите в обработчике `creep.AttackHit` (или `creep.ArrowReleased` для стрелков) — не в `Update`.
5. Реакцию на удар — в `OnDamaged` (вздрогнуть через `creep.Hit()`, при необходимости — блок/парирование).

## 5. Новые расчёты в `SkeletonTactics`

Любую «математику» ИИ (прицел, дистанции, попадание, реакция щита) выносите в `SkeletonTactics` —
это чистые функции без сцены, их легко покрыть тестами в `Assets/Game/Tests/Editor/SkeletonTacticsTests.cs`.

Пример: если новому врагу нужен «прыжок на игрока», добавьте метод

```csharp
public static bool CanLeap(Vector3 from, Vector3 to, float maxDistance, float maxHeight) { ... }
```

и тест на него.

## 6. Смерть

По умолчанию `SkeletonDeath` работает в режиме `Bones` (рассыпание). Режимы:

- `Animation` — играет клип смерти из контроллера;
- `Ragdoll` — рэгдолл;
- `Bones` — рассыпается на кости;
- `RagdollThenBones` — падает рэгдоллом и через `ragdollTime` рассыпается.

Если у модели нет скин-мешей с Read/Write или нестандартный скелет — используйте `Animation`.
Оружие из `WeaponSocket.R` падает отдельным предметом автоматически.

## 7. Чек-лист

- [ ] Модель и клипы лежат в ожидаемых папках, имена клипов совпадают с `Variant`.
- [ ] В `Variant.Move` скорости соответствуют шагу в анимациях.
- [ ] В клипах атак есть событие `OnAttackHit` (или `OnArrowRelease` для стрелков).
- [ ] `SkeletonAI` знает новую роль (если добавляли).
- [ ] Расчёты вынесены в `SkeletonTactics` и покрыты тестами.
- [ ] `Tools → BeerAndDragon → Build Skeleton Enemies` проходит без ошибок.
- [ ] `Tools → BeerAndDragon → Spawn Skeletons Near Player` — враг виден, атакует, умирает.
- [ ] `python ci/check_repo.py` и EditMode-тесты зелёные.

## Враг-спрайт без модели (пример: фурри)

Если у врага нет модели и анимаций, можно сделать его плоской картинкой, всегда повёрнутой к камере, как фурри:

| Файл | Что делает |
|---|---|
| `Enemies/FurryEnemy.cs` | Погоня через `CharacterController`, удар вблизи (замах → урон `PlayerHealth` → звук «nya» и надпись «NYAA~»), отлёт от ударов, смерть (крик, полёт с вращением, падение плашмя). Картинка — дочерний квад `Sprite`, «бег» — подпрыгивание и покачивание. |
| `Enemies/FurryTactics.cs` | Чистые расчёты: достал ли удар, направление бега с обходом, поза бега. Тесты — `FurryTests`. |
| `Enemies/FurrySpawnZone.cs` | Зона появления, как `SkeletonSpawnZone` (точки берёт из `SkeletonSpawnZone.PickPoints`). |
| `Editor/FurrySetupTool.cs` | Материалы (URP Unlit, вырезка по альфе), префаб `Prefabs/Enemies/Furry`, зоны на Lvl1. |

Картинки — `Assets/Game/Assets/enemies/Furries/furry_N.png` (прозрачный фон, фильтр Point), звуки —
`Assets/Game/Assets/Sounds/Furry/` (источники в `CREDITS.txt`). Новая картинка `furry_9.png` подхватится сама после
**Tools → BeerAndDragon → Build Furry Enemy**: на каждую картинку — свой материал (не `MaterialPropertyBlock`, его
сбрасывает вспышка урона `Damageable`). Камера ищется через `FurryEnemy.ViewCamera()`: у камеры игрока нет тега
`MainCamera`, поэтому `Camera.main` в игре пуст.
