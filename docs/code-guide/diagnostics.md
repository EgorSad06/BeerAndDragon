# Diagnostics, Config и Lab: журнал, конфигурация, пробы

[← К оглавлению](README.md) · Сценарии: [запуск](scenarios.md#1-запуск-игры-и-загрузка-конфигурации), [пробы](scenarios.md#6-диагностические-пробы)

Папка `Assets/Game/Scripts/Diagnostics/`. По [`modules.json`](../architecture/modules.json) её файлы разнесены по трём модулям:

| Модуль карты | Файлы | Ответственность |
|---|---|---|
| **Diagnostics** | `GameLog.cs`, `DiagnosticsRunner.cs`, `BuildInfo.cs`, `ProbeReport.cs`, `ProbeRunner.cs`, `LogSinkClient.cs` | журнал, версия сборки, выход с кодом, smoke-прогон, серии замеров |
| **Config** | `GameConfig.cs` | чтение и проверка `game-config.json` |
| **Lab** | `ExperimentProbes.cs`, `IoProbe.cs` (+ `GunScript/ShotTable.cs`, `ShotTableJobs.cs`, см. [weapons.md](weapons.md#shottablecs)) | эксперименты МДК.01.04 ПЗ-4 в собранной игре |

Всё здесь — статические классы и два служебных `MonoBehaviour`, которые создаются из кода (на сценах их нет). Точки входа — атрибуты `[RuntimeInitializeOnLoadMethod]`, Unity вызывает их сама.

## Граф зависимостей внутри папки

```mermaid
graph LR
  GameLog --> BuildInfo
  GameLog --> GameConfig
  GameLog --> LogSinkClient
  GameLog --> DiagnosticsRunner
  GameConfig --> ObjectPoolFactory["ObjectPoolFactory (Core)"]
  GameConfig --> FlatJson
  GameConfig -.журнал, аргументы.-> GameLog
  DiagnosticsRunner -.-> GameLog
  DiagnosticsRunner --> BuildInfo
  DiagnosticsRunner --> GameConfig
  LogSinkClient -.-> GameLog
  ProbeRunner --> ProbeReport
  ProbeRunner -.-> GameLog
  ExperimentProbes --> ProbeRunner
  ExperimentProbes --> IoProbe
  ExperimentProbes --> ShotTable["ShotTable / ShotTableRace (GunScript)"]
  ExperimentProbes --> ShotTableJobs["ShotTableJobs (GunScript)"]
  BulletHoleProbe["BulletHoleProbe (GunScript)"] --> ProbeRunner
```

Пунктир — обратные вызовы в `GameLog` (запись в журнал, разбор аргументов `HasArg`/`ArgValue`). Из-за них на карте модулей есть цикл **Config ↔ Diagnostics** (объяснён в [module-map.md](../architecture/module-map.md#циклические-зависимости)).

## Порядок инициализации

Unity вызывает статические инициализаторы в таком порядке (по `RuntimeInitializeLoadType`):

| Этап | Метод | Что делает |
|---|---|---|
| `SubsystemRegistration` | `GameLog.ResetStatics` | сбрасывает `VerboseEnabled`, `writer` (нужно при выключенной перезагрузке домена в редакторе) |
| `SubsystemRegistration` | `SaveGame.ResetOnStart` ([core.md](core.md#savegamecs)) | сбрасывает слот, подписка на `sceneLoaded` |
| `BeforeSceneLoad` | `GameLog.Bootstrap` | журнал, конфигурация, `DiagnosticsRunner` (подробно ниже) |
| `BeforeSceneLoad` | `GameSettings.Init`, `KeyBindings.Init` ([core.md](core.md)) | настройки и клавиши из `PlayerPrefs` |
| `AfterSceneLoad` | `ExperimentProbes.Init` | переход на сцену `-scene`/`SampleScene`, запуск проб ПЗ-4 |

Порядок методов одного этапа между собой Unity не гарантирует. Код от этого не зависит: `GameSettings`/`KeyBindings` не пишут в журнал.

---

## GameLog.cs

**Назначение.** Единый журнал игры и «загрузчик» диагностики. Статический класс.

**Ключевые члены.**
- `Bootstrap()` — `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`, первая точка входа игры:
  1. читает `Environment.GetCommandLineArgs()`, `-diag` → `VerboseEnabled`;
  2. `OpenFile()` — файл `<persistentDataPath>/logs/game_<yyyyMMdd_HHmmss>.log` (UTF-8 без BOM, `AutoFlush`);
  3. `LogSinkClient.ConnectIfRequested(args)` — дубль журнала по TCP (`-logSink`);
  4. подписка `Application.logMessageReceivedThreaded += OnUnityLog`, `AppDomain.UnhandledException`, `Application.quitting` (запись «Выход», `LogSinkClient.Close()`, закрытие файла);
  5. `-version` → `Debug.Log(BuildInfo.Full)` и `Quit(0)`;
  6. пишет в журнал версию, Unity, ОС, CPU/RAM/GPU, аргументы, путь журнала;
  7. `GameConfig.Load(args)` → при ошибке `[ERROR][Config]` и `Quit(2)`; иначе `GameConfig.Apply()`;
  8. `-assertProbe` → `Debug.Assert(false)` (виден только в Development-сборке, в Release вызов вырезан);
  9. `DiagnosticsRunner.Create(args)`.
- `Info/Warn/Error(area, message)` → `Debug.Log*` с префиксом `[INFO][area]`, `[WARN][area]`, `[ERROR][area]`. Этот формат разбирают CI-скрипты (см. [tooling.md](tooling.md)).
- `Verbose(area, message)` — только при `VerboseEnabled` (`-diag`, F11 или `logLevel: "verbose"`), префикс `[DEBUG]`.
- `SetVerbose(bool)`, `Quit(code, reason)` (запоминает `ExitCode`, пишет «Завершение: код N», `Application.Quit(code)`).
- `HasArg(args, name)` / `ArgValue(args, name)` — разбор аргументов без учёта регистра. Ими пользуются все пробы.
- `SecondsSinceStartup` — время от `Bootstrap`.

**Зависит от:** `BuildInfo`, `GameConfig`, `LogSinkClient`, `DiagnosticsRunner`.
**Используют:** почти весь игровой код для записи событий (`Weapon`, `Inventory`, `PlayerHealth`, `SkaterController`, `SaveGame`, `MainMenu`, `TutorialDirector`, `CastleRun`, `EndingScreen`, `KickStreak`, `PlayerSlam`…), пробы.

**Данные и события.** Строки журнала идут тремя путями: консоль/`Player.log` Unity, свой файл (`OnUnityLog` под `fileLock`), TCP-приёмник (`LogSinkClient.Forward`). Стек вызовов пишется в файл только для `Error`/`Exception`; для `LogType.Log` стек выключен (`SetStackTraceLogType`), чтобы журнал читался человеком и скриптом.

**Подводные камни.**
- `OnUnityLog` вызывается из любого потока (`logMessageReceivedThreaded`), поэтому запись в файл — под `lock`.
- Сообщение `LogSinkClient` о подключении пишется **до** подписки `OnUnityLog`, поэтому в свой файл журнала и в приёмник оно не попадает (только в `Player.log`).
- Чтобы не было рекурсии, `OnUnityLog` не пересылает в приёмник предупреждения `[WARN][LogSink]`.
- Выход по `-version` и по ошибке конфигурации делается из `BeforeSceneLoad`: первая сцена всё равно начинает грузиться, пока `Application.Quit` не отработает.

## GameConfig.cs

**Назначение.** Конфигурация компонента: плоский JSON без секретов (`targetFps`, `logLevel`, `decalPool`, `decalLimit`). Модуль **Config**, CR-001. Файл содержит два класса.

**`GameConfig`** (статический):
- константы `ExitCodeConfigError = 2`, диапазоны `MinFps..MaxFps = 15..300`, `MinDecals..MaxDecals = 1..1000`, `DefaultDecals = 60`;
- `Values` — `targetFps = 60`, `logLevel = "info"`, `decalPool = PoolKind.Bounded`, `decalLimit = 60`;
- `Current`, `DecalPoolKind`, `DecalLimit`, `SourcePath`;
- `Load(args, out error)` — путь из `-config <путь>` или `Application.streamingAssetsPath/game-config.json`. Штатного файла нет → значения по умолчанию (`SourcePath = "(по умолчанию)"`). Файл, заданный через `-config`, не найден → ошибка;
- `Apply()` — `QualitySettings.vSyncCount = 0` (иначе `targetFrameRate` игнорируется), `Application.targetFrameRate`, `logLevel: verbose` → `GameLog.SetVerbose(true)`;
- `TryParse(json, out values, out error)` — чистая функция: проверяет тип и диапазон каждого ключа, неизвестный ключ — ошибка;
- `Describe(values)` — строка для журнала.

**`FlatJson`** — разбор плоского объекта `{ "ключ": число | "строка" | true/false }`. `JsonUtility` не годится: на значение неверного типа он молча ставит 0.

**Зависит от:** `GameLog` (аргументы, журнал), `ObjectPoolFactory.TryParse` (имя пула → `PoolKind`).
**Используют:** `GameLog.Bootstrap` (загрузка), `Weapon.SetupBulletHoles` (`DecalPoolKind`, `DecalLimit`), `DiagnosticsRunner` (`targetFps` в отчёте), тесты `GameConfigTests`, `DecalLimitConfigTests`.

**Подводные камни.**
- `FlatJson.ReadString` не понимает escape-последовательности: `\"` внутри строки закончит строку. Для текущих ключей это не мешает, но вложенных объектов и экранирования формат не поддерживает.
- Проверка сделана явно, а не через `Debug.Assert`: assert вырезается из Release. `Debug.Assert` в `Apply()` — только страховка.
- Пример файла в репозитории — [`Assets/StreamingAssets/game-config.json`](../../Assets/StreamingAssets/game-config.json) (без `decalLimit`, значит 60).

## BuildInfo.cs

**Назначение.** Строка версии сборки: `BeerAndDragon 0.1.0+a13fe29[-dirty] (Release|Development|Editor)`.

**Члены.** `Info` лениво читает `Resources/build_info.json` (`TextAsset` `build_info`) в класс `Data { commit, dirty, builtAt }`; `Version` (= `Application.version`), `Commit`, `Dirty`, `BuildType`, `Full`, `Format(...)` и `Parse(json)` — чистые функции для тестов.

**Связи.** Файл `Assets/Game/BuildInfo/Resources/build_info.json` пишет редакторный `BuildInfoGenerator` (в `Editor/BuildTool.cs`, см. [editor-tools.md](editor-tools.md#buildtoolcs)) перед сборкой; в git он не хранится. Используют `GameLog` (старт, `-version`), `DiagnosticsRunner` (smoke-отчёт), `ExperimentProbes.Conditions()`.

**Подводный камень.** Нет файла или битый JSON → `commit = "unknown"`, исключения нет.

## DiagnosticsRunner.cs

**Назначение.** `MonoBehaviour` на объекте `[Diagnostics]` (`DontDestroyOnLoad`), создаётся из `GameLog.Bootstrap` через `Create(args)`.

**Что делает.**
- `OnSceneLoaded` пишет «Загружена сцена …, t=…» и запоминает время первой сцены;
- `CountLogs` считает ошибки (`Error`, `Exception`, `Assert`) и предупреждения;
- `Update`: F11 (`toggleKey`) переключает `GameLog.SetVerbose`; считает кадры и мин. FPS (первые 10 кадров не учитываются); в verbose каждые 600 кадров пишет FPS и память;
- **smoke-режим** `-ciSmoke [сек]` (по умолчанию 5 с): через N секунд после первой сцены `FinishSmoke()` пишет JSON-отчёт в `-diagReport <путь>` (`version`, `build`, `commit`, `targetFps`, `firstSceneLoadedSeconds`, `framesRendered`, `avgFps`, `minFps`, `errors`, `warnings`), строку `SMOKE OK|FAIL` и выходит с кодом 0 (ошибок нет) или 1.

**Связи.** Использует `GameLog`, `BuildInfo`, `GameConfig.Current`. Smoke-отчёт проверяют `ci/check_component.py` (workflow `pz01.yml`), задание `smoke` в `release.yml` (пороги времени загрузки и числа ошибок) и режим `diagnostics` в `pz-checks.yml` (см. [tooling.md](tooling.md)).

**Подводный камень.** F11 читается через старый `Input.GetKeyDown`, мимо `KeyBindings`: переназначить нельзя.

## LogSinkClient.cs

**Назначение.** Передающая сторона журналирования в отдельный процесс (МДК.01.04 ПЗ-3): `-logSink 127.0.0.1:порт`. Принимающая сторона — [`tools/pz03/log_sink.py`](../../tools/pz03/log_sink.py), контракт — [`docs/pz03/protocol.md`](../pz03/protocol.md).

**Протокол.** Кадр = 4 байта длины (big-endian) + тело UTF-8. Тело длиннее `MaxFrame = 64 КиБ` обрезается по границе символа с пометкой `…` (`Encode`). `SendTimeoutMs = 500`, `NoDelay = true`.

**Члены.** `ConnectIfRequested(args)`, `Forward(line)` (из любого потока, под `gate`), `Close()` (FIN через `Shutdown(Send)`, затем `Dispose`), `Encode(line)`, `TryParseEndpoint(value)`, свойства `Connected`, `FramesSent`, `LastError`.

**Поведение при сбоях.** Нет приёмника → `[WARN][LogSink]`, игра продолжается, журнал только в файл. Разрыв или таймаут записи → `Drop()`: сокет закрыт, одно предупреждение, **повтора нет** (повтор мог бы задвоить или разорвать кадр).

**Используют:** `GameLog` (подключение, пересылка, закрытие); `ShotTableTests` проверяют `Encode` и разбор адреса.

## ProbeReport.cs

**Назначение.** CSV-отчёт серии замеров (`-decalProbe`, `-cpuProbe`, `-ioProbe`, `-raceProbe`). Реализует `IDisposable`.

**Как устроен.**
- `Open(path, header, out error, wrap = null)` — проверяет путь и каталог, создаёт `<путь>.tmp` (`FileMode.Create`), пишет заголовок. При любой ошибке возвращает `null`, ресурс освобождается в `finally` (находка A1, CA2000).
- `Append(params object[] cells)` — строка; число ячеек должно совпасть с заголовком; лимит `MaxRows = 100000`.
- `Commit()` — `Flush` + `file.Flush(true)` (сброс на носитель), закрытие, затем `File.Replace`/`File.Move` во итоговое имя. **Частичный отчёт под итоговым именем не появляется никогда.**
- `Abort(reason)` — закрыть и удалить `.tmp`, прежний итоговый файл не трогается; всегда `false`.
- `Dispose()` без `Commit` = `Abort("ранний выход")`.
- `Format(value)` — числа в инвариантной культуре (точка, а не запятая русской Windows); `Escape` — кавычки CSV.

**Используют:** `ProbeRunner`; тесты `ProbeReportTests` (через параметр `wrap` подставляют поток с внесёнными отказами).

## ProbeRunner.cs

Файл содержит два класса.

**`ProbeOptions`** — общие аргументы серий: `-probeRepeat R` (≥1), `-probeWarmup W`, `-probeOut файл.csv`, `-probeDelay с`, `-probeHold с`, `-probeQuit`, `-probeTimeLimit с`. Коды выхода: `0` успех, `ExitReportError = 3`, `ExitTimeLimit = 4`. Хелперы `Int(...)`, `Float(...)` в инвариантной культуре.

**`ProbeRunner`** — `MonoBehaviour` на объекте `[Probe] <имя>` (`DontDestroyOnLoad`). `Begin(name, header, measure, options)` запускает корутину `Series()`:

1. пауза `Delay`;
2. `ProbeReport.Open` (если задан `-probeOut`); ошибка → выход с кодом 3;
3. `Warmup` прогревочных замеров (`measure(-1 - w)`, в отчёт не идут), по одному за кадр;
4. `Repeat` замеров: `measure(rep)` → строка в журнал `[INFO][Probe] имя #rep: col=val …` и в отчёт; превышен `TimeLimit` → `Dispose` отчёта, выход с кодом 4;
5. `Commit`, пауза `Hold`, `Finish(0)`.

`Finish` вызывает `GameLog.Quit` только при `-probeQuit`. `OnDestroy` освобождает отчёт (выход из игры посреди серии).

**Используют:** `BulletHoleProbe.RunIfRequested`, `ExperimentProbes.RunIfRequested`.

**Подводный камень.** Исключение внутри `measure` (например, `IOException` из `IoProbe.Read`) обрывает корутину: отчёт не публикуется (`OnDestroy` его не вызовет до выхода), а `Finish` не вызывается — с `-probeQuit` игра **не выйдет сама**.

## ExperimentProbes.cs

**Назначение.** Пробы ПЗ-4 в собранной игре (модуль **Lab**). Точка входа — `Init()` с `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`.

**`Init`.** Если задан `-scene имя` или `-decalProbe` (тогда сцена `SampleScene`) и активная сцена другая — `SceneManager.LoadScene`. Причина в комментарии: с появлением главного меню первой грузится `MainMenu`, где нет оружия, и `-decalProbe` не выполнялся. Затем `RunIfRequested(args)` и запись условий (`Conditions()`: CPU, число потоков, `ShotTableJobs.Workers`, ОС, Unity, сборка).

**Режимы `RunIfRequested`** (срабатывает первый найденный):

| Аргумент | Что меряется | Столбцы CSV |
|---|---|---|
| `-cpuProbe S [-threads p] [-parts n]` | таблица кучности: `p = 0` — `ShotTable.Sequential`, `p ≥ 1` — `ShotTableJobs.Parallel` | `rep, variant, p, parts, shots, timeMs, checksum` |
| `-raceProbe S -threads p -raceVariant racy\|lock\|interlocked\|local [-raceWindow n]` | `ShotTableRace.Run`, выполнение инварианта | `rep, variant, p, shots, window, timeMs, expected, actual, invariant` |
| `-ioPrepare каталог [-ioFiles n] [-ioSizeKiB k]` | создать набор файлов (`IoProbe.Prepare`) и выйти при `-probeQuit` | — |
| `-ioProbe каталог -ioConcurrency k -ioCache warm\|cold` | `IoProbe.Read`; для `warm` набор один раз читается до серии | `rep, cache, k, files, bytes, timeMs, mibPerSec, checksum` |

Константы опыта: `ConeDeg = 6°`, `TargetRadius = 0.5 м`, дистанции `ShotTable.DefaultDistances()` (1…32 м).

**Связи.** `GameLog`, `ProbeRunner`, `ProbeOptions`, `IoProbe`, `ShotTable`, `ShotTableJobs`, `ShotTableRace`, `BuildInfo`. Серии запускает [`tools/pz04/series.py`](../../tools/pz04/series.py), результаты — в `docs/pz04/`.

**Подводный камень.** Неверный `-raceVariant` пишет ошибку и возвращает `true` — серия не начинается, и `-probeQuit` не срабатывает.

## IoProbe.cs

**Назначение.** I/O-bound эксперимент: чтение набора файлов последовательно (`k = 1`, в вызывающем потоке) или `k` потоками, которые забирают номер следующего файла из общего счётчика (`Interlocked.Increment`).

**Члены.** `Prepare(dir, files, sizeKiB)` — файлы `io_NNNN.bin` с детерминированным содержимым (xorshift); `Read(dir, files, concurrency, cold)` → `Result { Files, Bytes, Checksum, TimeMs, MiBps }`; `ColdSupported` (только Windows).

**Режимы кэша.** `warm` — обычный `FileStream` (`SequentialScan`); `cold` — `CreateFileW` с `FILE_FLAG_NO_BUFFERING` и буфером `VirtualAlloc`, выровненным по странице: кэш ОС не используется, права администратора не нужны. Контрольная сумма — по одному байту на 64, чтобы опыт не стал вычислительным.

**Подводные камни.** P/Invoke в `kernel32.dll`: на не-Windows `cold` бросает `PlatformNotSupportedException`. Первая ошибка чтения сохраняется в `failure` (`CompareExchange`), остальные потоки останавливаются, затем бросается `IOException` (см. подводный камень `ProbeRunner`).
