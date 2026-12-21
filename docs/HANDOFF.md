# Передача проекта второму разработчику (Handoff)

> Обновлено: 2026-12-17. Автор всего, что уже сделано: `@savagesuka` (см. `ROLES.md`).
> Второй разработчик: `@bloodherrzz`, его задачи — раздел «Этап 3» в `ROADMAP.md`.

## С чего начать (чек-лист для ИИ-ассистента)

1. Прочитай по порядку: `docs/ROLES.md` → `docs/ROADMAP.md` → `docs/ADR.md` → этот файл.
2. Возьми **одну** задачу из «Этап 3 — задачи для @bloodherrzz» в `ROADMAP.md` (начни с приоритета 🔴).
3. Создай ветку от актуального `main`: `feature/<кратко-о-задаче>`.
4. Реализуй изменение, добавь тесты, добейся **100% line/branch** покрытия.
5. Прогони локально:
   ```bash
   dotnet build SpaceBattle.sln
   dotnet test SpaceBattle.sln
   dotnet format SpaceBattle.sln --verify-no-changes
   ```
6. Обнови `ROADMAP.md` (статус задачи) и `ADR.md` (если было архитектурное решение).
7. Открой PR в `main`; в описании укажи номер задачи (`ROADMAP 3.x`), что сделано и как проверено.

## Окружение

- .NET 9 SDK, solution `SpaceBattle.sln`.
- Тесты: xUnit 2.9.2 + Moq 4.21.0; покрытие: `coverlet.collector` (`XPlat Code Coverage`).
- `SpaceBattle.Core`: пакет `Microsoft.CodeAnalysis.CSharp` 4.12.0 (Roslyn для runtime-компиляции шаблонов адаптеров).
- `SpaceBattle.Server` и `SpaceBattle.Tests`: `FrameworkReference Microsoft.AspNetCore.App` (Kestrel, `HttpContext`, DI).
- CI: `.github/workflows/ci.yml` — запускается на **каждый PR**; `dotnet format --verify-no-changes`, Release build, тесты с покрытием, комментарий с покрытием; `thresholds: '100 100'`, `fail_below_min: true`.

### Покрытие локально

```bash
dotnet test --collect:"XPlat Code Coverage" --results-directory ./TestResults
reportgenerator -reports:./TestResults/*/coverage.cobertura.xml \
  -targetdir:./TestResults/coverage-report -reporttypes:TextSummary
cat ./TestResults/coverage-report/Summary.txt
```

Текущее состояние (2026-12-22): **246 тестов, 100% line / 100% branch (461/461) / 100% method (296/296)**.

## Структура решения

```
src/
  SpaceBattle.Contracts/       # контракты: ICommand, IGameItem, ICommandQueue, IAdapterFactory, DependencyAttribute
  SpaceBattle.Core/            # IoC + scopes, кодогенерация адаптеров/фабрик (Roslyn), MacroCommand, Actions.Start/Stop, SendCommand
  SpaceBattle.Game/            # GameItem, адаптеры-интерфейсы, Move/Rotate/BurnFuel, Angle/NVector, правила (MacroCommandFactory)
  SpaceBattle.Server/          # сервер (этап 2)
    Application/               # бизнес-логика: CommandQueue, CommandScheduler, Game, GameManager, ICommandResolver,
                               #   Serialization/CommandMessage, CommandMessageSerializer, CommandMessageInterpreter
    Infrastructure/            # адаптеры/транспорт/хранение: IocCommandResolver, WebSocketEndpoint, WebSocketHandler,
                               #   Persistence/GameSnapshot, StoredValue, GameStateStore, GameStatePersistence
tests/
  SpaceBattle.Tests/           # все тесты xUnit
docs/                          # ROLES, ROADMAP, HANDOFF, ADR, PROMPTS
.github/workflows/ci.yml       # CI
```

## Архитектура и ключевые решения

Полные формулировки — в `ADR.md`. Кратко:

