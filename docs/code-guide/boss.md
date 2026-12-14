# Boss: Свинтус (Lvl2_Boombox) и Вендиго (Lvl3_Tower)

[← К оглавлению](README.md)

Папка `Assets/Game/Scripts/Boss/`, модуль **Boss** — 30 файлов, ~7,1 тыс. строк. Здесь два больших боя и их эффекты. Два самых больших файла всего проекта — режиссёры боёв: `WendigoFight.cs` (1681 строка) и `PigBossFight.cs` (985 строк). Оба построены одинаково: **один скрипт-режиссёр с `enum Phase` и корутинами**, который двигает босса, камеру, UI и временно отключает компоненты игрока; отдельные классы — «тупые» исполнители (босс, снаряды, эффекты) и UI. Сцены собирают редакторные инструменты `BoomboxBossArena` и `Level3TowerBoss` ([editor-tools.md](editor-tools.md)).

По подсчёту ссылок Boss сильнее всего зависит от Level (~21) и Player (~18): режиссёры используют `PlayerReach`, `ScreenFade`, `LevelMusic`, `CastleRun.Move`, `TowerRoof`, `KnightMovement`, `CameraPOV`, `CameraBob`, `PlayerInputLock`.

## Бой со Свинтусом (Lvl2_Boombox)

```mermaid
graph TD
  BossArena -->|"игрок в startZone: Begin"| PigBossFight
  PigBossFight --> PigBoss
  PigBossFight --> FlyingCarpet
  PigBossFight --> PigRhythm
  PigBossFight --> PigRhythmUi
  PigRhythmUi --> HighwayGraphic
  PigBoss -->|сносит| Breakable
  PigBoss -->|след| BossExplosion
  Breakable --> Debris
  Breakable --> FloatingPaper
  Breakable --> WreckFire
  Breakable --> BossFx
  PigBossFight -->|"победа: Rise"| BossExitDoor
  BossExitDoor --> SceneEntrance["SceneEntrance (Level) → Lvl2"]
  PigBossFight -->|"РПГ-7"| SpecialItemReveal["SpecialItemReveal (UI)"]
```

Фазы `PigBossFight.Phase`: `Waiting → Board → Intro → Rhythm → Lunge → Lemon → Throw → Reveal → Load → Aim → Shoot → Fire → Victory → Done`.

### BossArena.cs

Арена в библиотеке: пока игрок в `area` — свой свет и туман (солнце сквозь крышу), вышел — возвращается свет лабиринта. Вошёл в `startZone` → `fight.Begin()`, флаг `reachedFlag = "lvl2_pig_reached"` (после смерти — появиться у входа в арену, `checkpoint`). Свинтус уже повержен — его нет, ковёр лежит. Свойство `Inside` (игрок в `area` или идёт бой) читает `LevelMusic` через поиск `BossArena` в сцене (на арене фон затихает).

### PigBossFight.cs

Режиссёр боя (985 строк, `[DefaultExecutionOrder(1000)]`):

1. **Board** — ковёр подлетает (`boardSpot`), рыцарь запрыгивает, камера переходит в глаза (`CameraPosition`), ходьба (`KnightMovement`), оружие и обзор мышью выключены.
2. **Intro** — «РИТМ-БОЙ!», дорожка, пробные ноты D F J K, отсчёт.
3. **Rhythm** — песня; ноты из `PigRhythm` (их кладёт `BoomboxLevelTool` по анализу песни). Попадание → `pig.Hit(noteDamage × точность)`, промах → взрыв у ковра, урон игроку. Песня кончилась, а босс жив — заново. Смерть игрока прерывает бой.
4. **Lunge / Lemon / Throw / Reveal** — замедление, Свинтус зависает перед ковром, йога-лимон бросает РПГ-7 → `SpecialItemReveal` → РПГ в `Inventory`.
5. **Load / Aim / Shoot** — три QTE (R — гранату, ПКМ — прицел, ЛКМ — огонь; клавиши через `KeyBindings`); ошибка — `punchDamage`, шаг заново.
6. **Fire / Victory** — Свинтус взрывается и улетает (`PigBoss.Die`), ковёр садится, `GameFlags.Set("lvl2_boss_defeated")`, `GameFlags.Set("lvl2_music_fixed")`, **`QuestKeys.Add(CorridorReturn.DefaultDoneKey)`** (кот в коридоре пропустит дальше), `BossExitDoor.Rise()`, задание в `QuestLog.Current` выполнено.

