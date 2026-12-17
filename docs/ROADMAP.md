# Roadmap

> Исполнитель задачи указан в колонке **Исполнитель**.
> `@savagesuka` — всё, что уже сделано (этапы 1–2); `@bloodherrzz` — задачи этапа 3.
> Правила работы и Definition of Done — в `ROLES.md`. Архитектура и состояние кода — в `HANDOFF.md`.

## Этап 1 — Кодогенерация адаптеров, фабрик, правил игры (готово)

| # | Задача | Статус | Исполнитель | Файлы / примечание |
|---|--------|--------|-------------|--------------------|
| 1.1 | Создать репозиторий и перенести фундамент urban-chainsaw (task20) | ✅ Готово | `@savagesuka` | Solution из 4 проектов + тесты; источник указан в `README.md` |
| 1.2 | Расширить IoC поддержкой Scopes | ✅ Готово | `@savagesuka` | `IoC/IocScope.cs`, `InSeparateScopeCommand.cs`, `IoC.cs`; иерархические scopes, `AsyncLocal` current scope |
| 1.3 | Ввести `IGameItem` и `GameItem` | ✅ Готово | `@savagesuka` | `IGameItem.cs`, `GameItem.cs`; `Snapshot()` добавлен для персистентности (этап 2) |
| 1.4 | Runtime-кодогенерация адаптеров | ✅ Готово | `@savagesuka` | **Roslyn + C#-шаблоны**: `Adapters/Templates/*.txt` (EmbeddedResource), `AdapterTemplateCompiler.cs`, `AdapterGenerator.cs`. Reflection.Emit заменён |
| 1.5 | Фабрики адаптеров | ✅ Готово | `@savagesuka` | `AdapterFactoryGenerator.cs`, `IAdapterFactory<T>` |
| 1.6 | Регистрация адаптеров и фабрик в IoC | ✅ Готово | `@savagesuka` | `RegisterIoCDependencyAdapterFactory.cs`, `RegisterIoCDependencyGameProperties.cs`, `RegisterIoCDependencyGameCommands.cs` |
| 1.7 | Базовые игровые команды | ✅ Готово | `@savagesuka` | `MoveCommand`, `RotateCommand`, `BurnFuelCommand` (через адаптеры и scopes) |
| 1.8 | Правила игры через макрокоманды | ✅ Готово | `@savagesuka` | `MacroCommand`, `MacroCommandFactory`, `RegisterIoCDependencyMacroCommandFactory`; `ДвигатьсяПоПрямой` = BurnFuel + Move |
| 1.9 | Тесты xUnit на этап 1 | ✅ Готово | `@savagesuka` | xUnit + Moq; на текущем состоянии всего **102 теста**, покрытие **100% line/branch/method** |
| 1.10 | Документация и передача | ✅ Готово | `@savagesuka` | `ROLES.md`, `ROADMAP.md`, `HANDOFF.md`, `ADR.md`, `PROMPTS.md`, `README.md` |

## Этап 2 — Сервер и очередь (готово, PR #8 `feature/game-server → main`)

