# Тесты: `Assets/Game/Tests/Editor`

[← К оглавлению](README.md)

49 файлов, ~6 тыс. строк, 460 тестовых атрибутов (`[Test]`, `[UnityTest]`, `[TestCase]`). Все — **EditMode**-тесты Unity Test Framework (пакет `com.unity.test-framework` 1.6.0). Отдельного `.asmdef` нет: папка называется `Editor`, поэтому тесты компилируются вместе с редакторным кодом в `Assembly-CSharp-Editor` и видят все рантайм-классы из `Assembly-CSharp` напрямую. PlayMode-тестов в репозитории нет.

Как запускают:

- в редакторе — окно Test Runner → EditMode;
- из командной строки — `python tools/mdk0302/run_tests.py` (обычный прогон, `--coverage`, `--seed` с засеянными дефектами);
- в CI — `_unity-tests.yml` (`game-ci/unity-test-runner@v4`), затем `python3 ci/check_test_results.py test-results/*.xml --min-total 50` ([tooling.md](tooling.md)).

## Приёмы, общие для тестов

- **`Awake` вручную.** В EditMode Unity не вызывает `Awake` у обычных `MonoBehaviour`; `TestUtil.CallAwake(component)` вызывает его через reflection.
- **Чистая логика отдельно от компонентов.** Большинство тестов проверяют классы без Unity-объектов или статические функции: `AmmoMagazine`, `ShotTable`, `CutsceneFlow`, `PigRhythm`, `YogaRhythm`, `TimingRing`, `FurryTactics`, `SkeletonTactics`, `KickStreakTiers`, `ForestLayout`, `TreeScatter`, `TerrainPaint`, `LevelUiTheme`, `PlayerPortrait.LevelFor`, `LoadingScreen.RingFrame`…
- **Пространство имён `BeerAndDragon.Tests`** обязательно для параметризованных фикстур (`[TestFixture(PoolKind.Bounded)]`): в глобальном пространстве NUnit их не загружает (`runstate="NotRunnable"`), а Unity при этом отчитывается «0 упавших». Именно это ловит `ci/check_test_results.py`.
- **Тесты, зависящие от тяжёлых ассетов**, пропускаются через `Assert.Ignore`, если ассета нет: видео в CI под Linux (`CorridorTests`), сцена Lvl1 (`ForestHazeTests`, `FurryTests`), пак PSX_Dungeon (`LevelExitTests`). Последние коммиты ветки сделали так, что прогон только из пропущенных тестов не считается провалом CI.
- **Проверки ассетов и сцен.** Часть тестов открывает сцены или префабы, собранные редакторными инструментами, и проверяет результат (ссылки, расположение, наличие картинок и звуков в `Resources`).

## Покрытие по модулям

```mermaid
graph LR
  subgraph Тесты
    T1[ObjectPoolContractTests, BoundedPoolTests, BulletHolesTests]
    T2[AmmoMagazineTests, WeaponTests, ShotTableTests, WeaponSoundsTests]
    T3[GameConfigTests, DecalLimitConfigTests, ProbeReportTests, ZoneDiagnosticsTests]
    T4[PlayerHealthTests, HeadCrushTests, PlayerSlamTests, KickStreakTests, WhiskeyTests, PlayerPortraitTests]
    T5[InventoryTests, ItemWheelTests, SpecialItemRevealTests, EventZoneTests]
    T6[Level2Tests, Lvl2StoryTests, Lvl2ParkTests, CorridorTests, LevelExitTests, LarpArtilleryTests, PartySkateTests]
    T7[FurryTests, SkeletonTacticsTests, SkeletonSpawnZoneTests, BoomboxMazeTests, PigBossTests]
  end
  T1 --> ObjectPool
  T1 --> BulletHoles
  T2 --> GunScript
  T3 --> Config
  T3 --> Diagnostics
  T4 --> Player
  T5 --> Items
  T5 --> UI
  T6 --> Level
  T6 --> Dialogue
  T6 --> Quests
  T7 --> Enemies
  T7 --> Boss
```

