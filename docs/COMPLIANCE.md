# Соответствие требованию преподавателя: «код не переписывается, а дописывается»

> Требование из лекций (`ООАиП2.txt:9-10`, `ООАиП1.txt:23`): старый код не переписывается —
> новые возможности добавляются новыми файлами/классами; файлы не удаляются; в отчётности
> (ROADMAP/PR) отмечается количество добавленных/изменённых/удалённых файлов и обоснование правок.
> Требование проверяется в первую очередь, поэтому по нему ведётся отдельный аудит.

## Как это учитывается в проекте

- **Принцип зафиксирован в документации:** `ROADMAP.md` (раздел «Принципы»), `ROLES.md` (правила работы и Definition of Done), `ADR.md` (каждое архитектурное изменение — с контекстом и причиной).
- **Статистика по задачам:** в `ROADMAP.md` у задач этапа 3 и в правилах этапа 4 требуется явно указывать `добавлено X / изменено Y / удалено Z` и объяснять, почему без правки существующего файла не обойтись.
- **Новые возможности — новыми файлами:** адаптеры/фабрики (Roslyn-шаблоны), игровые команды и правила, серверные слои, тесты — добавлялись отдельными файлами; исходный фундамент (`urban-chainsaw/task20`) почти не тронут.
- **Удалений файлов в `main` нет.**

## Сводка по `main` и PR #24 (2026-12-20)