| # | Задача | Статус | Исполнитель | Файлы / примечание |
|---|--------|--------|-------------|--------------------|
| 2.1 | Потокобезопасная очередь команд (на игру) | ✅ Готово | `@savagesuka` | `Application/CommandQueue.cs`: `BlockingCollection` + `ConcurrentDictionary(ReferenceEqualityComparer)`, `Take(CancellationToken)`, `TryTake`, `Remove` (ленивое), `Count`; расширен `ICommandQueue` |
| 2.2 | Планировщик команд (на игру) | ✅ Готово | `@savagesuka` | `Application/CommandScheduler.cs`: блокирующий `Take`, отмена, `CommandFailed`, потокобезопасные `Start/Stop/Dispose` |
| 2.3 | `Game` со своим scope и `GameManager` | ✅ Готово | `@savagesuka` | `Application/Game.cs` (свой `IocScope`, `Queue`, планировщик, `InScope`), `GameManager.cs` (`Lazy<Game>` один инстанс на id, `Dispose`) |
| 2.4 | WebSocket endpoint + JSON-сериализация | ✅ Готово | `@savagesuka` | `Application/Serialization/CommandMessage*` (case-insensitive, args-конвертация), интерпретатор с `gameId` и `ICommandResolver`, `Infrastructure/WebSocketEndpoint.cs` (`/ws`, DI, Kestrel host), `WebSocketHandler.cs` |
| 2.5 | Сохранение/восстановление игры | ✅ Готово | `@savagesuka` | `Infrastructure/Persistence/*`: `StoredValue` (тип + JSON), `GameSnapshot`, `GameStateStore` (`game-state.json`), `GameStatePersistence` (`ApplicationStarted` → Load, `ApplicationStopping` → Save) |
| 2.6 | Слои и отказ от IoC в рантайме | ✅ Готово | `@savagesuka` | `SpaceBattle.Server` разделён на `Application` и `Infrastructure`; порт `ICommandResolver`, адаптер `IocCommandResolver`; DI в endpoint; `Game`/`GameManager` без статического `Ioc` |
| 2.7 | CI: все PR + 100% покрытие | ✅ Готово | `@savagesuka` | `.github/workflows/ci.yml`: без фильтра `branches`, `thresholds: '100 100'`, `fail_below_min: true`, branch rate в комментарии |
| 2.8 | Тесты этапа 2 | ✅ Готово | `@savagesuka` | Очередь, планировщик, Game/GameManager, сериализация, интерпретатор, WebSocket (in-memory пара), персистентность. Всего **102 теста, 100% (line/branch/method)** |

## Этап 3 — Задачи для `@bloodherrzz` (ожидают исполнителя)

> Бери **одну** задачу, начинай ветку от актуального `main`, не смешивай задачи в одном PR.
> Перед стартом прочитай `HANDOFF.md` и `ADR.md`. Если меняешь архитектуру/контракт — добавь запись в `ADR.md`.