- **Слои сервера:** `Infrastructure → Application → Contracts/Core/Game`. В `Application` нет статического `Ioc` — зависимости через конструкторы и порты (`ICommandResolver`). `Ioc` допустим только в composition root (`WebSocketServerHost.CreateApplication`), адаптере `IocCommandResolver` и legacy-классах `SpaceBattle.Core` (`InSeparateScopeCommand`, `Actions.Start/Stop`).
- **Очередь на игру:** `Application/CommandQueue` на `BlockingCollection<ICommand>` + `ConcurrentDictionary<ICommand, byte>` с `ReferenceEqualityComparer` (без ручных `lock`). `Receive` дедуплицирует по ссылке; `TryTake` неблокирующий; `Take(CancellationToken)` блокирующий; `Remove` — ленивое удаление (маркер в `_pending`); `Count` — число живых команд.
- **Планировщик на игру:** `Application/CommandScheduler` — фоновый поток, блокируется на `Take`, отмена через `CancellationToken` (**на каждый запуск свой CTS**, рестарт после `Stop` работает), `CommandFailed` при исключении (подписчики изолированы: исключение подписчика глотается, остальные всё равно вызваны), `Start/Stop/Dispose` потокобезопасны (`lock (_sync)`), `Start` после `Dispose` → `ObjectDisposedException`; `_workerThread` обнуляется самим `RunLoop` в `finally` — структурный инвариант «не более одного исполнителя на игру»; `ExecuteNext` — `internal` (тестам доступен через `InternalsVisibleTo`).
- **`Game`:** `Id`, `GameItem`, собственный `IocScope` (создаётся от переданного parent в конструкторе, без `Ioc`), собственная `Queue` (регистрируется в своём scope под ключом `"Game.Queue"`), собственный `CommandScheduler` (стартует в конструкторе, гасится в `Dispose`). `InScope(command)` оборачивает команду в `InSeparateScopeCommand`.
- **`GameManager`:** `ConcurrentDictionary<string, Lazy<Game>>` с `LazyThreadSafetyMode.ExecutionAndPublication` — ровно один `Game` на id; `Games` разворачивает `Lazy.Value` (после `Dispose` — пусто); `GetOrCreate` после `Dispose` → `ObjectDisposedException`; `Dispose` — снапшот и очистка под `_sync`, остановка игр вне lock (идемпотентен).
- **WebSocket:** `Infrastructure/WebSocketEndpoint` (`/ws`): не-WebSocket запрос → 400; иначе `AcceptWebSocketAsync` → `CommandMessageInterpreter` берётся из DI (`context.RequestServices`). `WebSocketHandler`: Text → `CommandMessageSerializer.TryParse` → `Interpret`; Binary игнорируется; Close → `CloseOutputAsync`. `WebSocketServerHost.CreateApplication(args, statePath)` — composition root: root scope из `Ioc`, `GameManager`, `CommandMessageInterpreter(GameManager, IocCommandResolver)`, `GameStatePersistence`, регистрация интерпретатора в DI, `UseWebSockets`, map endpoint.
- **Формат сообщения:** `{ "command": "Commands.Move", "gameId": "g1", "args": [...] }` (keys case-insensitive). `CommandMessageInterpreter`: без `gameId` — no-op; иначе `games.GetOrCreate(gameId)`, args конвертируются (`string`, `long`/`double`, `bool`, `null`, object/array → raw JSON строка), в очередь кладётся `ResolveAndExecuteCommand` (резолв через `ICommandResolver` **отложен** до исполнения), обёрнутая `game.InScope(...)`, через `SendCommand`.
- **Персистентность:** `GameStatePersistence(manager, GameStateStore, path)`; `Attach(IHostApplicationLifetime)` вешает `Load` на `ApplicationStarted`, а на `ApplicationStopping` — упорядоченный `Shutdown`: остановить планировщики всех игр (`Game.Dispose`) → `Save` итогового снимка → освободить `GameManager` (идемпотентно, повторный сигнал не перезаписывает файл и не делает двойной `Dispose`). `GameStateStore` пишет **версионированный** JSON-файл (`game-state.json` по умолчанию, путь можно передать в `CreateApplication`): корень `{ "Version": 1, "Games": [...] }`; legacy-массив без версии читается как v0 (миграция), неизвестная версия/формат — понятное `InvalidOperationException`. `GameSnapshot` = `Id` + словарь свойств; `StoredValue` хранит `Type` (`AssemblyQualifiedName`) и JSON `Data`, что позволяет восстановить примитивы, массивы и POCO. При загрузке игры пересоздаются в `GameManager` (планировщик стартует автоматически), свойства возвращаются в `GameItem`.
- **Адаптеры (этап 1):** шаблоны `src/SpaceBattle.Core/Adapters/Templates/*.txt` (EmbeddedResource), `AdapterTemplateCompiler` рендерит и компилирует C# через Roslyn в память; `AdapterGenerator`/`AdapterFactoryGenerator` кешируют типы с локами. Ключи свойств: `{FullName интерфейса}.{Имя}` или `[Dependency("...")]`.