Учитывает `PauseMenu.IsPaused`. Пользователи: `BossArena`, `BoomboxBossArena` (Editor).

**Подводный камень.** Бой отключает компоненты игрока (`enabled = false`) и меняет камеру; при выходе по смерти (экран смерти → перезагрузка сцены) восстановление не нужно — сцена создаётся заново. Если добавить выход из боя без перезагрузки, восстанавливать всё придётся вручную.

### PigRhythm.cs

Чистые правила ритм-боя (без Unity-объектов, покрыты тестами `PigBossTests`): `Lanes = 4`, окна `PerfectWindow 0.05`, `GreatWindow 0.1`, `GoodWindow 0.15` с; `Note(time, lane)`, `Grade`, `Score`, `Combo`, `done[]`. Нажатие вне нот — ничего; нота прошла окно — промах. `Detect(...)` — поиск ударов (бочка, хлопки) в сэмплах песни, сетка долей, ноты на сильные доли и восьмые.

### PigRhythmUi.cs

Экран ритм-боя (499 строк, своя канва 1920×1080, порядок 240): дорожка `HighwayGraphic`, ноты-«пилюли» (`Pink`, `Cyan`), оценки PERFECT/GREAT/GOOD/MISS (`Judgement`), COMBO, SCORE, HP Свинтуса с лицом, здоровье игрока, баннеры (`BannerText`), облачко лимона (`LemonShown`), QTE-кольца, прицел РПГ. Подсказки — `KeyText` с `fixedKeys` (D F J K не переназначаются).

### HighwayGraphic.cs

`MaskableGraphic`: трапеция дорожки в перспективе (`bottomWidth`, `topWidth`), градиентная подложка (`fill`, `fillMid`, `fillTop`), полосы дорожек, неоновые края, линия удара `judgeY`.

### PigBoss.cs

Сам Свинтус: огромный спрайт к камере. Бегает маршрутами `routes` по точкам `points` (на перепадах — прыжок по дуге `hopHeight`), переваливается, сносит `Breakable` в радиусе, оставляет след `BossExplosion` (`trailEvery`, `trailSize`). `Hit(damage)` — красная вспышка, `Lunge(target, time)` — прыжок на игрока и зависание (`Hover`), `Die(from)` — улетает кувыркаясь. `enum State {Idle, Run, Lunge, Hover, Dead}`.

### FlyingCarpet.cs

Ковёр-самолёт: процедурная сетка `segX × segZ` с волнами (`wave`, `waveSpeed`), колышущиеся края; позу задаёт `PigBossFight`; `landed` — волны затихают. `Build()` — построить меш.

### Breakable.cs

Предмет арены (стеллаж, стол, витрина…): `Break()` — взрыв, целый вид (`visual`) пропадает, `Debris.Spawn` обломков цветов `colors` (и книг), появляется `wreck` (сломанный вид), под ним `Scorch` (подпалина), над ним `FloatingPaper.Burst`, иногда `WreckFire.Ignite` (`fireChance`). Свинтус ломает предмет ближе `radius`. Использует и крыша Lvl3 (`RoofWreck`).

### Debris.cs

Обломок с физикой: обычный через `Life = 5` с проваливается в пол; «остающийся» (`keep`) ложится и лежит без физики до конца боя, не больше `KeptLimit = 520` (старые убираются). `Spawn(...)`, `ClearAround(center, radius)`, счётчики `Alive`, `Kept`.

### BossExplosion.cs

Взрыв из листа 5×3 (14 кадров, `Fps = 22`) со вспышкой света и синтезированным «бабахом». **Свой маленький пул** (`PoolSize = 24`): `Spawn(pos, size, loud)` берёт свободный, а если все заняты — **переиспользует самый старый** (как `BoundedPool` из [core.md](core.md), но отдельной реализацией на `List`); света не больше `LightLimit = 6`. `Sheet` — общий материал (задаёт `PigBossFight`), `ClearPool()`, `Active`. Использует `SpriteSheet` (Level).