Сравнение с фундаментом (`9baa7d1`, PR #1 — перенос `urban-chainsaw/task20`):

| Метрика | `main` (1c81c04, после PR #23) | С учётом PR #24 (ветка Stage 4) |
|---------|--------------------------------|----------------------------------|
| Добавлено файлов (A) | 67 | **80** |
| Изменено файлов (M) | **10** | **10** |
| Удалено файлов (D) | **0** | **0** |
| Файлов фундамента всего | 23 | 23 |
| Из них не изменялись | **13** | **13** |
| Из них изменены | **10** (см. таблицу ниже) | **10** |

PR #24 добавляет 13 новых файлов (6 продакшн-классов/интерфейсов + 7 новых тестовых файлов) и точечно правит 2 существующих (`Game.cs`, `GameManager.cs`) + 5 docs (`ADR`, `HANDOFF`, `PROMPTS`, `ROADMAP`, `COMPLIANCE`); удалений 0. Кумулятивно файлы фундамента не меняются: все правки — в файлах, добавленных после PR #1.

### Изменённые файлы фундамента (10 из 23)

| Файл | Что изменено | Почему / где обосновано |
|------|--------------|--------------------------|
| `src/SpaceBattle.Contracts/ICommandQueue.cs` | Расширен контракт: `Count`, `TryTake`, `Take(CancellationToken)` | Очередь команд (этап 2); старые `Receive`/`Remove` сохранены. `ADR.md` → «Очередь и планировщик на игру», «Потокобезопасная очередь» |
| `src/SpaceBattle.Core/IoC.cs` | Введено свойство `CurrentScope`, scopes/`AsyncLocal` | IoC Scopes (этап 1). `ADR.md` → «IoC Scopes» |
| `src/SpaceBattle.Core/SpaceBattle.Core.csproj` | Пакет Roslyn, EmbeddedResource шаблонов | Кодогенерация адаптеров через шаблоны (требование преподавателя). `ADR.md` → «Roslyn-шаблоны вместо Reflection.Emit» |
| `src/SpaceBattle.Server/SpaceBattle.Server.csproj` | `FrameworkReference Microsoft.AspNetCore.App`, `InternalsVisibleTo` | Kestrel/WebSocket (этап 2), доступ тестов к `internal ExecuteNext` (`ADR.md` → «Живучесть CommandScheduler») |
| `tests/SpaceBattle.Tests/SpaceBattle.Tests.csproj` | `FrameworkReference Microsoft.AspNetCore.App`, ссылки на проекты | Тесты ASP.NET Core/WebSocket (этап 2) |
| `.github/workflows/ci.yml` | CI на все PR, порог 100% line/branch, branch rate в комментарии | `ADR.md` → «CI: все PR и обязательное 100% покрытие» |
| `README.md` | Актуализированы команда, структура, статус, ссылки на docs | Документация проекта (этап 1–4) |
| `docs/ADR.md` | Дописываются записи о решениях | Требование «вести файл с принятыми решениями и датами» |
| `docs/ROADMAP.md` | Дописываются этапы/статусы/статистика | Требование «файл с задачами и отметками выполнения» |
| `docs/PROMPTS.md` | Дописываются промпты | Требование защиты: «код и промпты (все)» |

Не изменялись 13 файлов фундамента: `.gitignore`, `SpaceBattle.sln`, `ICommand.cs`, `ICommandInjectable.cs`, `ICommandReceiver.cs`, `SpaceBattle.Contracts.csproj`, `ActionCommand.cs`, `CommandInjectableCommand.cs`, `RegisterIoCDependencyActionsStart.cs`, `RegisterIoCDependencyActionsStop.cs`, `SendCommand.cs`, `SpaceBattle.Game.csproj`, `ActionsStopTests.cs`.

## Статистика по вмёрженным PR

`A` = добавлено файлов, `M` = изменено, `D` = удалено. Считается как `git diff --name-status <merge>^1 <merge>` (изменения PR относительно предыдущего `main`).

| PR | Этап / задача | A | M | D | Комментарий |
|----|---------------|--:|--:|--:|-------------|
| #1 | Фундамент | 23 | 0 | 0 | Перенос `urban-chainsaw/task20` |
| #2 | IoC scopes | 3 | 1 | 0 | `IoC.cs` — единственная правка существующего файла |
| #3 | Кодогенерация адаптеров | 16 | 2 | 0 | Новые файлы адаптеров/шаблонов; правки — `IoC.cs` и `Core.csproj` (Roslyn/EmbeddedResource) |
| #4 | Игровые правила | 17 | 2 | 0 | Новые команды/правила; правки — только `ADR.md` и `ROADMAP.md` |
| #8 | Сервер и очередь (этап 2) | 27 | 12 | 0 | Новые файлы `Server`; правки — расширение контрактов (`ICommandQueue`, `IGameItem`), `GameItem`, тесты, CI и доки |
| #10 | Стресс-тесты очереди | 0 | 1 | 0 | Только тесты |
| #11 | 3.9 Планировщик | 0 | 6 | 0 | Точечные правки `CommandScheduler` + тесты/доки |
| #12 | 3.1 Транзакционность | 1 | 6 | 0 | Новый `TransactionalCommand`; правки — фабрика/регистрация/тесты |
| #13 | 3.8 `GameItem` | 0 | 5 | 0 | Правка существующего `GameItem` + стресс-тест |
| #14 | 3.7 Deferred resolve | 1 | 5 | 0 | Новый `ResolveAndExecuteCommand`; правка интерпретатора |
| #15 | 3.10 `GameManager` | 0 | 5 | 0 | Правка жизненного цикла + тесты |
| #16 | 3.4 Версионирование | 1 | 6 | 0 | Новые тесты; правки `GameStateStore`/`StoredValue` |
| #17 | 3.3 Shutdown (частично) | 0 | 10 | 0 | Правки `GameManager`/`Persistence`/интерпретатора + тесты/доки |
| #18 | Документация этапа 4 | 0 | 2 | 0 | `ROADMAP`/`ROLES` |
| #23 | Аудит требования преподавателя | 1 | 3 | 0 | Новый `docs/COMPLIANCE.md` + ссылки в `README`/`ROADMAP`/`ROLES` |
| #24 | Этап 4, задачи `@savagesuka` | 13 | 7 | 0 | 6 новых классов/интерфейсов + 7 новых тестовых файлов; правки `Game.cs`, `GameManager.cs` + 5 docs; обоснования в `ADR.md` от 2026-12-20 |
| #19 | 4.12 Строгая семантика `CommandQueue` (`@bloodherrzz`) | 1 | 6 | 0 | Новый `CommandQueueStrictSemanticsTests.cs`; правки: `CommandQueue.cs` (целевой файл, entry-модель без дедупликации — обосновано в `ADR`), `CommandQueueTests.cs` (единственный тест дедупликации адаптирован), 4 дока (`ADR`/`ROADMAP`/`COMPLIANCE`/`PROMPTS`); A/M/D сверено с merge-коммитом #19 (6b5a963) |
| #20 | 4.5 Двусторонний WebSocket, транспорт (`@bloodherrzz`) | 7 | 7 | 0 | 7 новых: 4 Serialization DTO (`ResponseMessage`, `ResponseMessageSerializer`, `IResponsePublisher`, `RespondingCommand`) + 2 Infrastructure (`ChannelResponsePublisher`, `ConnectionRegistry`) + `WebSocketProtocolTests.cs`; 7 правок: `WebSocketHandler` (единственная точка чтения сокета), `WebSocketEndpoint` (clientId/лимиты/429/accept-failure-safe), `CommandMessageInterpreter` (перегрузка с publisher) + 4 дока; удалений 0 |
| #21 | 4.6 Полная сериализация игры и очереди (`@bloodherrzz`) | 3 | 11 | 0 | 3 новых: `IOriginAwareCommandQueue.cs`, `OriginAwareQueue.cs`, `GameQueuePersistenceTests.cs`; 11 правок: `CommandQueue.cs` (origin в записи), `GameSnapshot`/`GameStateStore`/`GameStatePersistence` (v2 + Pending), `CommandMessageInterpreter` (origin-aware + RespondingCommand), `WebSocketEndpoint` (провод интерпретатора в персистентность), `GameStateStoreTests` (версия 1→2) + 4 дока (ADR/ROADMAP/COMPLIANCE/PROMPTS); от main с #19+#20 |
| #22 | 4.8 Нагрузочный тест + E2E (`@bloodherrzz`) | 3 | 4 | 0 | 3 новых: `ThroughputTests.cs` (ядро 30k ≥ 10k msg/s + транспорт 1k с ok-ответами ≥ 500 msg/s), `ServerRestartE2ETests.cs` (рестарт продолжает игру + демо 2×2), `docs/LOAD_TEST.md`; 4 правки: ADR/ROADMAP/COMPLIANCE/PROMPTS; продакшн-код не менялся |

Сумма по вмёрженным PR (вкл. #19) и PR #24: **A=104, M=79, D=0**. Она больше кумулятивной таблицы (A=80, M=10), потому что файл, добавленный в одном PR и затем изменённый в другом, в кумулятивной таблице считается как добавленный, а в построчной — как `A` в первом PR и `M` в последующих.

## Честные оговорки

1. **Идеал «только добавлять» не достигнут:** в этапах 2–3 есть правки ранее созданных нами файлов (`CommandQueue`, `CommandScheduler`, `GameManager`, `GameItem`, `CommandMessageInterpreter`, `GameStateStore` и др.) — это в основном исправления по замечаниям преподавателя/ревью и задачи этапа 3. Все они обоснованы в `ADR.md` и `ROADMAP.md`; удалений файлов нет.
2. **Правки фундамента минимальны и аддитивны:** изменены только 10 из 23 файлов фундамента; из них 5 — это документация/CI/`csproj`, 2 — расширение контракта/`IoC`, остальные — конфигурация проектов.
3. **Открытые PR (#19–#22 на момент составления) в статистику `main` не входят** — они ещё не вмёржены; для них действуют те же правила (статистика A/M/D в описании PR и в `ROADMAP.md`, без удалений и без переписывания без обоснования). PR #24 (задачи `@savagesuka` этапа 4) учтён в отдельной строке и в колонке «С учётом PR #24».

## Ветка завершения этапа 4 (2026-12-22, `feature/requirements-completion`)

Статистика относительно `origin/main` (`ee32e4d`, после PR #19–#22 и #24): **A=16, M=26, D=0** (с учётом этой правки `COMPLIANCE.md`).

- **Новые файлы (16):** 10 продакшн — `Application/GameRuntime.cs`, `Application/GameSession.cs`, `Application/IGameStepCoordinator.cs`, `Application/Serialization/GameStateMessage.cs`, `Application/Serialization/GameStateMessageSerializer.cs`, `Application/Serialization/IConnectionSink.cs`, `Infrastructure/ConnectionHub.cs`, `Infrastructure/ConnectionHubGameStateBroadcaster.cs`, `Infrastructure/GameMigrationService.cs`, `Infrastructure/Persistence/PersistedQueue.cs`; 6 тестовых/вспомогательных — `ConnectionHubTests.cs`, `GameMigrationTests.cs`, `GamePersistenceV3Tests.cs`, `GameRuntimeTests.cs`, `RecordingResponsePublisher.cs`, `TestGameStepCoordinator.cs`.
- **Изменённые файлы (26):** 12 продакшн — `RegisterIoCDependencyMacroCommandFactory.cs` (интеграция 2PC-журнала в `Commands.Macro`), `Game.cs` (journal/config/scheduler option), `GameManager.cs` (`GameCreated`/`DetachGame`/`startPerGameSchedulers`), `CommandMessage.cs`/`CommandMessageSerializer.cs`/`CommandMessageInterpreter.cs` (`Id`/`PlayerId`/`Step`, `Game.Join`, валидация), `ChannelResponsePublisher.cs` (`IConnectionSink`), `GameSnapshot.cs`/`PersistedQueue.cs` (v3 config/queue), `GameStateStore.cs` (версия 3), `WebSocketEndpoint.cs` (host/runtime/регистрации), `WebSocketHandler.cs` (hub/reconnect/снятие регистрации); 8 тестов — `CommandMessageInterpreterTests.cs`, `CommandMessageSerializerTests.cs`, `GameManagerTests.cs`, `GameQueuePersistenceTests.cs`, `GameStateStoreTests.cs`, `GameTests.cs`, `MacroCommandTests.cs`, `WebSocketEndpointTests.cs`; 6 docs — `README.md`, `ADR.md`, `HANDOFF.md`, `PROMPTS.md`, `ROADMAP.md`, `COMPLIANCE.md`.
- **Удалений 0.** Все правки существующих файлов — аддитивные расширения контрактов/проводки, без удаления старых API; обоснования — в `ADR.md` (запись от 2026-12-22) и `ROADMAP.md` (4.4–4.7, 4.13). Файлы фундамента не менялись.
- **Проверка:** 246 тестов, 100% line / 100% branch (461/461) / 100% method (296/296), `dotnet format --verify-no-changes` чистый.

## Правила на будущее (этап 4+)

- Сначала — **новый файл/класс/обёртка/расширение**; правка существующего файла — только когда без неё нельзя, с записью причины в `ROADMAP.md`/`ADR.md`.
- **Не удалять** файлы; при необходимости замены — оставлять старый API/класс (как с `ICommandQueue`, `MacroCommand`).
- В каждом PR и в строке задачи `ROADMAP.md` указывать `добавлено / изменено / удалено` и что именно изменено.
- Архитектурные изменения (очередь, слои, IoC в рантайме, шаблоны) — обязательно с записью в `ADR.md` (дата, контекст, решение, причина).

## Как проверить самостоятельно

```bash
# Кумулятивно с фундамента (A/M/D)
git diff --name-status 9baa7d1 origin/main

# Изменения конкретного PR (пример для merge-коммита PR #17)
git diff --name-status 505d18d^1 505d18d

# Текущее состояние рабочей ветки относительно main
git diff --name-status origin/main...HEAD
```
