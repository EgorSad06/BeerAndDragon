# BeerAndDragon

[![PR checks](https://github.com/EgorSad06/BeerAndDragon/actions/workflows/pr.yml/badge.svg)](https://github.com/EgorSad06/BeerAndDragon/actions/workflows/pr.yml)
[![Main pipeline](https://github.com/EgorSad06/BeerAndDragon/actions/workflows/main.yml/badge.svg)](https://github.com/EgorSad06/BeerAndDragon/actions/workflows/main.yml)
[![Release Gate](https://github.com/EgorSad06/BeerAndDragon/actions/workflows/release.yml/badge.svg)](https://github.com/EgorSad06/BeerAndDragon/actions/workflows/release.yml)
![Unity](https://img.shields.io/badge/Unity-6000.3.0f1-black?logo=unity)

Шутер от первого лица в духе ULTRAKILL со средневековым сеттингом и юмором: рыцарь с дробовиком и мечом,
лечится сигаретами, ускоряется энергетиком и катается на скейте с трюками. Unity 6 (6000.3.0f1), URP.

## Где что лежит — навигатор по учебным требованиям

### Требования, MVP, правила, окружение
| Требование курса | Документ | Что внутри |
|---|---|---|
| Спецификация требований 0.1 (назначение, пользователи, сценарий, ошибки, FR/NFR с ID и критериями «условия → действие → результат») | [docs/requirements.md](docs/requirements.md) | разделы 1–6; ошибки `ERR-*`, функциональные `FR-*`, нефункциональные `NFR-*`; раздел 7 — трассировка «требование → тест» |
| Зафиксированный MVP (обязательное / резерв) | [docs/mvp.md](docs/mvp.md) | таблицы «Обязательно» и «Резерв», критерий готовности MVP |
| Правила репозитория: защищённая ветка, PR, автопроверки, независимое review | [docs/repo-rules.md](docs/repo-rules.md) | разделы 1, 2, 5 |
| Definition of Done | [docs/repo-rules.md#3](docs/repo-rules.md#3-definition-of-done-dod) + чек-лист в [шаблоне PR](.github/pull_request_template.md) | |
| Пример применения правил | [docs/repo-rules.md#4](docs/repo-rules.md#4-пример-применения-правил) | реальный PR `debag → main`: проверки нашли 107 битых `.meta`, исправлено до слияния |
| Исходное состояние: данные, конфигурация, ресурсы, безопасность | [docs/environment.md](docs/environment.md) | разделы 1–6 |
| Системное программирование: два направления, первый модуль, контракт | [docs/system-programming.md](docs/system-programming.md) | направления A (память) и B (параллелизм), модуль SP-1, контракт C1–C13 |
| Реализация первого модуля | [Assets/Game/Scripts/Core/BoundedPool.cs](Assets/Game/Scripts/Core/BoundedPool.cs) | пул объектов без аллокаций |
| Тесты первого модуля | [Assets/Game/Tests/Editor/BoundedPoolTests.cs](Assets/Game/Tests/Editor/BoundedPoolTests.cs) | 10 тестов, по одному на пункт контракта |

### МДК.01.04, ПЗ-1: инструментальный контур и минимальный компонент
| Результат | Где |
|---|---|
| ADR-001 — язык, технологии, модель исполнения | [docs/adr/ADR-001-stack.md](docs/adr/ADR-001-stack.md) |
| Декларация инструментального контура (7 позиций) | [docs/toolchain.md](docs/toolchain.md) |
| Инструкция: сборка и запуск из чистого окружения | [docs/RUN.md](docs/RUN.md) |
| Минимальный компонент: конфигурация, версия, диагностика | [GameConfig.cs](Assets/Game/Scripts/Diagnostics/GameConfig.cs), [BuildInfo.cs](Assets/Game/Scripts/Diagnostics/BuildInfo.cs), [GameLog.cs](Assets/Game/Scripts/Diagnostics/GameLog.cs), конфиг [game-config.json](Assets/StreamingAssets/game-config.json) |
| Сборка в режимах Development / Release | [BuildTool.cs](Assets/Game/Scripts/Editor/BuildTool.cs), [tools/pz01/build.ps1](tools/pz01/build.ps1) |
| Автоматическая проверка компонента | [ci/check_component.py](ci/check_component.py), [.github/workflows/pz01.yml](.github/workflows/pz01.yml) |
| Протокол воспроизведения | [docs/pz01/protocol.md](docs/pz01/protocol.md) |

### МДК.01.04, ПЗ-2: модульная архитектура и контракт модуля
| Результат | Где |
|---|---|
| Модуль и контракт (ответственность, вход, результат, ошибки, владение, побочные эффекты) | [docs/modules/object-pool.md](docs/modules/object-pool.md), код [Assets/Game/Scripts/Core/](Assets/Game/Scripts/Core/) |
| Документация API (XML-комментарии C#) | [docs/modules/object-pool-api.md](docs/modules/object-pool-api.md), проверка `dotnet build tools/pz02/PoolDoc` |
| Потребитель и точка сборки | [BulletHoles.cs](Assets/Game/Scripts/GunScript/BulletHoles.cs), `Weapon.SetupBulletHoles`, параметр `decalPool` |
| Две реализации и подмена | `BoundedPool` / `LinkedPool`, тесты [ObjectPoolContractTests](Assets/Game/Tests/Editor/ObjectPoolContractTests.cs), [BulletHolesTests](Assets/Game/Tests/Editor/BulletHolesTests.cs) |
| Модульная карта | [docs/architecture/module-map.md](docs/architecture/module-map.md), проверка `python ci/check_module_map.py` |
| Профиль сложности, модуль-кандидат, ADR | [docs/complexity-profile.md](docs/complexity-profile.md), [ADR-002](docs/adr/ADR-002-decal-pool.md) |
| Проверка модуля по инструкции | [docs/pz02/CHECK.md](docs/pz02/CHECK.md), протокол [docs/pz02/protocol.md](docs/pz02/protocol.md) |

### МДК.03.02, ПЗ-1: требования и регламент (участок «Оружие и попадания»)
| Результат | Где |
|---|---|
| Устав проекта | [docs/charter.md](docs/charter.md) |
| Обследование: вопросы и протокол | [docs/mdk0302/survey.md](docs/mdk0302/survey.md) |
| Спецификация 1.0, требования участка (Дано — Когда — Тогда) | [docs/requirements.md](docs/requirements.md), раздел 5.2 |
| Место участка в сценарии и MVP | [docs/mvp.md](docs/mvp.md) |
| Исходное состояние и ограничения безопасности | [docs/mdk0302/initial-state-security.md](docs/mdk0302/initial-state-security.md) |
| Регламент и DoD | [docs/repo-rules.md](docs/repo-rules.md) |
| Проверка однозначности, оппонирование, baseline | [docs/mdk0302/ambiguity-check.md](docs/mdk0302/ambiguity-check.md), [docs/mdk0302/opposition.md](docs/mdk0302/opposition.md) |

### МДК.03.02, ПЗ-2: система проверок (магазин и запас дробовика)
| Результат | Где |
|---|---|
| Объект: правила магазина, перезарядки, подбора коробок | [AmmoMagazine.cs](Assets/Game/Scripts/GunScript/AmmoMagazine.cs) (выделен из `Weapon`) |
| Правила, тест-дизайн (4 техники), данные, заглушка времени, ручные проверки | [docs/mdk0302/test-plan.md](docs/mdk0302/test-plan.md) |
| Автотесты T01–T39 | [AmmoMagazineTests.cs](Assets/Game/Tests/Editor/AmmoMagazineTests.cs) |
| Запуск: локально, с покрытием, засев | `python tools/mdk0302/run_tests.py [--coverage] [--seed id,...]` |
| Покрытие (до / после дополнения набора) | [docs/mdk0302/coverage/](docs/mdk0302/coverage/) |
| Протокол засева дефектов | [docs/mdk0302/seeding-protocol.md](docs/mdk0302/seeding-protocol.md), дефекты `ammo-*` в [ci/mutations.json](ci/mutations.json) |
| Реестр рисков | [docs/mdk0302/risks.md](docs/mdk0302/risks.md) |

### CI (Minimal CI)
| Уровень | Файл | Когда запускается |
|---|---|---|
| Repository / PR checks | [.github/workflows/pr.yml](.github/workflows/pr.yml) → [_checks.yml](.github/workflows/_checks.yml) + [_unity-tests.yml](.github/workflows/_unity-tests.yml) | каждый PR и push в рабочие ветки |
| Main pipeline (сборка + тесты + артефакт) | [.github/workflows/main.yml](.github/workflows/main.yml) → [_unity-build.yml](.github/workflows/_unity-build.yml) | push в `main` |
| Проверки ПЗ (мутации, диагностика) | [.github/workflows/pz-checks.yml](.github/workflows/pz-checks.yml) | вручную: Actions → *PZ checks* |
| ПЗ-1: проверка компонента (версия, конфигурация, коды завершения) | [.github/workflows/pz01.yml](.github/workflows/pz01.yml) | тег `0104-pz01-*`, PR компонента, вручную |
| Release Gate | [.github/workflows/release.yml](.github/workflows/release.yml) | тег `vX.Y.Z` |
| Скрипты проверок (Python, без Unity) | [ci/](ci/) — `check_repo.py`, `lint_cs.py`, `apply_mutation.py`, `mutations.json`, `sbom.py` | локально и в CI |
| Описание CI и соответствие требованиям | [docs/CI.md](docs/CI.md) | |

### Код игры
```
Assets/Game/
├── Scenes/SampleScene.unity      единственный уровень (MVP)
├── Scripts/
│   ├── MainKnight/               передвижение, камера, бег по стенам           FR-MOV
│   ├── GunScript/                дробовик, меч, переключение, мишени           FR-WPN
│   ├── Player/                   здоровье, эффекты, зоны урона, анимация рыцаря FR-HP
│   ├── Items/                    инвентарь, предметы, подбор, использование    FR-INV
│   ├── Skate/                    скейт, трюки, грайнд, звуки                   FR-SK (резерв)
│   ├── UI/                       HUD: здоровье, патроны, сумка-инвентарь
│   ├── Diagnostics/              журнал, headless-прогон для CI                FR-DIAG
│   ├── Core/                     системные модули: пул объектов                SP-1
│   ├── Enemies/                  скелеты: ИИ, смерть, лук, тактика             FR-ENM
│   └── Editor/                   инструменты редактора (меню Tools → BeerAndDragon)
├── Tests/Editor/                 EditMode-тесты (127)
└── Assets/                       сторонние паки и сгенерированные ассеты (Git LFS)
tools/codemap/                    CodeMap — живая карта кода в браузере (codemap.cmd)
```

Как добавить новый тип врага — [docs/enemies/how-to-add-enemy.md](docs/enemies/how-to-add-enemy.md).

## Быстрый старт
Подробно — [docs/environment.md](docs/environment.md).
```bash
git lfs install
git clone https://github.com/EgorSad06/BeerAndDragon.git
python ci/check_repo.py
```
Unity Hub → *Add project from disk* → открыть `Assets/Game/Scenes/SampleScene.unity` → Play.

## Управление
| Клавиша | Действие |
|---|---|
| `WASD`, `Space`, `LeftShift`, `LeftControl` | ходьба, прыжок, скольжение, присед |
| `ЛКМ`, `R` | выстрел / удар, перезарядка |
| `1`–`9`, `Tab` | хотбар, сумка (перетаскивание предметов) |
| `E` | сесть на скейт / грайнд; на скейте: `Space` олли, `ЛКМ` флип, `ПКМ` грэб, `LeftControl` мануал |
| `V` | 1-е / 3-е лицо |
| `F11` | подробный журнал (FPS, память) |