### BossFx.cs

Два статических класса: `BossFx` — общие помощники процедурной графики (`Quad`, `Cutout(name, tex)`, `QuadObject`, `Pixels(w, h, f)` — пиксельная текстура по функции); `Scorch` — подпалины на полу (`Place(pos, size)`, `Limit = 420`, `Count`, `Clear`). Используется почти всеми эффектами обоих боёв и `WendigoFightUi`.

### FloatingPaper.cs

Листочки из разбитых книг: один объект ведёт все листки (`Burst(center, count, spread)`), они вылетают облаком и висят в воздухе до конца боя; больше `Limit = 480` — старые падают. Вложенный `Sheet`.

### WreckFire.cs

Огонёк на обломках (середина листа взрыва), не больше `Limit = 26` (лишний не зажигается). `Ignite(pos, size, life)`, `Burning`.

### BossExitDoor.cs

Дверь из арены: до победы спрятана под полом; `Rise()` (из `PigBossFight`) — пол трескается (`Debris`, `Breakable`), дверь выезжает за `riseTime`. «[E] Открыть дверь» → створка распахивается, за ней `SceneEntrance` (Lvl2, `returnToEntrance`) — назад ко входу в колонку. Флаг `requiredFlag = "lvl2_boss_defeated"` уже стоит — дверь сразу стоит.

---

## Бой с Вендиго (Lvl3_Tower)

```mermaid
stateDiagram-v2
  [*] --> Waiting
  Waiting --> Greet: игрок ближе greetDistance
  Greet --> Fight1: диалог greeting
  Fight1 --> Down: здоровье босса 0
  Down --> HeliArrive: ролик вертолёта
  HeliArrive --> Fight2: флаг Phase2Flag
  Fight2 --> Ride: E над ракетой
  Ride --> Fight2: промах тайминга
  Ride --> Fight2: удар мечом по вертолёту (1–2)
  Ride --> Lemon: третий удар
  Lemon --> Fight3: Джавелин (SpecialItemReveal), Phase3Flag
  Fight3 --> Missile: третье попадание
  Missile --> Victory: BossDownFlag
  Victory --> Done
```

```mermaid
graph TD
  TowerRoof["TowerRoof (Level)"] --> WendigoFight
  WendigoFight --> WendigoBoss
  WendigoFight --> AttackHelicopter
  WendigoFight --> WendigoFightUi
  WendigoFight --> TetoPrincess
  WendigoBoss --> BossProjectile
  AttackHelicopter --> BossProjectile
  BossProjectile --> FirePatch
  BossProjectile --> RoofWreck
  BossProjectile --> TracerFx
  BossProjectile --> RingPulse
  WendigoFight --> FireRing
  WendigoFight --> TimingNotebook["TimingRing (UI)"]
  TetoPrincess -->|"Ending"| EndingScreen
  EndingScreen -->|"LoadingScreen.Load(MainMenu)"| MainMenu
```

### WendigoFight.cs

Режиссёр финального боя, самый большой файл проекта (1681 строка). `enum Phase {Waiting, Greet, Fight1, Down, HeliArrive, Fight2, Ride, Lemon, Fight3, Missile, Victory, Done}`, `static Current`.

