# Инструменты вне Unity: `ci/`, `tools/`, `.github/workflows`

[← К оглавлению](README.md)

Кратко: что проверяет каждый инструмент и как он связан с кодом игры. Подробности конвейера — в [docs/CI.md](../CI.md), протоколы экспериментов — в `docs/pz03`, `docs/pz04`, `docs/mdk0302`.

## Конвейер CI

```mermaid
graph TD
  PR["pr.yml (PR в main/release, push не в main)"] --> C["_checks.yml"]
  PR --> T["_unity-tests.yml"]
  Main["main.yml (push в main)"] --> C
  Main --> T
  Main --> B["_unity-build.yml"]
  Rel["release.yml (тег vX.Y.Z)"] --> C
  Rel --> T
  Rel --> B
  Rel --> Smoke["smoke: -ciSmoke 10 -diagReport"]
  Rel --> SBOM["ci/sbom.py"]
  PZ1["pz01.yml (тег 0104-pz01-*, PR)"] --> C
  PZ1 --> B
  PZ1 --> Comp["ci/check_component.py"]
  PZC["pz-checks.yml (вручную)"] --> T
  PZC --> B
  PZC --> Diag["-diag -ciSmoke"]
  Night["nightly.yml (cron 01:30 UTC)"] --> T
  Night --> Roslyn["анализ Roslyn (SARIF)"]
  C --> R1["ci/check_repo.py"]
  C --> R2["ci/lint_cs.py"]
  C --> R3["tools/mdk0302/analyze.py"]
  C --> R4["ci/apply_mutation.py --check-all"]
  C --> R5["ci/check_module_map.py"]
  C --> R6["gitleaks"]
  T --> U1["game-ci/unity-test-runner@v4 (EditMode)"]
  T --> U2["ci/check_test_results.py --min-total 50"]
  B --> U3["game-ci/unity-builder@v4 → BuildTool"]
```

### Workflow-файлы

| Файл | Когда | Что делает |
|---|---|---|
| `_checks.yml` | вызывается другими | быстрые проверки без Unity: `check_repo`, `lint_cs`, Roslyn-анализ участка, проверка, что все мутанты применимы, сверка карты модулей, gitleaks (с полной историей) |
| `_unity-tests.yml` | вызывается | EditMode-тесты через GameCI; без секрета `UNITY_LICENSE` — предупреждение и пропуск (или ошибка при `require-license`); вход `mutation` — засеять дефект перед прогоном; кэш LFS и `Library`; итог проверяет `check_test_results.py` |
| `_unity-build.yml` | вызывается | сборка GameCI (Windows/Linux), версия из git-тегов или `ProjectSettings`; короткий SHA коммита попадает в игру (`BuildInfo`, `-version`); артефакт |
| `pr.yml` | PR и push в ветки | `_checks` + `_unity-tests` |
| `main.yml` | push в `main` | `_checks` + тесты + сборка Windows |
| `release.yml` | тег `v*.*.*` | Release Gate: проверки и секреты по всей истории, тесты, сборка → zip + SHA-256, «установка» в чистую папку, smoke-запуск на Windows-раннере с порогами (`MAX_STARTUP_SECONDS`, `MAX_ERRORS = 0`), SBOM, публикация релиза |
| `pz01.yml` | тег `0104-pz01-*`, PR | сборка и `check_component.py` (ПЗ-1) |
| `pz-checks.yml` | вручную | `mutation` (базовый прогон + прогон на каждый мутант → mutation score) или `diagnostics` (сборка и запуск `-batchmode -nographics -diag -ciSmoke N`) |
| `nightly.yml` | раз в сутки | расширенный контур Quality Gate: Roslyn со всеми правилами (SARIF), мутанты; слияние не блокирует |

### Связь с кодом игры