| # | Задача | Приоритет | Статус | Исполнитель | Ключевые файлы |
|---|--------|-----------|--------|-------------|----------------|
| 3.1 | Транзакционность макрокоманд (rollback при ошибке) | 🔴 Высокий | ✅ Готово (PR #12) | `@bloodherrzz` | Файлы: **добавлено 1 / изменено 6 / удалено 0** (новый `TransactionalCommand.cs`; `MacroCommandFactory.cs` + `RegisterIoCDependencyMacroCommandFactory.cs` — единственные точки, где известен `IGameItem`, без их правки транзакционность не провести через `Commands.Macro`; тесты и доки). Сделано: снимок → восстановление, транзакционны все пути с `IGameItem` (`Macro.Create`, `Commands.Macro` c предметом); откат собирает `AggregateException` из исходной ошибки и **всех** ошибок восстановления; границы (резолв без предмета, `new MacroCommand`) зафиксированы тестами; ограничение поверхностного снимка — тестом in-place мутации |
| 3.2 | Ошибки и ответы клиенту по WebSocket | 🔴 Высокий | ⏳ Ожидает | `@bloodherrzz` | `Application/CommandScheduler.cs`, `Application/Serialization/*`, `Infrastructure/WebSocketHandler.cs`, `WebSocketEndpointTests.cs` |
| 3.3 | Жизненный цикл игр и graceful shutdown | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `Application/Game.cs`, `Application/GameManager.cs`, `Infrastructure/WebSocketEndpoint.cs` (host), `Infrastructure/Persistence/*` |
| 3.4 | Версионирование и миграция состояния игры | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `Infrastructure/Persistence/*`, `GameItemTests`/`GameStateStoreTests`/`GameStatePersistenceTests` |
| 3.5 | Нагрузочные тесты очереди/планировщика/WebSocket | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `tests/SpaceBattle.Tests/*` (новые файлы или категория тестов) |
| 3.6 | E2E-тест «рестарт сервера продолжает игру» | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `tests/SpaceBattle.Tests/*` (in-memory WebSocket / temp state file) |
| 3.7 | Резолв команды **внутри scope игры** (deferred resolve) | 🔴 Высокий | ✅ Готово (PR) | `@bloodherrzz` | Новый `Application/ResolveAndExecuteCommand.cs`; интерпретатор кладёт обёртку в очередь — резолв на потоке планировщика внутри `game.InScope` (game-scope зависимости видны, root fallback сохранён, ошибка резолва → `CommandFailed`); `Game`/scheduler не менялись; +3 теста, 2 адаптированы |
| 3.8 | Потокобезопасный `GameItem` и консистентный snapshot при сохранении | 🔴 Высокий | ✅ Готово (PR #13) | `@bloodherrzz` | Файлы: **добавлено 0 / изменено 5 / удалено 0** (`Game/GameItem.cs` — целевой файл задачи: `Dictionary` → `ConcurrentDictionary`, публичный контракт не менялся; `GameItemTests.cs` — стресс-тест; `ROADMAP/ADR/HANDOFF` — документация). Сделано: `GameItem` потокобезопасен (`ConcurrentDictionary`), `Snapshot()` — независимая копия; стресс-тест 10 потоков (запись/чтение/удаление/снимок) без исключений и порчи; порядок остановки при shutdown — в задаче 3.3, roadmap ссылается на неё |
| 3.9 | Живучесть `CommandScheduler`: restart/Stop/Start, безопасный `CommandFailed`, один исполнитель на игру | 🔴 Высокий | ✅ Готово (PR #11) | `@bloodherrzz` | Файлы: **добавлено 0 / изменено 6 / удалено 0** (`CommandScheduler.cs` — целевой файл задачи, без правки жизненный цикл не исправить; `SpaceBattle.Server.csproj` — только `InternalsVisibleTo`, чтобы `ExecuteNext` стал `internal` без расширения public API; `CommandSchedulerTests.cs` — +6 тестов; `ROADMAP/ADR/HANDOFF` — документация). Сделано: per-run CTS (рестарт после `Stop`), самозачистка `_workerThread` в `RunLoop` (инвариант одного исполнителя), изоляция подписчиков `CommandFailed`, `ExecuteNext` → `internal`, отказ от self-`Join` (вызов `Stop`/`Dispose` из команды планировщика больше не тупик) |
| 3.10 | Жизненный цикл `GameManager`: гонка `Dispose` vs `GetOrCreate` | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `Application/GameManager.cs`, `Application/Game.cs` |
| 3.11 | Строгая семантика `CommandQueue`: unique entry id, `Remove`/FIFO, `CompleteAdding` | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `Application/CommandQueue.cs`, `Contracts/ICommandQueue.cs` |
| 3.12 | Сериализация исходящих WebSocket-отправок | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `Infrastructure/WebSocketHandler.cs`, `Infrastructure/WebSocketEndpoint.cs` (в связке с 3.2) |

### Детали задач этапа 3

#### 3.1 Транзакционность макрокоманд
- **Проблема:** `MacroCommand.Execute()` выполняет подкоманды последовательно; если очередная упала, предыдущие уже изменили состояние (например, `GameItem`), откат не происходит.
- **Что сделать:** реализовать откат выполненных шагов макрокоманды при ошибке. Варианты (выбрать и обосновать в ADR):
  - undo-действия для команд (интерфейс/обёртка);
  - снимок состояния `IGameItem` до выполнения и восстановление при ошибке (учесть несколько объектов).
- **Ограничения:** не ломать существующий публичный API `MacroCommand(IEnumerable<ICommand>)` и `MacroCommandFactory.Create(...)`; не переписывать существующие команды без необходимости.
- **Критерии приёмки:**
  - при ошибке подкоманды ранее выполненные изменения откатываются (состояние `GameItem` восстанавливается);
  - исходная ошибка пробрасывается (или `AggregateException` при ошибке отката — обосновать);
  - тесты: успешное выполнение, ошибка без отката предыдущих шагов, ошибка с откатом, ошибка отката;
  - 100% line/branch, `dotnet format` чистый; запись в `ADR.md`.

#### 3.2 Ошибки и ответы клиенту (WebSocket)
- **Проблема:** `CommandScheduler.Execute` ловит исключение и поднимает событие `CommandFailed`, но клиент не получает ни результата, ни ошибки; `WebSocketHandler` ничего не отправляет обратно.
- **Что сделать:** протокол ответов/ошибок для клиента. Например, JSON-ответ на каждое сообщение: `{ "command": "...", "gameId": "...", "status": "ok" | "error", "error": "..." }`, либо отдельный формат — зафиксировать в ADR.
  - Учесть, что `Execute` идёт в потоке планировщика игры, а `WebSocket.SendAsync` нельзя вызвать конкурентно из разных потоков — используйте очередь исходящих сообщений/канал на соединение или другой потокобезопасный механизм.
  - Не блокировать планировщик ожиданием сети.
- **Критерии приёмки:**
  - ошибка выполнения команды доставляется клиенту понятным сообщением; успешное выполнение — соответствующим ответом;
  - невалидный JSON / неизвестная команда / отсутствие `gameId` не роняют соединение (поведение описано и протестировано);
  - тесты на in-memory WebSocket (`PipeStream` в `WebSocketEndpointTests`);
  - 100% line/branch; запись в `ADR.md`.

#### 3.3 Жизненный цикл игр и graceful shutdown
- **Проблема:** `GameManager` умеет только `GetOrCreate`/`Dispose`; хост при остановке сохраняет состояние (`ApplicationStopping` → `Save`), но не останавливает планировщики игр и не освобождает `GameManager`. Удалить/остановить игру или получить список игр нельзя.
- **Что сделать:**
  - при остановке сервера: сначала сохранить состояние, затем остановить планировщики и освободить игры (порядок важен — `Save` должен видеть актуальные `GameItem`);
  - операции управления играми: список игр, удаление/остановка игры (планировщик остановлен, очередь больше не принимает/не исполняет команды; повторный `GetOrCreate` с тем же id создаёт новую игру или возвращает ошибку — обосновать);
  - при необходимости — IoC-ключи/команды для этих операций, но без статического `Ioc` в `Application`.
- **Критерии приёмки:** тесты на остановку сервера (планировщик остановлен, состояние сохранено), удаление игры, список игр; 100% line/branch; ADR при изменении контрактов.

#### 3.4 Версионирование и миграция состояния игры
- **Проблема:** формат `game-state.json` (`GameSnapshot`/`GameStateStore`) не версионирован; `StoredValue` хранит `Type` (`AssemblyQualifiedName`) + JSON. При изменении формата старые файлы могут ломать загрузку.
- **Что сделать:** добавить версию формата (например, поле `Version` в корне или снапшоте), загрузчик с поддержкой миграций старых версий (минимум: файл без версии читается как v0/v1), понятную ошибку на неизвестную версию.
- **Критерии приёмки:** тесты на roundtrip текущей версии, чтение файла без версии, неизвестная версия → понятное исключение/пустое состояние (выбрать и обосновать); 100% line/branch; ADR.

#### 3.5 Нагрузочные тесты и бенчмарки
- **Проблема:** нужны проверки на десятки тысяч сообщений/команд (бывший пункт 2.6). Сейчас есть только базовые конкурентные тесты очереди.
- **Что сделать:** стресс/нагрузочные тесты очереди + планировщика и (по возможности) WebSocket через in-memory пары. Можно взять/адаптировать стресс-кейсы из PR #9: producer/consumer без потерь и дублей, гонка `Remove` vs `Take`, отмена во время блокирующего `Take`.
- **Требования:** тесты стабильны (без жёстких таймингов, разумные таймауты), проходят в CI быстро (ориентир — до ~10–15 сек на весь прогон); если добавляется продакшн-код — он покрыт на 100%. Запуск/категория тестов описаны в `HANDOFF.md`/`ADR.md`.

#### 3.6 E2E-тест «рестарт сервера продолжает игру»
- **Проблема:** персистентность и WebSocket проверены unit-тестами по отдельности; нет сквозного сценария рестарта.
- **Что сделать:** сценарий: первый экземпляр сервера/менеджера создаёт игру и через WebSocket-сообщение меняет `GameItem`; сервер «останавливается» (`Save` в temp-файл); поднимается новый экземпляр (`Load`), приходит следующая команда — состояние игры продолжает меняться. Достаточно компонентного уровня (менеджер + `WebSocketHandler` с in-memory парой сокетов + `GameStatePersistence`), без реального сетевого порта (или Kestrel на свободном порту — по желанию).
- **Критерии приёмки:** тест стабилен в CI, использует временные файлы и убирает их; если нужны правки продакшн-кода — они покрыты тестами на 100%.

#### 3.7 Резолв команды внутри scope игры (deferred resolve)
- **Проблема (потокобезопасность/изоляция):** сейчас в `CommandMessageInterpreter.Interpret` (`Application/Serialization/CommandMessageInterpreter.cs:27`) команда резолвится **до** входа в scope игры:
  ```csharp
  var command = game.InScope(_resolver.Resolve(message.Command, [game.GameItem, .. args]));
  ```
  `Resolve` выполняется на потоке WebSocket-соединения в его текущем (обычно root) scope, а `InScope` лишь оборачивает уже созданный объект. Зависимости/команды/адаптеры, зарегистрированные только в `game.Scope`, при резолве не видны — per-game изоляция IoC работает не полностью. Плюс `_resolver` (в проде `IocCommandResolver` → статический `Ioc`) вызывается из рантайм-потока соединения.
- **Что сделать:** отложить резолв до момента исполнения в scope игры — в очередь игры кладётся команда-обёртка (например, `ResolveAndExecuteCommand`), которая на потоке планировщика игры (уже в `game.Scope`, либо сама оборачивается `game.InScope`) вызывает `resolver.Resolve(commandKey, [gameItem, ...args])` и затем `Execute()` у результата. Учесть, что ошибка резолва должна попадать в `CommandFailed`/обработку ошибок (см. 3.2), а не теряться.
- **Критерии приёмки:**
  - команда, зарегистрированная **только** в `game.Scope`, успешно резолвится и исполняется для сообщения с этим `gameId`;
  - команда из root scope тоже работает (fallback scope сохраняется);
  - резолв и исполнение происходят в scope игры (тест проверяет `Scopes.Current` в стратегии резолва/команде);
  - существующие тесты интерпретатора/endpoint адаптированы; 100% line/branch; запись в `ADR.md`.

#### 3.8 Потокобезопасный `GameItem` и консистентный snapshot при сохранении
- **Проблема:** `GameItem` (`src/SpaceBattle.Game/GameItem.cs:7`) использует обычный `Dictionary<string, object>`. Команды игры пишут/читают его на потоке планировщика игры, а `Snapshot()`/`GameStatePersistence.Save` вызываются с другого потока (`ApplicationStopping`). Конкурентное чтение+запись `Dictionary` может бросать исключения/портить данные. Даже без исключения сохранение может снять состояние «между командами» или во время записи.
- **Что сделать:**
  - сделать `GameItem` потокобезопасным (`ConcurrentDictionary<string, object>` или lock + копия; `Snapshot()` возвращает независимую копию);
  - обеспечить согласованный порядок остановки: при `ApplicationStopping` сначала останавливаются планировщики игр (см. 3.3), затем снимается/сохраняется состояние, затем освобождается `GameManager`; `Load`/`Save` не должны пересекаться с исполнением команд;
  - проверить, что `InSeparateScopeCommand`/адаптеры не ломаются от смены внутренней структуры `GameItem`.
- **Критерии приёмки:**
  - стресс-тест: параллельные `SetValue`/`GetValue`/`RemoveValue`/`Snapshot` на `GameItem` не дают исключений/порчи (снимок консистентен по ключам);
  - тест остановки: `Save` происходит после остановки планировщиков, повторный `Load` восстанавливает состояние; 100% line/branch; `ADR.md` при изменении контракта/порядка остановки.

#### 3.9 Живучесть `CommandScheduler`
- **Проблемы (`Application/CommandScheduler.cs`):**
  1. `Stop()` навсегда отменяет `_cts` (строка ~52). `Start()` после `Stop()` создаёт поток с уже отменённым токеном → поток сразу выходит, планировщик молча не работает. Нужно либо явно запретить restart (бросать/документировать one-shot), либо пересоздавать `CancellationTokenSource` на каждый запуск.
  2. Гонка `Stop()` и `Start()`: `Stop()` отпускает `lock (_sync)` до `Join`; параллельный `Start()` может подхватить тот же отменённый CTS и создать новый поток на отменённом токене. Нужен явный state machine (Stopped/Running/Disposed) под lock или отдельный CTS на каждый запуск, с корректным `Join` вне lock.
  3. `CommandFailed?.Invoke(command, ex)` (строка ~98) вызывается внутри `catch` без защиты: если подписчик бросит исключение, оно вылетит из фонового `Thread` → необработанное исключение в потоке завершает процесс. Обернуть вызов подписчиков в `try/catch` (или безопасно логировать), чтобы планировщик продолжал работать.
  4. `ExecuteNext()` публичный: его можно вызвать параллельно с рабочим потоком → две команды одной игры исполнятся одновременно, нарушатся порядок и потокобезопасность состояния игры (при том что `InScope` использует общий AsyncLocal потока). Сделать `ExecuteNext` `internal` (+ `InternalsVisibleTo` для тестов) или гарантировать единственный исполнитель на игру (например, все исполнения только через поток планировщика).
- **Критерии приёмки:** тесты на `Start` после `Stop` (работает, если разрешён restart, или бросает `ObjectDisposedException`/`InvalidOperationException` — обосновать), на конкурентные `Start/Stop`, на подписчика `CommandFailed`, бросающего исключение (планировщик жив, следующие команды исполняются), и на отсутствие параллельного исполнения команд одной игры; 100% line/branch; `ADR.md`.

#### 3.10 Жизненный цикл `GameManager`: гонка `Dispose` vs `GetOrCreate`
- **Проблема:** `GameManager.Dispose()` (`Application/GameManager.cs:30-38`) идёт по `Values` и затем `Clear()`. Конкурентный `GetOrCreate()` может: (а) успеть добавить новую игру после очистки — её планировщик останется жить; (б) получить `Game`, которую уже dispose-ят; (в) создать `Lazy`, чей `.Value` не успел создаться до перечисления — тогда `Dispose` создаст и тут же погасит игру (или пропустит). После `Dispose` новые игры создавать нельзя.
- **Что сделать:** ввести состояние `_disposed` под общим lock (или `Interlocked`), в `GetOrCreate` проверять его (после dispose — понятное исключение или отказ), в `Dispose` выставлять флаг, забирать игру/очищать словарь и останавливать игры; не создавать лишние `Game` при `Dispose` (не разворачивать `Lazy.Value`, если не создан — либо гарантировать, что `GetOrCreate` всегда разворачивает `Lazy` до возврата и использовать `IsValueCreated`).
- **Критерии приёмки:** тест конкурентного `GetOrCreate` + `Dispose` без «утёкших» живых планировщиков; вызов `GetOrCreate` после `Dispose` ведёт себя предсказуемо; 100% line/branch; `ADR.md` при изменении контракта.

#### 3.11 Строгая семантика `CommandQueue` (unique entry id, `Remove`/FIFO, `CompleteAdding`)
- **Проблема:** в `CommandQueue` (`Application/CommandQueue.cs`) ленивое удаление (`Remove` убирает только маркер из `_pending`, физическая запись в `BlockingCollection` остаётся) + дедупликация по ссылке дают крайний случай: `Receive(c)` → `Remove(c)` → `Receive(c)` до вытеснения старой записи: старая запись может быть выдана как новая (перестановка FIFO относительно других команд). Также `Count` логический (0), а физических записей может быть много; при остановленном планировщике они не вычищаются. Нет `CompleteAdding`/`Dispose` для graceful stop.
- **Что сделать (если нужна строгая семантика):** обернуть команды в entry-запись с уникальным `sequenceId` на каждый `Receive`; `_pending`/`removed` вести по `sequenceId`; `Remove(command)` помечает все актуальные записи с этой ссылкой; `Take/TryTake` возвращают `entry.Command` только для неотменённых entry. Рассмотреть `CompleteAdding`/`IDisposable` (или отдельный метод `Complete()`) и политику `Count`. Если меняется `ICommandQueue` — согласовать контракт (`Contracts/ICommandQueue.cs`) и обновить моки/тесты.
- **Критерии приёмки:** тест `Receive(c) → Remove(c) → Receive(c)` с проверкой порядка; тест, что удалённые записи не выдаются и не копятся бесконечно (или документировано); тесты на конкурентные `Receive/Take/Remove` (включая стресс-тесты из PR #10); 100% line/branch; `ADR.md`.

#### 3.12 Сериализация исходящих WebSocket-отправок
- **Проблема:** сейчас `WebSocketHandler` отправляет только `CloseOutputAsync` в цикле чтения, поэтому конкурентных `SendAsync` нет. Но при добавлении ответов/ошибок клиенту (задача 3.2) отправка пойдёт из разных мест (поток планировщика игры/ошибки, цикл чтения) — `WebSocket.SendAsync` не допускает параллельных вызовов на одном сокете.
- **Что сделать:** один писатель на соединение: исходящая очередь/канал + отдельный цикл отправки, либо `SemaphoreSlim` вокруг `SendAsync` (с учётом отмены/закрытия). Не блокировать поток планировщика ожиданием сети. Закрытие соединения корректно завершает писателя.
- **Критерии приёмки:** тесты на параллельную отправку нескольких ответов/ошибок в in-memory WebSocket (`PipeStream` в `WebSocketEndpointTests`) без исключений и потерь; 100% line/branch. Может выполняться вместе с 3.2 (тогда отметить в PR, что 3.12 закрыта в рамках 3.2).

## Вне этапа 3 / по договорённости

- **PR #9** (`@bloodherrzz`) — закрыт как дубль очереди.
- **PR #10** (`feature/queue-thread-safety → feature/game-server`, `@bloodherrzz`) — добавляет 5 стресс-тестов очереди (FIFO, блокирующий `Take`, отмена, 4×4 producer/consumer, гонка `Remove` vs `Take`). Ветка сделана от старого `feature/game-server` (до ребейза на main), поэтому GitHub показывает большой дифф; нужно **ребейзнуть на актуальный `feature/game-server`** (или черри-пикнуть `fbbc982`) — после этого PR станет 1 файлом (+131). Тесты проверены локально: с ними 107 тестов проходят. Можно также просто забрать `fbbc982` в PR #8.
- Обновление `README.md`/документации при изменении структуры проекта.
- Ревью PR друг друга.

## Принципы

- Старый код не переписывается — только дополняется.
- Каждая задача закрывается тестами; цель — 100% line/branch.
- Изменения архитектуры фиксируются в `ADR.md`.
- Один PR — одна задача; ветка от актуального `main`.
