# Items: инвентарь, предметы, подбор, использование

[← К оглавлению](README.md) · Сценарий: [здоровье, предметы, враги](scenarios.md#4-здоровье-предметы-инвентарь-враги)

Папка `Assets/Game/Scripts/Items/`, модуль **Items** (9 файлов). Предметы — ассеты `ItemDefinition` (ScriptableObject); инвентарь — компонент `Inventory` на игроке; анимация расходников — `ItemUser`. Отображение (колесо на Tab, рамка оружия, бумажка-журнал на J) — в модуле UI ([ui.md](ui.md)).

## Граф

```mermaid
graph TD
  ItemPickup -->|Add| Inventory
  AmmoPickup -->|AddAmmo всем Weapon с ammoType| Weapon["Weapon (GunScript)"]
  SpecialItemPickup -->|Reveal| SIR["SpecialItemReveal (UI)"]
  SIR -->|клик: Add| Inventory
  ItemPickup --> PickupGlow
  AmmoPickup --> PickupGlow
  Inventory -->|Equip weaponObjectName| WS["WeaponSwitcher (GunScript)"]
  ItemWheel["ItemWheel (UI, Tab)"] -->|UseItem, CountOf| Inventory
  Inventory -->|Use: анимация| ItemUser
  ItemUser -->|через useTime: CompleteUse| Inventory
  Inventory -->|Heal: HealOverTime| PH["PlayerHealth (Player)"]
  Inventory -->|SpeedBoost / DamageBoost| PSE["PlayerStatusEffects (Player)"]
  Inventory -->|Changed, OpenChanged| UI["GameHUD, WeaponFrame, InventoryPaper, ItemWheel (UI)"]
  Inventory -->|Post| HudMessages
  HudMessages -->|Posted| GameHUD["GameHUD (UI)"]
  ItemCatalog -->|Find по имени| Snapshot["InventorySnapshot, SceneCarry (Level)"]
  Snapshot -->|RestoreSlots| Inventory
  KnightAnimator["KnightAnimator (Player)"] -->|MouthWeight, DrinkTilt| ItemUser
```

---

## ItemDefinition.cs

**Назначение.** Описание предмета — ассет (`[CreateAssetMenu("BeerAndDragon/Item")]`).

**Поля.** `displayName`, `description`, `icon`, `kind` (`enum ItemKind { Weapon, Consumable, Quest }`; `Quest` — сюжетный предмет вроде грамоты, не используется), `maxStack`, `weaponObjectName` (имя ребёнка в `WeaponHolder`: `"Shotgun"`, `"Sword"`), `effect` (`enum ConsumableEffect { Heal, SpeedBoost, DamageBoost }`, DamageBoost — виски), `amount`, `duration`, `useSound`, `useStyle` (`enum UseStyle { Instant, Smoke, Drink }`), `useTime`, `heldPrefab`.

**Используют:** почти весь модуль, UI, сюжетные скрипты уровней и боссов (выдают предметы), редакторные инструменты, создающие ассеты (`ItemUseSetupTool`, `WhiskeySetupTool`, `ItemCatalogTool`).

**Подводный камень.** Связь Items → Quests на карте модулей получается из-за совпадения имён: значение `ItemKind.Quest` и класс `Quest` из `Quests/QuestLog.cs`. Настоящего обращения к модулю заданий в этом файле нет.

## Inventory.cs

**Назначение.** Инвентарь игрока — «склад подобранного» (ячеек на экране больше нет). В файле три типа: `InventorySlot` (`item`, `count`, `IsEmpty`, `Clear`), `ItemStack` (стартовые предметы), `Inventory`.

**Устройство.** `Slots` = `hotbarSize` (9, оружие) + `backpackSize` (18). Оружие показывает `WeaponFrame`, колесо мыши листает его (`scrollSwitchesWeapons`); расходники — колесо `ItemWheel` на Tab; J — журнал заданий `InventoryPaper` (`IsOpen`/`SetOpen`: камера стоит, курсор виден, `PlayerInputLock.Locked = open`).

**API.**
- `Add(item, count, silent)` → сколько не влезло; `[INFO][Inventory] Добавлено …`, `HudMessages.Post("+N имя")` или «Инвентарь забит».
- `SelectHotbar(index)` → `EquipSlot` → `WeaponSwitcher.Equip(item.weaponObjectName)`; не работает при `PlayerInputLock.WeaponsBlocked` (скейт) и во время анимации предмета (`IsBusy`).
- `Use(index)` — только `Consumable`; `CanApply` (лечение при полном здоровье — «Здоровье и так полное»); с анимацией (`useStyle != Instant` и `useTime > 0`) → `ItemUser.Begin(item, index)`, иначе сразу `CompleteUse`.
- `CompleteUse(item, preferIndex)` — эффект: `Heal` → `PlayerHealth.HealOverTime(amount, duration)`, `SpeedBoost` → `PlayerStatusEffects.ApplySpeedBoost`, `DamageBoost` → `ApplyDrunk`; списание одной штуки; журнал и сообщение.
- `UseItem(item)`, `CountOf(item)`, `FindConsumable(effect)`, `Weapons()`, `Swap(a, b)`, `QuickMove(index)` (Shift+клик в журнале), `RestoreSlots(saved)` (загрузка, переход сцены).
- События **`Changed`** (любое изменение содержимого или выбора) и **`OpenChanged(bool)`**.

**`Update()`** ничего не делает на паузе, в диалоге, на экране особого предмета и при открытом колесе; J (через `KeyBindings.Map`) или Esc закрывают/открывают журнал.

**Используют:** UI (`GameHUD`, `WeaponFrame`, `ItemWheel`, `InventoryPaper`, `PauseMenu`), `ItemUser`, подборы, `InventorySnapshot`/`CheckpointState`/`SaveGame`, `SkaterController` (не садиться на доску при открытом журнале), `WeaponSwitcher` (без инвентаря достаёт первое оружие), сюжетные скрипты (`BridgeRun`, `CastleRun`, `TowerRoof`, `PigBossFight`, `TutorialDirector`…). Тесты — `InventoryTests`, `ItemWheelTests`, `LevelUiTests`.

**Подводные камни.**
- `journalKey` помечен `[NonSerialized]`: в старых сценах в этом поле лежал Tab, теперь Tab — колесо предметов.
- Между `Use` и `CompleteUse` (анимация) предмет могут переложить или потерять — `CompleteUse` ищет его заново, а если не нашёл, пишет `[WARN][Inventory]` и эффект не даёт.

## ItemUser.cs

**Назначение.** Анимация использования расходников (на игроке). `Smoke` (сигареты): поднести, чиркнуть зажигалкой, затяжки с дымом изо рта и носа, выдох, щелчком выбросить окурок. `Drink` (энергетик): поднести, запрокинуть, выбросить банку. Эффект и списание — через `item.useTime` секунд (`Inventory.CompleteUse`). Звуки — `Resources/Sounds/Player/Smoke/*` и `drink_slurp` (синтез — `tools/audio/smoke_sounds.py`).

**Как связан с игроком.** На время анимации убирает оружие (`WeaponSwitcher.Equip(null)`) и потом возвращает, если игрок не сел на скейт. От первого лица предмет висит перед камерой, от третьего (`ThirdPersonCamera` или скейт с `thirdPerson`) — в руке рыцаря: `KnightAnimator` читает `MouthWeight` и `DrinkTilt`.

**API.** `Begin(item, index)`, `IsUsing`, `CurrentItem`, `IsDrinking`; статические утилиты `MakeSoftCircle(size)` и `SetupTransparent(material)` — ими пользуются `SwordTrail`, `StreakSmoke`, `PlayerSlam`, `QuestGuide` (общая «прозрачная» настройка материалов). Поле `smokeMaterial` копирует `StreakSmoke`.

**Подводный камень.** На карте модулей цикл Items ↔ Skate объяснён как «ItemUser не даёт пить/курить на скейте». По коду `ItemUser` скейт не запрещает: он показывает предмет от третьего лица и не возвращает оружие, если игрок катится.

## ItemPickup.cs

Предмет на уровне: крутится, покачивается; коснулся игрок — `Inventory.Add(item, count)`, объект исчезает. Коллайдер сам делается триггером; в `Start` вешается `PickupGlow`.

## AmmoPickup.cs

Коробка патронов: при касании `AddAmmo(amount)` **всем** `Weapon` игрока с тем же `ammoType` (включая те, что не в руках). Не взяли ни одного патрона (запас полный) — коробка остаётся. Сообщение через `HudMessages`. Ставят `WeaponSetupTool`, `Level3Castle`.

## SpecialItemPickup.cs

Особый предмет в столбе света: коснулся — полноэкранный показ `SpecialItemReveal` (UI), клик по нему — предмет в инвентаре, объект исчезает (`Reveal(inv)`, `Taken`). `Title`, `Description` берутся из полей или из `ItemDefinition`. Тест — `SpecialItemRevealTests`, сцена для проверки — `SpecialItemTestTool`.

## PickupGlow.cs

Сияние предмета на земле: обводка (копия меша, раздутая наружу, шейдер `FX/PickupGlowHull`) и вращающиеся лучи (`FX/PickupGlowRays`, текстура рисуется в коде `RaysTexture()`). Всё — дети модели. `PickupGlow.Attach(pickup, visual)` вызывают `ItemPickup`, `AmmoPickup`, `ItemWheel`. Шейдеры лежат в `Resources/FX`, чтобы попасть в сборку.

## ItemCatalog.cs

ScriptableObject `Resources/ItemCatalog`: все `ItemDefinition` по имени ассета — для сохранений и переходов (в файле предмет записан именем, а в новой сцене ассет может быть ещё не загружен). `Find(name)` (нет в списке — ищет среди загруженных), `Skateboard` — префаб скейта для общего `SkateSummoner`. Список собирает меню Tools › BeerAndDragon › Refresh Item Catalog (`ItemCatalogTool`).

## HudMessages.cs

9 строк: статическое событие `Posted(string)` и `Post(text)`. Любой код пишет «+1 Сигареты», `GameHUD` показывает в углу экрана. Постят: `Inventory`, `AmmoPickup`, `ItemWheel`, `RifleControls`, `KeyPickup`, `ExitDoor`, `SceneTransition`, `CastleSection`, `QuestDirector`.