## Файлы

| Файл | Тестов | Что проверяет | Код |
|---|---|---|---|
| `AmmoMagazineTests.cs` | 40 | Магазин: выстрел, пустой магазин, решения о перезарядке (D1–D6 по спецификации), граница таймера, бесконечный запас, ситуации из примеров спецификации (`T01…T18`) | `AmmoMagazine` ([weapons.md](weapons.md#ammomagazinecs)) |
| `BoomboxMazeTests.cs` | 6 | Лабиринт 17×17 как на эскизе, достижимость выхода и кнопки, «цензоры» по пути, лут в коридорах, навигация не сквозь стены, картинки и звуки цензора | `BoomboxLevelTool`, `MazeNav` |
| `BoundedPoolTests.cs` | 2 | Свойства вне общего контракта: `BoundedPool` в установившемся режиме не выделяет память; `LinkedPool` выделяет узел на `Get` (документированная цена) | `BoundedPool`, `LinkedPool` ([core.md](core.md)) |
| `BulletHolesTests.cs` | 4×2 | Для обеих реализаций пула: декаль на поверхности с отступом, переполнение переиспользует самую старую, `Tick` освобождает истёкшие по порядку, `lifetime = 0` — живут до вытеснения | `BulletHoles` |
| `CorridorTests.cs` | 8 | Коридор с котом: диалог переносит на Lvl2 (видео-переход — `Assert.Ignore`, если видео не импортировано), кот перед невидимой стеной, дверь, `CorridorReturn` | `CorridorTool`, `CorridorReturn`, `DialogueBox` |
| `CutsceneTests.cs` | 7 | Печать текста, проявление, слайды ждут пробела, `MinShow`, подсказка; вступление в меню | `CutsceneFlow`, `Cutscene`, `MainMenu` |
| `DecalLimitConfigTests.cs` | 11 | Ключ `decalLimit` конфигурации: по умолчанию 60, границы 1..1000, неверные значения, неизвестный ключ подсказывает `decalLimit` | `GameConfig` (CR-001) |
| `DialogueTests.cs` | 8 | Ход разговора по репликам и ответам, заглушка НПС в вышиванке, заморозка игры окном | `Dialogue`, `DialogueBox`, `NpcSetupTool` |
| `EventZoneTests.cs` | 5 | Зона срабатывает на игрока, текст, `once`/cooldown, свои действия, выбор шрифта | `EventZone`, `ScreenCaption` |
| `ForestHazeTests.cs` | 2 | Профиль дымки перекрывает только дымку; в Lvl1 стоит глобальный `Volume` | `ForestHazeTool`, `RetroColorVolume` |
| `ForestLayoutTests.cs` | 8 | Контуры лесов, данные эскиза, разброс деревьев, края закрыты стенами | `ForestLayout`, `ForestEdgeTool` |
| `FurryTests.cs` | 6 | Расчёты погони и удара, зона появления, собранный префаб, картинки и звуки | `FurryTactics`, `FurrySpawnZone`, `FurrySetupTool` |
| `GameConfigTests.cs` | 16 | Конфигурация ПЗ-1: допустимые значения применяются, неверные — понятная ошибка | `GameConfig` ([diagnostics.md](diagnostics.md#gameconfigcs)) |
| `GameSettingsTests.cs` | 12 | Значения из `PlayerPrefs` (битые, старые) зажимаются в границы | `GameSettings` |
| `GrindRailTests.cs` | 6 | Длина и направление перил, ближайшая точка на отрезке, перила из коллайдера (тонкая планка — одна линия, широкий ящик — две) | `GrindRail` ([skate.md](skate.md)) |
| `HeadCrushTests.cs` | 3 | Поиск головы при ударе с неба, неуязвимость игрока | `PlayerSlam`, `PlayerHealth` |
| `InventoryTests.cs` | 11 | Слоты, стопки до `maxStack`, переполнение, обмен и слияние слотов | `Inventory` ([items.md](items.md)) |
| `InvisibleWallTests.cs` | 3 | Стена держит физикой, выстрел проходит насквозь, слой Ignore Raycast | `InvisibleWall`, `Weapon` |
| `ItemWheelTests.cs` | 13 | Сектор по направлению мыши, мёртвая зона, предметы из инвентаря для сектора | `ItemWheel` ([ui.md](ui.md#itemwheelcs)) |
| `KeyBindingsTests.cs` | 7 | Умолчания уникальны, переназначение, обмен занятой клавиши, Esc нельзя, загрузка, картинки клавиш, подсказки показывают назначенную клавишу | `KeyBindings`, `KeyText` |
| `KickStreakTests.cs` | 15 | Ступени стрика подката и как бонусы доходят до игрока | `KickStreak`, `KickStreakTiers` |
| `LarpArtilleryTests.cs` | 7 | Кольцо-тайминг наводки, шанс поскользнуться в луже, тряска камеры | `TimingRing`, `LarpArtillery` |
| `Level2Tests.cs` | 17 | Туман растворяется и возвращается, перрон, Тесерик, луна, рыбы, край уровня, входы | `FogPatch`, `EdgeFog`, `SkyMoon`, `SkyFish`, `SceneEntrance`, `Level2Tool` |
| `LevelExitTests.cs` | 5 | Ключ и дверь, отладочные фигуры (пропуск без PSX_Dungeon) | `KeyPickup`, `ExitDoor`, `QuestKeys`, `LevelExitTool` |
| `LevelUiTests.cs` | 24 | Тема по сцене, картинки темы на месте, бумажка помещается на экран, рамка оружия | `LevelUiTheme`, `WeaponFrame`, `InventoryPaper` |
| `Lvl2ParkTests.cs` | 6 | Скейт-парк, мини-лесок, дорожки — в отмеченных местах, внутри площадки | `Level2ToolPark` |
| `Lvl2StoryTests.cs` | 9 | Сюжет Lvl2 из «диалог.docx»: флаги и условия реплик, Арлекино, вход в дом после йоги | `GameFlags`, `Dialogue`, `HarlequinMood`, `SceneEntrance` |
| `ObjectPoolContractTests.cs` | 13×2 | **Общий контракт** `IObjectPool<T>` для обеих реализаций: создание до ёмкости, LIFO-выдача, колбэки, переполнение `ReuseOldest` не превышает ёмкость и берёт самый старый, ёмкость 1, `Fail` возвращает `null` без изменения состояния | `IObjectPool`, `BoundedPool`, `LinkedPool` |
| `PartySkateTests.cs` | 12 | Вечеринка у Арлекино, вызов скейта из тучки | `HarlequinParty`, `PartyDancer`, `SkateSummoner`, `SkateCloud` |
| `PigBossTests.cs` | 7 | Окна оценки, попадание по дорожке, промах сбрасывает серию, `Detect` находит долю, маршруты внутри арены, ассеты | `PigRhythm`, `PigBoss`, `BoomboxBossArena` |
| `PlayerHealthTests.cs` | 9 | Урон, лечение, смерть, «залп» в окне считается одним ударом, мёртвый игнорирует урон | `PlayerHealth` ([player.md](player.md)) |
| `PlayerPortraitTests.cs` | 15 | Ступени эффектов портрета по 10 % | `PlayerPortrait.LevelFor` |
| `PlayerSlamTests.cs` | 6 | Урон и радиус удара с неба от высоты, ослабление к краю, цвет пыли | `PlayerSlam`, `SurfaceColor` |
| `ProbeReportTests.cs` | 12 | Публикация отчёта пробы: все строки, замена прежнего, инвариантная культура, отказы (нет каталога, путь — каталог, файл занят, сбой записи, цель заблокирована) — прежний отчёт сохраняется, дескрипторы освобождаются | `ProbeReport` ([diagnostics.md](diagnostics.md#probereportcs)) |
| `QuestLogTests.cs` | 16 | Журнал: добавление, статусы, порядок; книга заданий по сюжету | `QuestLog`, `QuestBook`, `QuestKeys`, `InventoryPaper` |
| `ShotTableTests.cs` | 18 | Детерминизм последовательной версии, версия на Jobs совпадает, разбиение на части без щелей, «гоночный» вариант в одном потоке; кадр `LogSinkClient` (длина big-endian, обрезка по границе символа) | `ShotTable`, `ShotTableJobs`, `LogSinkClient` |
| `SkeletonSpawnZoneTests.cs` | 6 | Точки появления держат дистанцию, при тесноте всё равно размещаются, одинаковый seed — одинаковая раскладка | `SkeletonSpawnZone` |
| `SkeletonTacticsTests.cs` | 22 | Прицеливание лучника (без/с гравитацией, упреждение, вне досягаемости), щит, досягаемость по высоте | `SkeletonTactics` ([enemies.md](enemies.md)) |
| `SpecialItemRevealTests.cs` | 7 | Клик только по предмету, «выпрыгивание», текстуры ауры, копия без скриптов, наклон плоского предмета, звук, тестовый предмет в SampleScene | `SpecialItemReveal`, `SpecialItemPickup` |
| `SpeedMotionBlurTests.cs` | 7 | Интенсивность размытия по скорости, неверный диапазон | `SpeedMotionBlur` |
| `TerrainPaintTests.cs` | 6 | Покраска Terrain кистью, веса слоёв травы | `TerrainPaint`, `GroundSetupTool.LayerWeights` |
| `TestUtil.cs` | — | Помощники: `CallAwake`, `AreClose(Vector3, Vector3)`, `MakeItem(name, maxStack, kind)` | — |
| `TreeScatterTests.cs` | 5 | Смесь из отмеченных деревьев, расстояние между стволами | `TreeScatter` |
| `WeaponSoundsTests.cs` | 4 | Синтез звуков: громко в начале и затухает, варианты различаются, seed детерминирован, формат клипов | `WeaponSounds` |
| `WeaponTests.cs` | 16 | Спад урона с расстоянием, разброс в конусе, патроны в запас, щелчок пустого, отдача в воздухе | `Weapon` |
| `WhiskeyTests.cs` | 4 | Виски: урон выше на время, «кураж» камеры нарастает и спадает, стакается со стриком | `PlayerStatusEffects.ApplyDrunk` |
| `YogaClassTests.cs` | 5 | Друзья Арлекино держат позы, на E — надпись вместо разговора | `YogaClass`, `YogaFriend` ([dialogue.md](dialogue.md)) |
| `YogaRhythmTests.cs` | 7 | Схема кругов, окна точности, очки с серией, промахи, картинки | `YogaRhythm`, `YogaMiniGame` |
| `ZoneDiagnosticsTests.cs` | 2 | Динамическая диагностика (МДК.03.02 ПЗ-4): серия «выстрел/перезарядка/тик» `AmmoMagazine` не выделяет память (`Is.Not.AllocatingGCMemory`); серия ошибочных путей `ProbeReport` освобождает дескрипторы (WinAPI `GetProcessHandleCount`) | `AmmoMagazine`, `ProbeReport` |

Числа в колонке «Тестов» — количество атрибутов `[Test]`/`[UnityTest]`/`[TestCase]` в файле (у параметризованных фикстур ×2 — по числу реализаций пула).

## Чего тестами не покрыто

Режиссёры боёв (`WendigoFight`, `PigBossFight`), `BridgeRun`, `TutorialDirector`, `GameHUD`, `PauseMenu`, `MainMenu`, `SceneTransition`, `LoadingScreen` (кроме кадров), `SaveGame` и `SceneCarry` напрямую не тестируются — их проверяет игра и смоук-прогон собранной сборки (`-ciSmoke`, [diagnostics.md](diagnostics.md#diagnosticsrunnercs)).