### Поток команды

```
WebSocket text JSON
  → WebSocketHandler
  → CommandMessageSerializer.TryParse
  → CommandMessageInterpreter.Interpret
       ├─ GameManager.GetOrCreate(gameId)
       └─ SendCommand(game.InScope(new ResolveAndExecuteCommand(resolver, ...)), game.Queue).Execute()
  → CommandScheduler игры: Take(ct) → Execute(cmd)
       └─ InSeparateScopeCommand: переключает Scopes.Current на game.Scope
            └─ ResolveAndExecuteCommand: ICommandResolver.Resolve(command, [game.GameItem, ...args]) + Execute()
                 (IocCommandResolver в проде — резолв уже внутри scope игры; ошибка резолва уходит в CommandFailed планировщика)
```

### Ключи IoC / команды

- `Scopes.Current`, `Scopes.New`, `Scopes.Current.Set`, `IoC.Register`
- `Game.Queue` — **в scope каждой игры** (создаётся в `Game`)
- `Adapters.{FullName интерфейса}.Factory` — фабрика адаптера; свойства: `{FullName}.{Property}` и `{FullName}.{Property}.Set` (или `[Dependency]`)
- Игровые (этап 1): `Commands.Move`, `Commands.Rotate`, `Commands.BurnFuel`, `Commands.Macro`, `Macro.Create`, `ДвигатьсяПоПрямой.config`
- Действия (этап 1): `Actions.Start`, `Actions.Stop` — используют `"Game.Queue"` из текущего scope

## Что уже сделано

