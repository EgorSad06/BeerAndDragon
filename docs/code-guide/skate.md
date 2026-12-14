# Skate: катание, трюки, грайнд

[← К оглавлению](README.md) · Сценарий: [передвижение и скейт](scenarios.md#2-передвижение-игрока-и-скейт)

Папка `Assets/Game/Scripts/Skate/`, модуль **Skate** (7 файлов). Центр модуля — `SkaterController` (1190 строк): пока игрок на доске, он полностью управляет `Rigidbody` игрока вместо `KnightMovement`.

## Граф

```mermaid
graph TD
  Summoner["SkateSummoner (T)"] -->|Spawn| SkateCloud
  Summoner -->|Instantiate префаба| Skateboard
  Summoner -.флаг skate_unlocked.-> GameFlags["GameFlags (Quests)"]
  Summoner -->|префаб| ItemCatalog["ItemCatalog (Items)"]
  Skater[SkaterController] -->|E рядом с доской: Mount| Skateboard
  Skater -->|enabled = false| KM["KnightMovement (MainKnight)"]
  Skater -->|Equip null / назад| WS["WeaponSwitcher (GunScript)"]
  Skater -->|WeaponsBlocked| Lock["PlayerInputLock (Player)"]
  Skater -->|Bail: TakeDamage| PH["PlayerHealth (Player)"]
  Skater -->|BuildForLayer, ClosestPoint| GrindRail
  Skater -->|создаёт| SkateHUD
  Skater -->|Yaw| CameraPOV["CameraPOV (MainKnight)"]
  Skater -.IsOpen.-> Inventory["Inventory (Items)"]
  Skater -->|TrickAdded, ComboLanded, BailedEvent, LandingRated, SpecialReady| SkateHUD
  Skater -->|те же события| SkateSounds
  KnightAnimator["KnightAnimator (Player)"] -->|FootFramePosition, DeckLift| Skater
```

---

## SkaterController.cs

**Назначение.** Катание в духе классических скейт-симуляторов. Висит на игроке рядом с `KnightMovement` (`[RequireComponent(typeof(Rigidbody))]`).

**Управление на доске** (клавиши через `KeyBindings.Map`): W — толчок, S — тормоз, A/D — поворот (в воздухе — спин); Space — олли (держать дольше — выше); ЛКМ + направление — флип (Kickflip, Impossible, Pop Shuvit, Heelflip, Varial); ПКМ (держать) + направление — грэб (Melon, Nosegrab, Tailgrab, Indy, Stalefish); E в воздухе у перил — грайнд, A/D держат баланс; Ctrl на земле — мэньюал, W/S держат баланс; E на земле — слезть; полная спец-шкала: ПКМ + ЛКМ + направление — спец-трюк.

**Состояния.** `enum State { Off, Ground, Air, Grind }` в `CurrentState`; `IsRiding`, `Speed`, `InManual`, `Balance`, `BalanceActive`, `IsFlipping`, `FlipProgress`, `IsGrabbing`, `IsChargingOllie`.

**Очки.** Каждый трюк добавляет очки и +1 к множителю, повтор того же трюка стоит всё меньше; приземлился и проехал без мэньюала — комбо засчитано. Оценка приземления PERFECT/SKETCHY по углу (`perfectLandAngle`, `sketchyLandAngle`); боком на скорости, недокрученный флип, удар в стену, потеря баланса — **бэйл**: комбо и спец-шкала сгорают, доска улетает, `PlayerHealth.TakeDamage(bailDamage)`. `TotalScore`, `ComboTricks`, `ComboBase`, `ComboMultiplier`, `LiveTrick`, `Special` (0..1), `SpecialActive`.

**События.** `TrickAdded(string)`, `ComboLanded(int)`, `BailedEvent(string)`, `LandingRated("PERFECT"/"SKETCHY")`, `SpecialReady`.

**Жизненный цикл.**
- `Awake/Start` — находит компоненты, по умолчанию добавляет `KnightMovement` в `disableWhileRiding`, создаёт `SkateHUD`, если его нет, и **строит линии грайнда** `GrindRail.BuildForLayer("Grind")` (пишет число в журнал).
- `Update()` — мёртвый игрок → `Dismount`; оси с учётом `PlayerInputLock.Locked`; не на доске — ищет ближайшую (`FindNearbyBoard`) и по E вызывает `Mount`.
- `Mount(board)` — нельзя при открытой сумке (`Inventory.IsOpen`); выключает `disableWhileRiding`, ставит материал без трения, убирает оружие (`WeaponSwitcher.Equip(null)`, запоминает прежнее), `PlayerInputLock.WeaponsBlocked = true`, `[INFO][Skate] Встал на скейт`.
- `FixedUpdate()` — физика доски; `LateUpdate()` — камера от третьего лица (`thirdPerson`, `camDistance`, встаёт за спину после `camFollowDelay` без мыши), искры грайнда.
- `Dismount(bailed)` — всё возвращает, оружие — то, что было в руках.

**Используют:** `KnightAnimator` (ноги по доске: `FootFramePosition`, `FootFrameRotation`, `DeckLift`), `CameraBob`, `PlayerFootsteps`, `PlayerSlide`, `ThirdPersonCamera`, `ItemUser` (нельзя пить и курить на доске), `SkateHUD`, `SkateSounds`, `SkateSummoner`.

**Подводные камни.** Циклы на карте: Items ↔ Skate (`Inventory` ↔ `ItemUser`), Player ↔ Skate. Если сцена не прописала слой `Grind`, `LayerMask.NameToLayer` вернёт −1 и линии со слоя не построятся.

## Skateboard.cs

Скейт в мире. Пока на нём не едут — обычный физический объект. `visual` (пивот модели), `deckHeight`, `deckHalfLength`; клипы `idle/ollie/kickflip/shuvit` проигрываются через Playables прямо из FBX, без `AnimatorController` (`PlayClip(clip)` → длительность). `SetRidden(bool)`, `Kick(velocity)`, `IsRidden`, `Body`, статический список `All`. Префаб — `Prefabs/Items/Skateboard`, ссылка в `ItemCatalog`.

## GrindRail.cs

Линия для грайнда: две точки в локальных координатах (`localStart`, `localEnd`), `Start`, `End`, `Length`, `Direction`, `PointAt(t)`, `ClosestPoint(p, out t)`, статический список `All`. Ставить руками не обязательно: `BuildForLayer(layer)` / `AddFromCollider(c)` делают линии из любого коллайдера слоя `Grind` (тонкий брусок — одна линия по центру верха, широкий ящик — две по длинным рёбрам). Гизмо скрывается через `DebugGizmos.Hidden`. Тест — `GrindRailTests`.

## SkateHUD.cs

HUD скейта: счёт, спец-шкала, текущее комбо по центру, шкала баланса, подсказки (`KeyText`), «+1200!», PERFECT/SKETCHY, «БЭЙЛ!». Создаётся из `SkaterController`, подписан на его события. Спрайты спец-шкалы берёт у `GameHUD` (если назначены). Подсказка «[E] Встать на скейт» видна, только когда рядом доска и нет `PlayerInputLock.Locked`.

## SkateSounds.cs

Звуки очков: каждый трюк — «спрей» лесенкой 1-2-3-4 и выше по тону, четвёртый подряд — финальный звук, приземление — ниже и громче от очков, бэйл — замедленный спрей. На игроке; клипы подставляет `SkateSoundsSetupTool` из `Assets/Game/Assets/Sounds/JetSet`.

## SkateSummoner.cs

**Назначение.** Вызов скейта на T после вечеринки у Арлекино (флаг `skate_unlocked`, `Unlocked => GameFlags.Has(...)`). Рядом с игроком (`SpawnPoint(...)` — впереди и сбоку) появляется `SkateCloud`, из неё через `dropDelay` выпадает префаб `Skateboard`. Скейт один: новый вызов убирает старый.

**Два экземпляра.** В `Lvl2` — на комнате Арлекино (ставит `Level2Tool`). На остальных уровнях и после загрузки сохранения — общий, создаётся сам (`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`, живёт между сценами, префаб из `Resources/ItemCatalog`); если в сцене есть свой — общий молчит.

**Нельзя вызвать:** при `PlayerInputLock.Locked`, на паузе (`PauseMenu.IsPaused`), в диалоге (`DialogueBox.IsOpen`), без живого игрока (`PlayerReach.Player`). Камеру для точки появления берёт `FurryEnemy.ViewCamera()` — отсюда зависимость Skate → Enemies на карте. Используют `HarlequinParty` (выдаёт разблокировку), тест `PartySkateTests`.

## SkateCloud.cs

Мини-тучка из шариков: раздувается (`grow`), висит (`hold`), сдувается (`shrink`), убирает себя. `Spawn(at, size, hold)`, чистая `Scale(t, …)`, раскладка шариков `Layout`. Тест — `PartySkateTests`.