- **Аргументы командной строки** игры (`-version`, `-config`, `-ciSmoke`, `-diag`, `-diagReport`, `-decalProbe`, `-probe*`, `-logSink`) — контракт между CI/скриптами и классами `DiagnosticsRunner`, `GameConfig`, `ExperimentProbes`, `ProbeRunner`, `LogSinkClient` ([diagnostics.md](diagnostics.md)).
- **Коды завершения**: 0 — успех, 1 — smoke нашёл ошибки, 2 — ошибка конфигурации, 3 — ошибка отчёта пробы, 4 — превышен лимит времени пробы ([diagnostics.md](diagnostics.md)); на них смотрят `check_component.py` и `release.yml`.
- **Формат журнала** `[LEVEL][area] msg` — по нему `check_component.py` ищет `[ERROR][Config]`.
- **`BuildTool.BuildDevelopment/BuildRelease/BuildAll`** и **`BuildInfoGenerator`** ([editor-tools.md](editor-tools.md#buildtoolcs)) — точки входа сборки; при сборке в контейнере GameCI SHA берётся из `GITHUB_SHA`.

## `ci/` — скрипты проверок (Python 3, без Unity)

| Скрипт | Что проверяет | Связь с кодом |
|---|---|---|
| `check_repo.py` | только файлы из `git ls-files`: нет `.meta` / `.meta`-сироты, дубли GUID, мусор Unity в git (`Library/`, `Temp/`, `*.csproj`), файлы > 50 МБ вне LFS, битый `Packages/manifest.json`, сцены Build Settings на месте; предупреждения — автосохранения `Assets/_Recovery` и т. п. | целостность ссылок сцен и префабов |
| `lint_cs.py` | **E001** `UnityEditor` в рантайм-коде без `#if UNITY_EDITOR`, **E002** не UTF-8, **E003** несбалансированный `#if`; предупреждения **W101** имя класса ≠ имя файла, **W102** `FindObjectOfType`, **W103** `Find`/`GetComponent` в `Update`, **W104** пустой `Update` и др. | весь `Assets/Game/Scripts` |
| `check_module_map.py` | фактические зависимости модулей (имя типа модуля B встречается в файлах модуля A, без комментариев и строк) против `docs/architecture/modules.json`; печатает расхождения и циклы; `--actual` — только вывести факт | карта модулей ([module-map.md](../architecture/module-map.md)) |
| `check_test_results.py` | XML NUnit 3: общий результат `Passed`, нет `NotRunnable`-наборов, не меньше `--min-total` тестов (прогон только из явно пропущенных тестов — не провал) | [tests.md](tests.md) |
| `apply_mutation.py` | засеянные дефекты из `mutations.json`: `--list` (для матрицы CI), `<id>` (меняет код на месте!), `--check`/`--check-all` (строка для замены ещё есть в коде) | 20 мутантов: `AmmoMagazine` (13), `Weapon` (2), `BoundedPool` (2), `LinkedPool`, `Inventory`, `PlayerHealth`, `GrindRail`, `ProbeReport` |
| `check_component.py` | ПЗ-1: запуск сборки — `-version` (строка `BeerAndDragon X.Y.Z+<commit>`), допустимый конфиг (smoke, 0 ошибок, `targetFps` из конфига), неверный конфиг (код 2 и `[ERROR][Config]`) | `BuildInfo`, `GameConfig`, `DiagnosticsRunner` |
| `sbom.py` | состав поставки CycloneDX 1.5: версия Unity, пакеты из `packages-lock.json`, ассет-паки из `Assets/Game/Assets` и `Assets/Game/Animation` с поиском лицензий; `sbom.md`; `--fail-on-unknown-license` | сторонние ассеты |
| `pz01/*.json` | конфиги для проверки: `test-config.json` (30 FPS, `verbose`), `bad-config.json` (`targetFps: "sixty"`) | `GameConfig` |
| `pz02/*.json`, `results_table.py` | конфиги пула (`bounded`, `linked`, неверный `magic`); таблица «случай контракта × реализация» из XML тестов | `ObjectPoolFactory`, `ObjectPoolContractTests` |

## `tools/` — вспомогательные инструменты

### Практики и диагностика

| Путь | Назначение |
|---|---|
| `tools/pz01/build.ps1`, `run.ps1` | сборка Development/Release через Unity из PowerShell; запуск сборки без окна с выводом журнала и кода (`-version`, `-ciSmoke`, `-config`) |
| `tools/pz01/AsmInspect/` | консольная .NET-утилита (`Program.cs`, `System.Reflection.Metadata`) — состав результата сборки для ПЗ-1, аналог `dumpbin`/`ildasm`: PE-заголовок, ссылка на `.pdb`, нативные импорты, ссылки управляемых сборок, P/Invoke, число типов и методов |
| `tools/pz02/render_map.py` | `modules.json` → `module-map.md` (таблица + Mermaid) и `module-map.png` |
| `tools/pz02/docgen.py`, `PoolDoc/` | справочник API модуля ObjectPool из XML-документации компилятора → `docs/modules/object-pool-api.md` |
| `tools/pz03/log_sink.py` | **приёмник журнала** для `-logSink`: кадр = 4 байта длины (big-endian) + UTF-8; EOF между кадрами — код 0, обрыв в кадре — 2, длина больше предела — 3 (до выделения памяти). Контракт — `docs/pz03/protocol.md` | 
| `tools/pz03/observe.py`, `observe_linux.sh`, `procsnap.py` | наблюдение процесса игры в трёх состояниях (до серии, во время, после): потоки, память, дескрипторы (WinAPI через `ctypes`, без прав администратора) |
| `tools/pz03/pipe_eof_demo.py`, `ptrace_trace.py` | демонстрация EOF анонимного канала; минимальный трассировщик системных вызовов на ptrace (замена strace, Linux) |
| `tools/pz04/series.py`, `configs/` | серии замеров по протоколу (`cpu`, `io-cold`, `io-warm`, `race-cost`, `race-freq`, `decal-base`, `decal-alt`): прогрев, чередование вариантов по кругам, `raw.csv`, медиана и размах; конфиги `decal-{bounded,linked}-{60,250,1000}.json` |
| `tools/mdk0302/run_tests.py` | EditMode-тесты из командной строки: обычный, `--coverage` (HTML), `--seed` (мутанты по одному, откат `git checkout` — только на чистой копии и с закрытым Unity) |
| `tools/mdk0302/analyze.py`, `analysis/` | Roslyn-анализаторы участка «Оружие и попадания» (быстрый контур — без Unity; `--unity` — весь рантайм с DLL Unity) |
| `tools/mdk0302/ci_fast_local.py` | локально повторяет задание `_checks.yml` (без gitleaks) |
| `tools/mdk0302/fault_runs.py` | внесение отказов в собранную игру (нет каталога отчёта, отчёт только для чтения, `-probeTimeLimit`) и наблюдение реакций по FR-DIAG-05 |
| `tools/mdk0302/halstead.py` | метрики Холстеда и цикломатическая сложность метода C# |
| `tools/reports/*.py` | генерация отчётов практик `.docx` (`docx_writer.py` — без сторонних пакетов, `common.py`) |
| `tools/codemap/` | локальное веб-приложение (Node.js 18+, `server.js`, `scanner.js`): живой граф классов, файлов, сцен и префабов; подсветка замечаний `lint_cs.py`; запуск — `codemap.cmd` или `node tools/codemap/server.js --open` |

### Генераторы ассетов

Код игры грузит из `Resources` то, что готовят эти скрипты (пути указаны в шапках C#-файлов):

| Папка | Что генерирует | Кто использует в игре |
|---|---|---|
| `tools/sprites/` (20 скриптов) | `hud_wheel.py` (колесо, рамка оружия), `key_glyphs.py` (картинки клавиш), `level_ui.py`, `lvl3_ui.py` (темы уровней), `loading_sprites.py`, `low_health_sign.py`, `ending_pictures.py`, `game_icon.py`, `boss_sprites.py`, `lvl3_boss_fx.py`, `lvl2_sprites.py`, `tutorial_sergeant*.py`, текстуры Lvl3 и офиса | `ItemWheel`, `WeaponFrame`, `KeyText`, `LevelUiTheme`, `LoadingScreen`, `LowHealthSign`, `EndingScreen`, `GameIconTool`, бои и уровни |
| `tools/ui/death_assets.py` | картинки и шейдеры экрана смерти (`Resources/UI/Death`) | `DeathScreen` |
| `tools/audio/` (9 скриптов) | синтез звуков и музыки: АК-47, мост, замок, финал, вступление, удар с неба, курение, бой на башне, музыка обучения | `Weapon`, `PlayerSlam`, `EndingScreen`, `LevelMusic`, бои |
| `tools/blender/` (17 скриптов) | модели для Blender → FBX: скелеты (`skeleton_*.py`), АК-47, РПГ-7, Вендиго/вертолёт/Джавелин (`lvl3_boss_models.py`), принцесса, повреждения шлема, голова рыцаря, батарея, бумбокс | `SkeletonCreepBuilder`, `Level3*`, `PlayerPortrait` |

Папка `tools/models/` пуста.