- **Этап 1 (в `main`):** фундамент, IoC + scopes, `GameItem`, Roslyn-шаблоны адаптеров/фабрик, регистрации, игровые команды, макрокоманды, тесты (100%).
- **Этап 2 (PR #8, вмёржен):** очередь/планировщик на игру, `Game` со scope, `GameManager`, WebSocket endpoint, JSON-интерпретатор с `gameId`, персистентность (save/load), слои Application/Infrastructure, отказ от статического `Ioc` в рантайме, CI на все PR + жёсткое 100% покрытие.
- **Этап 3 (PR #11–#17, вмёржен):** транзакционные макросы, потокобезопасный `GameItem`, deferred resolve в scope игры, живучесть `CommandScheduler`, защита `GameManager` от гонки `Dispose`/`GetOrCreate`, версионирование `game-state.json`, атомарный shutdown-gate.
- **Этап 4, задачи `@savagesuka` (PR #24):** API шага/агентов в `Game` (4.3), `GameQuantumScheduler` + idle-тики (4.1), `IGameStateBroadcaster` + `RealTimeRound` (4.2), `GameManager.StopGame` (4.9), стресс-тесты потокобезопасности IoC (4.10), приёмочные тесты расширяемости (4.11), `TransactionJournal` + `TwoPhaseCommitCommand` (4.13). Детали и остатки — в `ADR.md` (записи от 2026-12-20).
- **PR #19–#22:** вмёржены в `main` (строгая очередь, WebSocket-ответы/лимиты, pending-сериализация v2, нагрузочный/E2E); завершение остатка этапа 4 — ветка `feature/requirements-completion`.

## Актуальное состояние (2026-12-22, ветка `feature/requirements-completion`)

- **Runtime:** `GameRuntime` (реализует `IGameStepCoordinator`) подключает `GameQuantumScheduler`/idle-тик `"Tick"`, ведёт `GameSession` с `RealTimeRound` (рассылка состояния, `Join`/`AcceptResponse`, advantage-тики, таймаут → `StopGame`). `GameManager` поддерживает `startPerGameSchedulers`, `GameCreated`, `DetachGame`; `Game` — `Journal` (`"Game.Journal"` в scope), `Configure`/`ConfigurationSnapshot`/`LoadConfiguration`, опциональный `startScheduler`. Host `CreateApplication` собирает manager+hub+broadcaster+runtime+интерпретатор и регистрирует штатные адаптеры/игровые команды/макросы/`Actions.Start/Stop`.
- **Протокол:** `CommandMessage` — опциональные `Id`/`PlayerId`/`Step`; `Game.Join` регистрирует агента; при наличии `Step`/`PlayerId` сообщение проходит `AcceptResponse` (старые/будущие/дубли/незарегистрированные отклоняются error-ответом). `GameStateMessage`/`ConnectionHub`/`ConnectionHubGameStateBroadcaster` рассылают состояние и повторяют последнее состояние при reconnect по `clientId`; `WebSocketHandler` регистрирует/снимает соединение.
- **Персистентность v3:** `GameSnapshot` = `Values` + `Config` + `Queue` (`PersistedQueue`: `Commands` map UUID → `PersistedCommand {Id, Command, ObjectId, Args, Commands}`, `Queue` — порядок UUID; макросы получают дочерние UUID-ссылки). `GameStatePersistence.Capture/Restore` используются Save/Load и переносом; config восстанавливается в пересозданном scope через `LoadConfiguration`; v1/v2 читаются (v2 `Pending` переигрывается), v3 — текущая версия; окно доставки: сообщения после `Save`/`CloseForShutdown` в снимок не попадают.
- **Перенос игры:** `GameMigrationService` — выделенный worker-поток (`BlockingCollection<Action>`), `MigrateAsync` делает stop-serialize-transfer-start (снимок v3 → `Dispose` источника → `Restore` в целевом persistence), `Post` маршрутизирует сообщения через тот же поток целевому интерпретатору; устаревшие `Step` отклоняются; варианты hot/stop-the-world — в ADR.
- **2PC:** макросы в scope игры используют `TwoPhaseCommitCommand` с `Game.Journal` (fallback на `TransactionalCommand` вне игры); журнал in-memory.
- **Тесты:** 246, 100% line/branch/method; новые файлы `GameRuntimeTests`, `ConnectionHubTests`, `GameMigrationTests`, `GamePersistenceV3Tests`, `TestGameStepCoordinator`, `RecordingResponsePublisher`.

## Известные ограничения (полезно для задач этапа 3)

- **Макрокоманды транзакционны (3.1):** макросы из `Macro.Create`/`MacroCommandFactory` оборачиваются в `TransactionalCommand` — снимок `IGameItem` до выполнения, восстановление и проброс исходной ошибки при падении подкоманды (`AggregateException`, если падает и откат). «Сырой» `MacroCommand` остаётся нетранзакционным (API этапа 1 сохранён). Снимок поверхностный — мутации объектов по ссылке не откатываются.
- Ошибки выполнения команд не доходят до клиента: планировщик ловит исключение и только поднимает `CommandFailed`; `WebSocketHandler` не отправляет ответы (задача 3.2).
- **Порядок shutdown закрыт (3.3, частично):** `ApplicationStopping` → атомарно закрыть менеджер (`CloseForShutdown`: `_disposed` под `_sync`, игры изымаются и реестр очищается одной критической секцией — новые `GetOrCreate` после этого невозможны) → остановить планировщики игр (`Game.Dispose`) → сохранить итоговый снимок **изъятых игр** → освободить `GameManager` (идемпотентно). Сообщение с `gameId` во время/после закрытия игнорируется интерпретатором (`ObjectDisposedException` не роняет соединение). Остаток 3.3 (управление играми) закрыт в 4.9 (PR #24): `GameManager.StopGame(id)` — остановка/удаление отдельной игры, список — `Games`.
- **Формат `game-state.json` версионирован (3.4):** корень `{ "Version": 1, "Games": [...] }`; legacy-массив без версии читается как v0 (миграция), неизвестная версия/формат — понятное `InvalidOperationException`. Остаётся ограничение: `StoredValue.Type` — `AssemblyQualifiedName` (переносимость между сборками).
- **Резолв команды — отложенный, внутри scope игры (3.7):** `CommandMessageInterpreter` кладёт в очередь `ResolveAndExecuteCommand`; резолв через `ICommandResolver` происходит на потоке планировщика игры внутри `game.InScope` — видны зависимости, зарегистрированные только в scope игры (root fallback сохраняется). Ошибка резолва не роняет соединение — уходит в `CommandFailed` планировщика (до 3.2 не доставляется клиенту).
- **`GameItem` потокобезопасен (3.8):** хранилище на `ConcurrentDictionary`, `Snapshot()` — независимая копия; параллельные запись/чтение/удаление/снимок не дают исключений и порчи. Снимок не point-in-time по всему словарю — строгий порядок «остановить планировщики → сохранить состояние» при shutdown даёт задача 3.3.
- **`CommandScheduler`** — живучесть обеспечена (3.9): рестарт после `Stop` работает (per-run CTS), гонки `Start`/`Stop` устранены, подписчики `CommandFailed` изолированы, `ExecuteNext` internal — один исполнитель на игру.
- **`GameManager` — жизненный цикл закрыт (3.10):** флаг `_disposed` под `_sync`; после `Dispose` новые игры не создаются (`ObjectDisposedException`), все успешно выданные игры гарантированно останавливаются, «утёкших» планировщиков нет. В 4.9 добавлен `StopGame(id)` — остановка/удаление отдельной игры (повторный `GetOrCreate(id)` создаёт новую игру).
- **Этап 4 (@savagesuka, PR #24):**
  - `Game` API шага/агентов (4.3): `CurrentStep`, `Agents`, `RegisterAgent`, `TryAcceptStep(playerId, step)`, `AllAgentsAcceptedStep`, `AdvanceStep` — контракт для 4.4 `@bloodherrzz`.
  - `GameQuantumScheduler` + `QuantumParticipant` (4.1): round-robin кванты (`commandsPerQuantum`), неблокирующий `TryTake`, idle-команда при пустой очереди, фоновый цикл без busy-wait; **пока не подключён к `Game`/хосту по умолчанию** (там per-game `CommandScheduler`; интеграция — при переходе на real-time контур).
  - `IGameStateBroadcaster` (Contracts) + `RealTimeRound` (4.2): broadcast `(gameId, step, snapshot)`, ожидание кворума через `Game.TryAcceptStep`/`AllAgentsAcceptedStep`, до `maxAdvantageTicks` тиков первому ответившему через `advantageTickFactory`, таймаут → `RoundOutcome.TimedOut` (без продвижения шага; пауза/уничтожение — решение вызывающего), успех → `AdvanceStep`; WebSocket-реализация broadcaster/reconnect — 4.5.
  - `TransactionJournal`/`TwoPhaseCommitCommand` (4.13): prepare/commit/rollback + журнал + `RecoverPrepared`; in-memory, существует отдельно от `TransactionalCommand` #12 (макросы по-прежнему на #12), персистенция журнала — 4.6/4.7.
  - Аудит IoC (4.10) — исправлений не потребовалось (`ConcurrentDictionary` + `AsyncLocal`), добавлены стресс-тесты; расширяемость (4.11) — приёмочные тесты через IoC/конфиг/адаптеры без изменения продакшн-кода.
- **`CommandQueue`:** ленивое удаление + дедупликация по ссылке дают крайний случай перестановки FIFO при `Receive(c) → Remove(c) → Receive(c)`; физические записи удалённых команд могут копиться до вытеснения; нет `CompleteAdding`/`Dispose` (задача 3.11).
- **WebSocket:** при добавлении ответов/ошибок (3.2) понадобится один писатель на соединение — `SendAsync` нельзя вызывать параллельно (задача 3.12).
- `WebSocketHandler` читает сообщение одним `ReceiveAsync` (буфер 8 КБ), фрагментированные сообщения не поддерживаются; бинарные игнорируются.
- Аргументы-объекты в JSON командах передаются как raw-строка (осознанное упрощение этапа 2).
- Legacy `InSeparateScopeCommand` и `Actions.Start/Stop` по-прежнему обращаются к статическому `Ioc` изнутри `SpaceBattle.Core` — это существующий код этапа 1; в новом коде `Application` так делать нельзя.

## Правила для нового кода

- Не переписывать существующий код — дополнять; публичные API этапов 1–2 не ломать без обоснования.
- Один PR = одна задача `ROADMAP`; ветка от актуального `main`.
- 100% line/branch покрытия нового кода; тесты без флейков (избегать жёстких таймингов и wall-clock проверок).
- `dotnet format --verify-no-changes`; сборка без предупреждений.
- Архитектурные решения — записью в `ADR.md` (дата, контекст, решение, причина, альтернативы).
- При изменении структуры/контрактов обновить этот файл и `ROLES.md` (если меняются зоны ответственности).

## Контакты

- Репозиторий: https://github.com/savagesuka/space-battle
- Вопросы по уже сделанному коду — к `@savagesuka` (через issue/комментарий в PR).