- **Greet** — игрок ближе `greetDistance`: рёв и диалог `greeting` (`DialogueBox`).
- **Fight1** — `WendigoBoss` летает и атакует (шары, лёд, дождь, удар, кольца — `FireRing`); полоса здоровья (`WendigoFightUi.Bar/SetBoss`); по крыше появляются патроны и сигареты (`supplies`). У игрока АК.
- **Down → HeliArrive** — Вендиго оседает, из тумана прилетает `AttackHelicopter`, Вендиго садится в него. `GameFlags.Set(Phase2Flag)` — после смерти сразу вторая фаза.
- **Fight2 / Ride** — ракеты вертолёта: над ракетой [E] → запрыгнул, время почти встаёт (`rideSlowmo`), камера сбоку; кольцо-тайминг (`TimingRing` из [ui.md](ui.md#timingnotebookcs)) → прыжок на следующую ракету. На вертолёте — режим клинка: зажать ЛКМ и провести мышью.
- **Lemon** — третий удар мечом: йога-лимон бросает Джавелин (`SpecialItemReveal`), `GameFlags.Set(Phase3Flag)`.
- **Fight3 / Missile** — прицел CLU (ПКМ), захват `lockTime` с, пуск ЛКМ; три попадания, третье — ролик за ракетой.
- **Victory** — вертолёт и Вендиго взрываются, груша → принцесса (`TetoPrincess.Appear`), `GameFlags.Set(TowerRoof.BossDownFlag)`.

Музыка по стадиям — `LevelMusic.Switch`/`Ambient(false)`. Использует `CastleRun.Move` (перенос игрока), `ScreenFade`, `CameraPOV`, `CameraBob`, `KnightMovement`, `KnightAnimator`, `PlayerStatusEffects`, `WeaponSwitcher`, `PauseMenu`.

**Подводные камни.** Флаги фаз (`lvl3_boss_phase2/3`) — это «чекпоинты» боя через `GameFlags`, они же попадают в сохранение. Замедление времени (`Time.timeScale` в Ride/Lemon) и пауза (`PauseMenu.Resume` ставит `timeScale = 1`) пересекаются — см. [ui.md](ui.md#pausemenucs). Файл трудно сопровождать: при изменениях опирайтесь на `enum Phase` и комментарий в его шапке.

### WendigoBoss.cs

Вендиго, реализует `IDamageable`. Состояния `enum State {Idle, Fly, Swoop, Grounded, Down, Carried}`; в `Grounded` (после удара) урон × `groundedBonus`. Атаки-константы: `Fireballs = 0`, `Ice = 1`, `Rain = 2`, `Swoop = 3`, `Rings = 4`. `TakeDamage(amount)` работает только когда `Vulnerable`; здоровье `maxHealth = 4200`; при нуле останавливает атаку и переходит в `Down`. Анимации Legacy (`Wendigo.fbx`: Idle, Fly, Cast, Slam, Roar — `tools/blender/lvl3_boss_models.py`). `pear` — Тето-груша в руке.

### AttackHelicopter.cs

Вертолёт второй/третьей фазы: `FlyTo` (ролики), `Orbit` (кружит, «дышит» радиусом и высотой, носом к игроку, с креном), залпы ракет `salvoSize` раз в `salvoEvery`, между ними — очереди пулемёта (`TracerFx`, немного урона). `Hits` — дымит сильнее. `allGuns` — третья фаза (по краю арены, всё сразу). `pylons`, `gun`, `seat`, `deck` (куда запрыгивает игрок). Лопасти `rotor`, `tailRotor`.

### BossProjectile.cs

Снаряды боя: `enum Kind` (огненный шар с наведением `homing`, ледяной осколок, метеор в отмеченный круг, ракета вертолёта). Попал в пол/стену/игрока или вышло время `life` — взрыв `BossExplosion`, урон игроку в `radius` (к краю меньше). Огненные (`leavesFire`) оставляют `FirePatch` (через `WendigoFight.LeaveFire`); ракеты ломают крышу (`RoofWreck`). Не взрывается о хозяина (`owner`). Статический список `Live`. Вложенный `TowerFx` — помощники эффектов крыши. При `timeScale = 0` стоит в воздухе.

### FirePatch.cs

Огонь на полу: лист 4×4 (`fire_sheet.png`), спрайты к камере, мерцающий свет; игрок стоит в огне (а не прыгает над ним) — урон каждые `Tick = 0.25` с; гаснет через `life`. `Spawn`, `ClearAll`, `Live`, `Dealt` (для тестов).

### FireRing.cs

Огненное кольцо-волна (72 сегмента): расходится со скоростью `speed` до `maxRadius`; догнало игрока на полу — урон один раз; ноги выше `clearHeight` — `Jumped`. `Spawn`, `ClearAll`, `Live`.

### RoofWreck.cs

Статический: ракета разрушает крышу — зубцы парапета, жаровни, колонны, камни (по **именам объектов** из `Level3Tower.cs`: `Merlon`, `Brazier`, `BrokenColumn`, `Rubble`) пропадают, разлетаются `Debris`, на полу подпалина и воронка. Зубцам без коллайдеров добавляет коробку. `ShakeAt` — встряска камеры (`CameraBob`). `Broken`, `Craters`, `LastCrater`, `Reset()`.

**Подводный камень.** Связь с редакторным инструментом через **имена объектов**: переименование в `Level3Tower` молча выключит разрушение.

### TracerFx.cs

Трассер пули вертолёта: отрезок летит от ствола к точке (`Speed = 260`, `Length = 6`) и гаснет. `Spawn(from, to, material)`.

### WendigoFightUi.cs

UI боя (647 строк, своя канва поверх HUD): полоса здоровья (`Bar`, `SetBoss`), баннер, клавиша над целью с кольцом-таймером (`Timing`, `TimingKey`), дымка замедления (`Rush`, `Haze`), режим клинка (линия разреза, вспышки), прицел Джавелина (CLU: зелёная картинка, кнопки режимов, рамка захвата, «ОГОНЬ»), облачко лимона. Только клавиши (`KeyText`), без текстовых подсказок. `Create()`.

### TetoPrincess.cs

Принцесса Тето на крыше: пока нет `TowerRoof.BossDownFlag` — её нет (груша в руке Вендиго). `Appear(animated)` — вспышка, вырастает, `Cheer`, потом `Idle` (анимации Legacy). Разговор через `DialogueNpc`; реплика ставит `SavedFlag = "lvl3_princess_saved"`, окно закрылось → статическое событие `Ending(this)` и `EndingScreen.Play()` через `endingDelay`.

### EndingScreen.cs

Финал игры (316 строк, канва порядка 300): `Play(menu)` — затемнение, две картинки (`Resources/UI/Ending/ending_1/2`) с наездом и подписями (`Captions`), лимон «Спасибо за игру, это конец!», своя музыка (`Resources/Music/ending_victory`), фон уровня затихает (`LevelMusic`). Пробел/Enter/E/клик — дальше (не раньше 0,5 с). Конец: `SceneCarry.DontCarry = true` («в меню ничего не уносим»), `LoadingScreen.Load(menuScene)`. Статика для тестов: `Running`, `Stage` (`fade/picture1/picture2/lemon/menu`), `Speed` (тесты ускоряют).

### Мелкие компоненты эффектов

- **FaceCamera.cs** (14 строк) — плоская картинка всегда к камере (`FurryEnemy.ViewCamera()`); ореол огня.
- **FlameFlicker.cs** (23 строки) — мерцание пламени ракеты (`plume` дёргается по длине и толщине).
- **Flipbook.cs** (30 строк) — покадровая картинка на квадрате (`columns × columns`, `frames`, `fps`), к камере.
- **RingPulse.cs** (9 строк) — пульсирующий круг-предупреждение (метеоры).
- **Spin.cs** (9 строк) — вращение с `speed` град/с по осям (огненный шар).

---

## Общие замечания

- **Свои «пулы» и лимиты.** Помимо `ObjectPool` ([core.md](core.md)) в модуле живут собственные ограничители: `BossExplosion` (24, вытеснение старейшего), `Debris.KeptLimit`, `Scorch.Limit`, `FloatingPaper.Limit`, `WreckFire.Limit` (отказ на новом). Это осознанно простые решения для эффектов, не связанные с контрактом `IObjectPool<T>`.
- **Чистая логика отдельно.** Правила, которые стоит тестировать, вынесены в классы без Unity-объектов: `PigRhythm` (тесты `PigBossTests`), `TimingRing` (UI). Режиссёры боёв тестами почти не покрыты — они проверяются игрой.
- **Статические списки `Live`** (`BossProjectile`, `FirePatch`, `FireRing`) и `Current` (`WendigoFight`) — точки входа для тестов и для эффектов, которым нужно знать о бое.
