# UI: HUD, меню, пауза, кат-сцены

[← К оглавлению](README.md)

Папка `Assets/Game/Scripts/UI/`, модуль **UI** (30 файлов, ~7,1 тыс. строк). Общее правило модуля: **интерфейс строится из кода**. В сцене нужен только объект с `GameHUD` (уровни) или `MainMenu` (сцена меню); всё остальное — канвы, рамки, кнопки, тексты — создают фабрики `X.Create(...)`. Картинки берутся из `Resources/UI/...` (их режут питон-скрипты `tools/sprites/*.py`, `tools/ui/*.py`, см. [tooling.md](tooling.md)). Шрифт меню — Pirata One (только латиница), поэтому часть надписей английская; русские тексты рисуются встроенным `LegacyRuntime.ttf`.

Связанные сценарии: [запуск и меню](scenarios.md#1-запуск-игры-и-загрузка-конфигурации), [уровни, квесты, UI и пауза](scenarios.md#5-уровни-и-квесты-ui-и-пауза).

## Кто кого строит

```mermaid
graph TD
  GameHUD -->|Start| PlayerPortrait
  GameHUD --> LowHealthSign
  GameHUD -->|если есть Inventory| InventoryPaper
  GameHUD -->|если есть Inventory| WeaponFrame
  GameHUD -->|если есть Inventory| ItemWheel
  GameHUD --> PauseMenu
  GameHUD --> DeathScreen
  GameHUD -.тема.-> LevelUiTheme
  PauseMenu --> MenuSettingsPage
  PauseMenu --> DiscButton
  PauseMenu --> AmmoBoxButton
  MainMenu --> MenuSettingsPage
  MainMenu --> MenuButtonHover
  MenuButtonHover --> MenuCardTilt
  DiscButton --> MenuButtonHover
  MainMenu -->|новая игра| CutscenePlayer
  CutscenePlayer --> CutsceneFlow
  CutsceneFlow --> Cutscene
  MainMenu --> LoadingScreen
  PauseMenu --> LoadingScreen
  DeathScreen --> LoadingScreen
  InventoryPaper --> UISprites
  MenuSettingsPage --> UISprites
  subgraph "появляются сами (RuntimeInitializeOnLoadMethod)"
    SpeedLines
    CrushText
    ScreenCaption
  end
  subgraph "мини-игры Lvl3_Bridge (строит LarpArtillery)"
    DroneFeed
    ShotCounter
    TelegraphTape
    TimingNotebook
  end
```

Порядок отрисовки канв (sortingOrder, встречается в коде): полоски скорости 50 → HUD 100 → диалоги 250 → пауза 300 → показ особого предмета 400 → экран загрузки 600. Экран смерти — своя канва над паузой.

## Глобальные «флаги открытости»

Многие системы игры спрашивают статические свойства UI вместо событий — это основная связность модуля с остальными:

| Свойство | Кто выставляет | Кто читает (примеры) |
|---|---|---|
| `PauseMenu.IsPaused` | `PauseMenu.Pause/Resume` | `CameraPOV`, `DialogueBox`, `ItemWheel`, `SkateSummoner`, `PlayerReach`, мини-игры и боссы |
| `ItemWheel.IsOpen` | `ItemWheel` | `CameraPOV`, `Weapon`, `Sword`, `WeaponSway`, `RifleControls`, `PauseMenu` |
| `SpecialItemReveal.IsOpen` | `SpecialItemReveal` | `PauseMenu`, `ItemWheel`, `Inventory` |
| `CutscenePlayer.IsPlaying` | `CutscenePlayer` | `MainMenu`, `QuestGuide` |
| `LoadingScreen.Visible / Loading` | `LoadingScreen` | `QuestDirector` (не показывает сообщения под экраном загрузки), `MainMenu` |
| `TimingNotebook.IsOpen` | `TimingNotebook` | `LarpArtillery`, `WendigoFight` |

**Подводный камень.** Каждое окно, которое замораживает игру (`PauseMenu`, `SpecialItemReveal`, `DialogueBox`), само сохраняет и восстанавливает `Time.timeScale` и `PlayerInputLock.Locked` (`wasLocked`). Если два таких окна закрываются не в обратном порядке открытия, восстановится «чужое» значение. Поэтому `PauseMenu.CanPause()` не открывает паузу при открытых диалоге, колесе, показе предмета, журнале и после смерти, а `SpecialItemReveal` ждёт в очереди, пока закроются разговор, пауза и мини-игра.

---

## HUD уровня

### GameHUD.cs

Корень HUD (448 строк). В сцене нужен только объект с этим компонентом. `Start()`:

1. находит недостающие ссылки через `FindFirstObjectByType`: `Inventory`, `PlayerHealth`, `PlayerStatusEffects`, `WeaponSwitcher` (включая неактивные);
2. выбирает тему: `LevelUiTheme.For(uiFromScene ? LevelUiTheme.StyleForScene(scene.name) : uiStyle)`;
3. `EnsureEventSystem()` — создаёт `EventSystem` + `StandaloneInputModule`, если его нет;
4. строит канву, прицел, красную вспышку урона, портрет (`PlayerPortrait.Create`), знак «мало здоровья» (`LowHealthSign.Create` над портретом), полоску энергетика (пиксельную, если назначены спрайты, иначе простую), патроны, сообщения;
5. если есть `Inventory`: `QuestDirector.SyncNow()`, затем `InventoryPaper.Create(..., QuestLog.Current, ...)`, `WeaponFrame.Create`, `ItemWheel.Create`;
6. `PauseMenu.Create`, `DeathScreen.Create`;
7. подписки: `health.Damaged → OnDamaged`, `health.Died → OnDied`, `HudMessages.Posted → ShowMessage` (отписка в `OnDestroy`).

`Update()`: `UpdateBoost()` (таймер энергетика из `PlayerStatusEffects`), `UpdateAmmo()`, `UpdateMessages()`, прозрачность прицела `1 - RifleControls.AimAmount`, затухание вспышки урона.

`UpdateAmmo()` берёт `weaponSwitcher.CurrentWeapon` → `Weapon` и выводит `CurrentAmmo` / `ReserveAmmo` (`InfiniteReserve` → «/ ∞»), красным — ноль; при `IsReloading` — надпись перезарядки и иконка «открытого ящика». Текст обновляется только при изменении значений (кэш `lastMag/lastReserve`).

Публичное: `Theme`, `Paper`, `Wheel`, `Weapons`, `Portrait`, `LowSign`, `ShowWeaponFrame(bool)` (зовёт `LarpArtillery` — на время мини-игры рамка оружия прячется). Пользователи: `QuestDirector`, `SkateHUD` (берёт из HUD пиксельные спрайты), `LarpArtillery`, редакторные `WeaponSetupTool`, `ArtUpgradeTool` (ставят компонент в сцену).

**Подводные камни.** Без `Inventory` в сцене не будет журнала, колеса и рамки оружия — молча. Ссылки ищутся один раз в `Start`, поэтому игрок, появившийся позже (`PlayerToSceneTool` ставит его в сцену заранее), не подхватится.

### PlayerPortrait.cs

Портрет рыцаря слева снизу (584 строки — самый большой файл UI). Копия модели рыцаря **без скриптов** ставится далеко под картой на слой `Portrait`; своя камера рендерит её в маленькую `RenderTexture`. Голова дышит, оглядывается, дёргается от урона (через события `PlayerHealth`). `LevelFor(health, max)` даёт ступень повреждений 0..10 (каждые 10 %): грязь, потёртости, вмятина, кровь, покачивание, тряска в такт сердцу, «троение», череп при 0. Картинки — `Resources/UI/Portrait`. `SetOverride(Texture)` подменяет лицо (используется в сюжетных сценах). Отдаёт координаты `RightEdge`, `TopEdge`, `CenterX` — по ним `GameHUD` раскладывает соседей. Ищет `KnightAnimator` и `Light` через `Find`. Тест — `PlayerPortraitTests`.

**Подводный камень.** Нужен слой `Portrait` в настройках проекта; без него камера портрета увидит всю сцену.

### LowHealthSign.cs

Знак «курить можно» над портретом при `IsLow(hp, max, threshold)` (`hp > 0 && hp <= max * threshold`). Плавно проявляется, пульсирует (`pulse`, `pulseSpeed`), гаснет при лечении или смерти. Текстура `Resources/UI/LowHealth/smoking_sign`. Создаёт `GameHUD`.

### WeaponFrame.cs

Рамка оружия слева сверху. Как и портрет: копии мешей оружия игрока на слое `Portrait` далеко под уровнем, своя камера в `RenderTexture`; оружие стоит на «карусели» (`CarouselRadius`, `CamDistance`), колесо мыши → `WeaponSwitcher` меняет оружие → карусель поворачивается (`Angle` → `TargetAngle`). `Rebuild()` пересобирает карусель (например, после получения оружия — по событиям `Inventory`). Рамка — `UI/Hud/weapon_frame` или `LevelUiTheme.weaponFrame` (черепа на Lvl3). На скейте окно темнеет. Тест — `LevelUiTests`.

### ItemWheel.cs

Колесо расходников на Tab (313 строк). Три сектора `Entries` (энергетик, виски, сигареты) с границами `Borders = {90, 210, 330}` градусов. Курсор не показывается: сырое движение мыши копится в `Pointer` (`mouseGain`, `deadZone`) и выбирает сектор. Отпустил Tab → `Release(true)` → `inventory.FindConsumable(effect)` → `inventory.UseItem(item)`. Esc, пауза, диалог, смерть — `Release(false)`, ничего не применяется.

Открыть можно, только если журнал закрыт, инвентарь не занят и `!PlayerInputLock.Locked && !PauseMenu.IsPaused && !DialogueBox.IsOpen && !SpecialItemReveal.IsOpen`. Пока `IsOpen`, камера и оружие стоят сами (каждый читает флаг), ходить можно. Статика сбрасывается `ResetStatic()` по `RuntimeInitializeOnLoadMethod`. Тест — `ItemWheelTests`.

Клавиша — поле `key = KeyCode.Tab`, но опрашивается через `KeyBindings.Map(key)`: в поле лежит клавиша **по умолчанию**, реально нажимается та, что назначена на странице CONTROLS. Тот же приём (`Map` от клавиши по умолчанию) используют и другие скрипты.

**Подводный камень.** Отпускание Tab = применение (`Release(true)`): если игрок повёл мышь случайно, предмет потратится. Отмена — только Esc (или пауза/диалог/смерть).

### InventoryPaper.cs

Журнал заданий на J. Название историческое: раньше это была «бумажка инвентаря», теперь на ней **только задания** (`QuestLog`). Активные — сверху, выполненные и проваленные — бледнее (`Mark(QuestStatus)`). Клик по активному заданию выбирает его в `QuestTracker` (к цели поведёт `QuestGuide`), повторный — снимает. Открытие/закрытие — через `Inventory.SetOpen` и событие `inventory.OpenChanged` (камера стоит, курсор виден). У окна Win7 (Lvl2) крестик в заголовке закрывает журнал. Оформление — `LevelUiTheme`, без темы — лесная бумажка. `RefreshQuests()` перерисовывает список. Тест — `QuestLogTests`.

### LevelUiTheme.cs

Данные темы уровня (без `MonoBehaviour`): `enum LevelUiStyle {Default, Forest, CatHead, War}`, `enum PauseButtonStyle`, класс `LevelUiTheme` с полями бумажки (`paperSprite`, `paperSliced`, `paperBackground`, `paperSize`, `contentInsets`, крестик), рамок, кнопок паузы, цветов. `StyleForScene(name)`: `Lvl1` → Forest; `Lvl2`, `Lvl2_Boombox` → CatHead; `Lvl3`, `Lvl3_Bridge`, `Lvl3_Tower` → War; остальное → Default (`For` возвращает `null` — «старый» HUD). Картинки — `Resources/UI/Levels/<уровень>/` (режут `tools/sprites/level_ui.py`, `lvl3_ui.py`). Размеры — в пикселях канвы 1920×1080. Тест — `LevelUiTests`.

**Подводный камень.** Тема выбирается по **строке имени сцены**: новая сцена уровня (например, ещё один `Lvl3_*`) без строки в `switch` получит тему Default.

### KeyText.cs

Две вещи в одном файле. `KeyGlyphs` (статический) режет строку на куски «текст / клавиша» (`Split`, `HasKey`), подменяет клавиши по умолчанию на назначенные сейчас (`KeyBindings.Map`, `Current`), отдаёт спрайт клавиши (`Resources/UI/Hud/Keys/`). `KeyText : BaseMeshEffect, ILayoutElement` вешается на обычный `Text` (`KeyText.Attach(text)`): гасит его меш и раскладывает куски сам — слова отдельными `Text`, клавиши — `Image`, с переносами и выравниванием. `fixedKeys` — не подменять (ритм-игра Свинтуса на D F J K). Используется почти везде, где есть подсказки: `DialogueBox`, `ScreenCaption`, `SkateHUD`, `TutorialDirector`, мини-игры и UI боссов. Тест — `KeyBindingsTests`.

### UISprites.cs

Процедурные спрайты «кожаной сумки»: `Leather` (9-slice со строчкой), `Flap`, `Handle`, `Buckle`, `Frame`. Генерируются один раз и кэшируются в статическом словаре. Пользователи: `InventoryPaper`, `MenuSettingsPage`.

---

## Пауза, смерть, загрузка

### PauseMenu.cs

Пауза на Esc (`[DefaultExecutionOrder(-50)]` — раньше `Inventory`, чтобы Esc при открытом журнале закрыл журнал, а не открыл паузу). Создаёт `GameHUD` через `PauseMenu.Create(parent, health, inventory, theme)`.

- `Pause()`: `IsPaused = true`, запоминает `PlayerInputLock.Locked` и ставит `true`, `Time.timeScale = 0`, `AudioListener.pause = true`, курсор свободен.
- `Resume()`: восстанавливает `Locked`, курсор захвачен, `timeScale = 1`, звук идёт.
- Кнопки: QUICK SAVE (`SaveGame.Save(slot)`, слот — выбранный в меню, по умолчанию 0; при ошибке — `SaveGame.LastError`), QUICK LOAD (`SaveGame.Exists/Load`), SETTINGS (`MenuSettingsPage`), MAIN MENU (снимает `Locked` и `WeaponsBlocked`, `LoadingScreen.Load(menuScene)`), BACK.
- Esc в настройках сначала отдаётся `MenuSettingsPage.HandleEscape()` (отмена захвата клавиши / закрытие CONTROLS).
- Вид кнопок — по `theme.pauseButtons`: рамки с руками (`MainMenu.HandsCard`), диски (`DiscButton`, Lvl2), ящики (`AmmoBoxButton`, Lvl3).
- Анимация — по `Time.unscaledDeltaTime` (на паузе `timeScale = 0`).

**Подводный камень.** `Resume()` ставит `timeScale = 1`, а не сохранённое значение: если пауза открыта во время замедления времени (например, эффекта), после неё время пойдёт обычно. `OnDestroy` размораживает игру (`Unfreeze`), если пауза уничтожается при смене сцены, пока открыта.

### MenuSettingsPage.cs

Страница SETTINGS для меню и паузы (`Build(page, font, panelSprite, pos, ...)`). Строки «название — ползунок — значение» пишут прямо в `GameSettings` (PlayerPrefs) и действуют сразу: громкость, мышь, FOV, тряска камеры, полный экран. Вторая панель CONTROLS: чувствительность и инверсия мыши, клавиши всех действий `KeyBindings.Act`. `StartCapture(act)` → ждёт клавишу или кнопку мыши → `Assign(KeyCode)`; занятая другим действием клавиша меняется местами; Esc — отмена. `HandleEscape()` и `CloseAll()` — статические, их спрашивают `MainMenu` и `PauseMenu` перед закрытием. RESET KEYS — всё по умолчанию.

### DeathScreen.cs

Экран смерти. `Create(parent, health)` подписывает `Show` на `health.Died`. `Show()`: прячет остальной UI (`hudFadeTime`), находит `CameraPOV` и запускает `DeathCamera.Begin(...)` (камера падает), затемнение, могильная дымка (`fogStart/fogTime`), карта таро «Смерть» (`cardStart/cardTime`), меню (`menuStart`): «Ещё раз» → `LoadScene(активная сцена)`, «В меню» → `LoadScene("MainMenu")`, «Настройки» — заглушка. `LoadScene` ставит `timeScale = 1`, снимает `PlayerInputLock.Locked` и `WeaponsBlocked` и зовёт `LoadingScreen.Load`. Картинки и шейдеры — `Resources/UI/Death` (готовит `tools/ui/death_assets.py`).

### LoadingScreen.cs

Экран загрузки (`DontDestroyOnLoad`, порядок 600). Кадры кольца и человечка — листы `Resources/UI/Loading/loading_ring`, `loading_man`, листаются по `Time.unscaledTime` (`RingFrame`, `ManFrame` — чистые функции для тестов). API:

- `Load(scene)`: если уже грузит — выход; **`SceneCarry.Capture(scene)`** (предметы, патроны, здоровье — с собой, см. [level.md](level.md#inventorysnapshotcs)); корутина `Run`: `Show(0.15)` → два кадра → `LoadSceneAsync` → ждать `isDone` → `Settle()` → `Hide()`.
- `Settle()`: ждёт 6 кадров подряд быстрее `SettleFrame` (0,05 с) — шейдеры собраны — но не дольше `SettleMax` (8 с) и не меньше `MinShown` (0,5 с).
- `CoverNextLoad()`: сцену грузит кто-то другой (меню после вступления) — показать сразу, убрать по `SceneManager.sceneLoaded` + `Settle`.
- `Show/Hide` по частям — для `SceneTransition` (спираль).

Пользователи: `MainMenu`, `PauseMenu`, `DeathScreen`, `ExitDoor`, `SceneTransition`, `QuestDirector`, `TutorialDirector`, `EndingScreen`, `SaveGame`. Статика сбрасывается в `SubsystemRegistration`.

**Подводный камень.** `SceneCarry.Capture` вызывается для **любой** загрузки через `Load`. Сам `Capture` пропускает перезагрузку той же сцены («Ещё раз» — остаётся снимок входа) и мёртвого игрока; при «В меню» из паузы снимок снимается «в MainMenu» и там никому не нужен — его затирает `SaveGame` при новой игре или загрузке (см. [level.md](level.md#inventorysnapshotcs)).

---

## Главное меню

### MainMenu.cs

Сцена `MainMenu` (первая в сборке). Страницы `enum Page`: главная (PLAY / SETTINGS / CREDITS / EXIT), слоты, настройки, титры. `Start()` снимает `PlayerInputLock.Locked` и `WeaponsBlocked` (могли остаться после смерти), создаёт `EventSystem`, строит страницы.

`StartGame(slot)`:

1. если идёт кат-сцена, загрузка или `LoadingScreen.Loading` — выход;
2. слот занят → `SaveGame.Load(slot)`; не читается → лог `[INFO][Menu] ... новая игра`;
3. `SaveGame.NewGame(slot)`; первая сцена — `tutorialScene` («Tutorial»), если `Application.CanStreamedLevelBeLoaded`, иначе `gameScene` («SampleScene»);
4. без вступления → `LoadingScreen.Load(first)`;
5. со вступлением → `LoadSceneAsync(first)` с `allowSceneActivation = false`, параллельно `CutscenePlayer.Play(intro, ...)`; по окончании — `LoadingScreen.CoverNextLoad()` и активация сцены.

Слоты: `SaveGame.Peek(index)` даёт место и время на карточке; ERASE — двойной клик (`armed`) → `SaveGame.Delete`. EXIT → `Application.Quit()` (в редакторе — выход из Play Mode). Публичный статический `HandsCard(...)` — кнопка «рамка с руками», её же использует `PauseMenu`. Константы `Folder = "UI/Menu/"`, `IntroPath`. Тест — `CutsceneTests` (связь меню со вступлением).

**Подводный камень.** Имена сцен — строки в полях компонента (`gameScene`, `tutorialScene`); переименование сцены без правки поля ломает новую игру (Tutorial проверяется `CanStreamedLevelBeLoaded`, `gameScene` — нет).

### MenuButtonHover.cs

«Левитация» карточки как в Steam: подъём над тенью (`lift`), масштаб (`hoverScale`), покачивание (`bob`), наклон к курсору (`maxTilt` → `MenuCardTilt.Set`), цвет надписи, просадка при нажатии. Вешается на **тень** — она стоит на месте и ловит мышь, поэтому карточка не дёргается, уезжая из-под курсора. Время — unscaled.

### MenuCardTilt.cs

`BaseMeshEffect`: перспективный наклон UI-графики. Канва рисуется без перспективы, поэтому вершины сдвигаются вручную: глубина `z = tilt.x·x + tilt.y·y`, точка стягивается к центру с фокусом `focal`. Все графики карточки считают в одном `space`, поэтому рамка и надпись наклоняются вместе.

### DiscButton.cs

Кнопка-диск паузы Lvl2: CD крутится (`idleSpeed`), при наведении раскручивается до `hoverSpeed` с ускорением `accel`; левитация — через `MenuButtonHover`. `Create(...)` возвращает `Button`.

### AmmoBoxButton.cs

Кнопка паузы Lvl3: ящик с патронами слева, надпись справа; наведение (`SetOver`) открывает ящик (спрайт `open` с лентой, ширина `openWidthK`), подпрыгивание, надпись светлеет и отъезжает. Мышь ловит вся строка.

---

## Кат-сцены

```mermaid
sequenceDiagram
  participant MM as MainMenu
  participant CP as CutscenePlayer
  participant CF as CutsceneFlow
  participant LS as LoadingScreen
  MM->>MM: LoadSceneAsync(first), allowSceneActivation=false
  MM->>CP: Play(intro, onFinished, false)
  loop каждый кадр
    CP->>CF: VisibleChars(now), HintAlpha(now)
    Note over CP: пробел / Enter / ЛКМ
    CP->>CF: Advance(now)
    CF-->>CP: Step (дописать / следующий / конец)
  end
  CP->>MM: onFinished()
  MM->>LS: CoverNextLoad()
  MM->>MM: allowSceneActivation = true
```

### Cutscene.cs

`ScriptableObject` (`Create > BeerAndDragon > Cutscene`). Вложенный `Slide`: `image`, текст, `fadeIn`, `flash`, `shake`, наезд/сдвиг за `moveTime`, музыка `loop` и `sting`. На сцене: `slides`, `endSting`, `startFade`, `endFade`, `textDelay`, `charsPerSecond`, `hintDelay`; `VisibleChars(text, t)` — сколько букв видно. Вступление — `Resources/UI/Intro/IntroCutscene`. Пользователи: `MainMenu`, `CutscenePlayer`, `CutsceneFlow`, `BridgeRun` (Level), тест `CutsceneTests`.

### CutsceneFlow.cs

Чистая логика хода кат-сцены **без Unity-объектов** (поэтому покрыта тестами). Время передаётся снаружи. `Advance(now)`: пока текст печатается — дописать сразу; дописан — следующий слайд; на последнем — конец (`EndAt`, `Ending`). Нажатия в первые `MinShow = 0.3` с слайда игнорируются (двойное нажатие не пролистывает). `HintAlpha(now)` — подсказка «пробел» через `hintDelay` после `TextDoneAt`. Тест — `CutsceneTests`.

### CutscenePlayer.cs

Проигрыватель поверх всего (356 строк): `Play(cutscene, onFinished, destroyOnFinish)` — статическая фабрика, `IsPlaying` — идёт ли сцена. Картинки во весь экран с медленным наездом, текст по буквам на тёмной полосе, свои `AudioSource` (удар + две петли для перехода между слайдами); если в сцене нет `AudioListener` (в меню своего «уха» нет) — добавляет его себе. Кнопки продолжения — через `KeyBindings`; пропуск всей сцены — удерживать Esc `SkipHoldTime = 0.9` с (полоска справа внизу). `internal Press()` — для тестов. Использует `SpeedLines.NewText` (общая фабрика текста с обводкой). Пользователи: `MainMenu`, `QuestGuide`.

---

## Надписи и эффекты поверх экрана

### SpeedLines.cs

Аниме-полоски по краям экрана и надпись ступени стрика подката. Появляется сама: `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]` подписывается на `KickStreak.Spawned` → `Create(streak)`. Число, яркость и близость клиньев к центру растут со ступенью (`KickStreakTiers`); клинья перетасовываются каждые `flickerEvery`. Надпись ступени («kill», «not bad», «amazing», «WHO ARE YOU?») и «x7» шрифтом меню (`Resources.Load<Font>(MainMenu.Folder + "PirataOne-Regular")` — так же грузят шрифт `CrushText`, `ScreenCaption`, `CutscenePlayer`; отсюда «зависимость» этих файлов от `MainMenu`). `internal static NewText(...)` — общая фабрика текста, её используют `CrushText`, `ScreenCaption`, `CutscenePlayer`. Своя канва порядка 50.

### CrushText.cs

«SHATTERED!» посреди экрана при раздавленной голове. `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]` подписывается на `PlayerSlam.HeadCrushed`; объект создаётся при первом событии. Выпрыгивает с наклоном, держится `hold`, тает `fade`.

### ScreenCaption.cs

Временный текст под центром экрана. Подписан (`BeforeSceneLoad`) на `EventZone.TextRequested`; также вызывается напрямую `ScreenCaption.Show(text, seconds, color)` из ~15 скриптов уровней и боссов. Новый текст сменяет старый. `HasCyrillic(s)` выбирает шрифт: латиница — Pirata One, кириллица — встроенный. Ширина не больше `MaxWidth = 1040`, поля `SideMargin = 450` (слева портрет); не влез — шрифт уменьшается. Поддерживает клавиши в тексте (`KeyText`). Тесты — `EventZoneTests`, `YogaClassTests`.

### RainbowText.cs

`BaseMeshEffect`: каждая буква своего цвета, радуга бежит по буквам, буквы покачиваются волной. Время реальное. Пользователь — `SceneTransition`.

### SpecialItemReveal.cs

Показ особого предмета (скейт от Арлекино, грамота…), 576 строк. `Show(model, title, description, onAccept, aura)` кладёт `Request` в статическую очередь; показ начинается, когда закрыты разговор (`DialogueBox`), пауза, мини-игры (`YogaMiniGame.Current`, `HarlequinParty.Current`) и нет погони (`FurryEnemy`). На время показа: `timeScale = 0`, `PlayerInputLock.Locked = true` (старые значения сохраняются), весь UI прячется. Сцена показа — отдельная «сцена» в точке `Stage = (0, -5000, 0)` со своей камерой; предмет крутится, сзади аура (лучи, свечение `SpecialItem/RevealGlow`), звук `SpecialItem/wow`. Забрать — клик по предмету → `onAccept`. Порядок канвы 400. Пользователи: `Inventory`, `SpecialItemPickup`, `HarlequinParty`, `HarlequinMood`, `BridgeCallout`, `PigBossFight`, `WendigoFight`. Тест — `SpecialItemRevealTests`.

---

## UI мини-игры «батарея» (Lvl3_Bridge) и боёв

### DroneFeed.cs

Окно FPV-дрона в правом верхнем углу: отдельная камера пишет в `RenderTexture`, поверх — REC, время, помехи. `Show(lookAt, from)` — заход издалека за `approach` с, затем облёт по дуге (`orbitSpeed`) с креном `Roll`; `Hide()` выключает и камеру. `Shake(amount)`. Синглтон `Instance`, создаётся `Create()`. Пользователи: `LarpArtillery`, `SpriteCrowd`.

### ShotCounter.cs

Счётчик «N/10» со значком снаряда справа снизу. `Show(shell, need)`, `Hide()`, `Set(value, good, quiet)`: попадание — снаряд дёргается (`Twitching`), промах — красная вспышка. Пользователь — `LarpArtillery`.

### TelegraphTape.cs

Бумажная лента телеграфа: `Print(message, paper, morse, printTime, hold)` — лента выползает (`Extended` 0..1), пока стучит морзянка со случайного места записи (`SoundStart`), через `hold` втягивается. `Hide()`. Пользователь — `LarpArtillery`.

### TimingNotebook.cs

Два типа. `TimingRing` — чистая логика «расширяющегося кольца»: `Radius(t)`, `InWindow(t)`, `Judge(t)` → `Result` (попал / рано / поздно), `Expired(t)`. `TimingNotebook : MonoBehaviour` — окно-блокнот с тремя раундами (`Labels`: угол возвышения, азимут, заряд), `Current`, `IsOpen`, `Results`. Клавиши — через `KeyBindings`, подсказки — `KeyText`. Пользователи: `LarpArtillery` (наводка батареи), `WendigoFight`. Тест — `LarpArtilleryTests`.

---

## Зависимости модуля

На карте модулей UI — один из самых связанных: зависит от Core (`KeyBindings`, `GameSettings`, `SaveGame`), Player (`PlayerHealth`, `PlayerInputLock`, `PlayerStatusEffects`, `KnightAnimator`, `DeathCamera`, `KickStreak`, `PlayerSlam`, `PlayerReach`), Items (`Inventory`, `ItemDefinition`, `HudMessages`, `PickupGlow`), GunScript (`Weapon`, `WeaponSwitcher`, `RifleControls`), Quests (`QuestLog`, `QuestDirector`, `QuestTracker`, `QuestBook`), Dialogue (`DialogueBox`, `YogaMiniGame`), Enemies (`FurryEnemy`), Level (`EventZone`, `SceneCarry`), Boss (`HarlequinParty`) — и сам используется почти всеми этими модулями (через статические флаги и `KeyText`/`ScreenCaption`). Отсюда циклы UI ↔ Player/Items/Quests/Dialogue, перечисленные в [карте модулей](../architecture/module-map.md#циклические-зависимости).
