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
| 3.2 | Ошибки и ответы клиенту по WebSocket | 🔴 Высокий | ✅ Готово (транспорт — PR #20; рассылка состояния/reconnect/шаги — PR завершения этапа 4) | `@bloodherrzz` | Ответы ok/error доставляются клиенту; невалидный JSON/отсутствие gameId — error-ответ, соединение живо; один писатель. Рассылка состояния через `ConnectionHub`/`GameStateMessage`, reconnect по `clientId` (последнее состояние повторно отправляется при регистрации), `Game.Join` и шаги 4.4 — реализованы и покрыты тестами |
| 3.3 | Жизненный цикл игр и graceful shutdown | 🟡 Средний | ✅ Готово (PR #17; управление играми — PR #24) | `@bloodherrzz` | Файлы PR: **добавлено 0 / изменено 10 / удалено 0** (`GameManager.cs` — атомарный shutdown-gate `CloseForShutdown` без него гонку «создание во время остановки» не закрыть; `GameStatePersistence.cs` — единственное место, где сходятся менеджер, стор и lifetime; `CommandMessageInterpreter.cs` — предсказуемое поведение при shutdown; 3 тестовых файла; `ROADMAP/ADR/HANDOFF/PROMPTS` — документация). Закрыто: `ApplicationStopping` → атомарно закрыть менеджер (gate под `_sync`) → остановить планировщики изъятых игр → сохранить снимок **изъятых** игр → освободить `GameManager` (идемпотентно); сообщение в shutdown-окне игнорируется интерпретатором (`ObjectDisposedException` не роняет соединение); детерминированный race-тест `GetOrCreate` vs `Shutdown` (все созданные игры — в файле, планировщики остановлены). Управление играми (список/удаление/остановка отдельной игры) закрыто в 4.9 (`Games`, `StopGame`) |
| 3.4 | Версионирование и миграция состояния игры | 🟡 Средний | ✅ Готово (PR #16) | `@bloodherrzz` | Файлы: **добавлено 1 / изменено 5 / удалено 0** (новый `StoredValueTests.cs`; `GameStateStore.cs` и `StoredValue.cs` — целевые файлы формата, без их правки версию/устойчивость не ввести; тесты и доки). Сделано: корень `{ "Version": 1, "Games": [...] }`; legacy-массив читается как v0 (миграция); `Games` отсутствует/не массив → понятная ошибка (по ревью — вместо молчаливого пустого состояния); `StoredValue` — устойчивое разрешение типа: `Type.GetType` → fallback по полному имени среди загруженных сборок → понятная ошибка; формат записи не меняется (обратная совместимость v1) |
| 3.5 | Нагрузочные тесты очереди/планировщика/WebSocket | 🟡 Средний | ✅ Готово (закрыто в 4.8, PR #22) | `@bloodherrzz` | `ThroughputTests`: пайплайн-ядро 30 000 сообщений (порог ≥ 10 000 msg/s, зафиксировано ≈ 210 000 msg/s) + отдельный транспортный замер (websocket 1 000 сообщений с ok-ответами, порог ≥ 500 msg/s) — уровни честно разделены, `docs/LOAD_TEST.md` |
| 3.6 | E2E-тест «рестарт сервера продолжает игру» | 🟡 Средний | ✅ Готово (закрыто в 4.8, PR #22) | `@bloodherrzz` | `ServerRestartE2ETests`: WebSocket-команда → shutdown/Save → Load → команда продолжает игру; демо 2 игры/2 клиента; ответы ok читаются до Close; pending-replay — детерминированный тест в `GameQueuePersistenceTests` (#21) |
| 3.7 | Резолв команды **внутри scope игры** (deferred resolve) | 🔴 Высокий | ✅ Готово (PR #14) | `@bloodherrzz` | Файлы: **добавлено 1 / изменено 5 / удалено 0** (новый `ResolveAndExecuteCommand.cs`; `CommandMessageInterpreter.cs` — единственная точка маршрутизации сообщений, замена eager-резолва на отложенный без её правки невозможна; тесты и доки). Сделано: резолв и исполнение на потоке планировщика внутри `game.InScope` — видны game-scope зависимости, root fallback сохранён, ошибка резолва → `CommandFailed` (не роняет соединение); `Game`/scheduler не менялись; +3 теста, 2 адаптированы |
| 3.8 | Потокобезопасный `GameItem` и консистентный snapshot при сохранении | 🔴 Высокий | ✅ Готово (PR #13) | `@bloodherrzz` | Файлы: **добавлено 0 / изменено 5 / удалено 0** (`Game/GameItem.cs` — целевой файл задачи: `Dictionary` → `ConcurrentDictionary`, публичный контракт не менялся; `GameItemTests.cs` — стресс-тест; `ROADMAP/ADR/HANDOFF` — документация). Сделано: `GameItem` потокобезопасен (`ConcurrentDictionary`), `Snapshot()` — независимая копия; стресс-тест 10 потоков (запись/чтение/удаление/снимок) без исключений и порчи; порядок остановки при shutdown — в задаче 3.3, roadmap ссылается на неё |
| 3.9 | Живучесть `CommandScheduler`: restart/Stop/Start, безопасный `CommandFailed`, один исполнитель на игру | 🔴 Высокий | ✅ Готово (PR #11) | `@bloodherrzz` | Файлы: **добавлено 0 / изменено 6 / удалено 0** (`CommandScheduler.cs` — целевой файл задачи, без правки жизненный цикл не исправить; `SpaceBattle.Server.csproj` — только `InternalsVisibleTo`, чтобы `ExecuteNext` стал `internal` без расширения public API; `CommandSchedulerTests.cs` — +6 тестов; `ROADMAP/ADR/HANDOFF` — документация). Сделано: per-run CTS (рестарт после `Stop`), самозачистка `_workerThread` в `RunLoop` (инвариант одного исполнителя), изоляция подписчиков `CommandFailed`, `ExecuteNext` → `internal`, отказ от self-`Join` (вызов `Stop`/`Dispose` из команды планировщика больше не тупик) |
| 3.10 | Жизненный цикл `GameManager`: гонка `Dispose` vs `GetOrCreate` | 🟡 Средний | ✅ Готово (PR #15) | `@bloodherrzz` | Файлы: **добавлено 0 / изменено 5 / удалено 0** (`Application/GameManager.cs` — целевой файл задачи: флаг `_disposed` под `_sync` без него гонку не закрыть; `GameManagerTests.cs` — +2 теста; `ROADMAP/ADR/HANDOFF` — документация). Сделано: `GetOrCreate` после `Dispose` → `ObjectDisposedException`, `Dispose` — снапшот игр + очистка под lock, остановка игр вне lock; гарантия «все `Lazy` в словаре уже развёрнуты» (без лишних `Game` при `Dispose`); тесты: идемпотентность + гоночный без утечек планировщиков |
| 3.11 | Строгая семантика `CommandQueue`: unique entry id, `Remove`/FIFO, `CompleteAdding` | 🟡 Средний | ✅ Готово (закрыто в 4.12, PR #19) | `@bloodherrzz` | Реализовано в задаче 4.12 этапа 4 |
| 3.12 | Сериализация исходящих WebSocket-отправок | 🟡 Средний | ✅ Готово (закрыто в 4.5, PR #20) | `@bloodherrzz` | Один писатель: channel + цикл отправки, дренаж перед Close, сбой отправки отменяет чтение |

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

## Этап 4 — Оставшиеся требования преподавателя (параллельная работа)

> Источник: лекции 1–2 (`ООАиП1.txt`, `ООАиП2.txt`) и замечания преподавателя.
> Этап 4 стартует после мерджа PR #17 (закрывает порядок shutdown из 3.3; после него из 3.3 остаётся только управление играми — задача 4.9).
> Задачи ниже закрывают то, что ещё не реализовано: кванты/real-time, поколения шагов, двусторонний WebSocket/восстановление связи,
> полная сериализация игры и очереди, перенос игры, нагрузочный тест (десятки тысяч сообщений/с), остаток управления играми,
> потокобезопасность root scope, приёмочные тесты расширяемости и двухфазный коммит/журнал транзакций.

### Как работать параллельно (зоны файлов)

| Кто | Проекты / файлы (его зона) | Не трогать без согласования |
|-----|----------------------------|------------------------------|
| `@savagesuka` | `src/SpaceBattle.Contracts/**`, `src/SpaceBattle.Core/**`, `src/SpaceBattle.Game/**`, `src/SpaceBattle.Server/Application/*.cs` **кроме** `Application/Serialization/**` и `Application/CommandQueue.cs` | `Infrastructure/**`, `Application/Serialization/**`, `Application/CommandQueue.cs`, чужие тестовые файлы |
| `@bloodherrzz` | `src/SpaceBattle.Server/Infrastructure/**`, `src/SpaceBattle.Server/Application/Serialization/**`, `src/SpaceBattle.Server/Application/CommandQueue.cs` | `Contracts/**`, `Core/**`, `Game/**`, `Server/Application/*.cs` (кроме своей зоны), чужие тестовые файлы |

Правила, чтобы не мешать друг другу:
- **Один PR = одна задача 4.x**; ветка от актуального `main`: `feature/4.x-<кратко>`; в описании PR — номер задачи, статистика `добавлено/изменено/удалено`, что проверено. CI обязан быть зелёным (100% line/branch).
- **Новые тесты — в новых файлах** с префиксом по задаче: например, `GameQuantumTests.cs`, `RealtimeRoundTests.cs`, `StepGenerationTests.cs`, `WebSocketProtocolTests.cs`, `GameMigrationTests.cs`, `ThroughputTests.cs`. Не редактируй тестовые файлы чужой зоны.
- **Чужие файлы — только через договорённость/issue или маленький отдельный PR владельцу зоны.** Общие контракты (интерфейсы/DTO) сначала добавляй в **новый** файл в своей зоне и ссылайся на него.
- **Точки стыковки, которые нужно согласовать до старта:**
  - (а) `Game` API шага/агентов (4.3 — `@savagesuka`, использует 4.4 — `@bloodherrzz`);
  - (б) интерфейсы связи runtime ↔ WebSocket (например, `IGameBroadcaster`/`IPlayerInput` — новый файл в `Contracts`/`Application` зоны `@savagesuka`, реализация — в `Infrastructure` зоны `@bloodherrzz`);
  - (в) формат сообщений/ответов — `Application/Serialization` зоны `@bloodherrzz`.
- **Документация:** каждый PR добавляет запись в `ADR.md` с датой и обновляет строку своей задачи в `ROADMAP.md`; в `PROMPTS.md` фиксируй промпты (требование преподавателя — «все промпты»). При конфликте в `ADR.md` оставляй обе секции.
- **Старый код не переписывать без необходимости, файлы не удалять**; минимизировать изменения существующих файлов и обосновывать их в ROADMAP/ADR.
- Тесты без флейков (ожидание условия с таймаутом, без жёстких sleep-проверок); `dotnet format --verify-no-changes`.

### Задачи этапа 4

| # | Задача | Исполнитель | Приоритет | Зависимости | Файлы / зона |
|---|--------|-------------|-----------|-------------|--------------|
| 4.1 | Квантовый планировщик: справедливые кванты времени, неблокирующий endpoint, «живые» игры без пользователя | `@savagesuka` | 🔴 Высокий | — | ✅ Готово (PR #24). Файлы: **A=3 / M=0 / D=0** (`Application/QuantumParticipant.cs`, `Application/GameQuantumScheduler.cs`, `GameQuantumSchedulerTests.cs`). Round-robin кванты (`commandsPerQuantum` на участника), неблокирующие `TryTake`, idle-команда при пустой очереди, фоновый цикл с настраиваемой задержкой, безопасное исполнение (`LastError`), Start/Stop/Dispose |
| 4.2 | Real-time раунды: рассылка состояния, ожидание ответов всех агентов (Receiver readiness), преимущество до 10 тиков, таймаут/остановка/уничтожение, цикл ~50 мс | `@savagesuka` | 🔴 Высокий | 4.1 (можно параллельно) | ✅ Готово (PR #24). Файлы: **A=3 / M=0 / D=0** (`Contracts/IGameStateBroadcaster.cs`, `Application/RealTimeRound.cs`, `RealTimeRoundTests.cs`). Раунд: broadcast состояния со шагом/снимком → ожидание ответов всех агентов через `Game.TryAcceptStep`/`AllAgentsAcceptedStep`; первый ответивший получает до `maxAdvantageTicks` тиков через `advantageTickFactory`; таймаут → `RoundOutcome.TimedOut` (игра не двигается, вызывающий решает пауза/уничтожение); успех → `AdvanceStep`. Реализация состояния/reconnect — 4.5 |
| 4.3 | API шага/агентов в `Game` (контракт для поколений) — сделать первым, маленькая | `@savagesuka` | 🔴 Высокий | — | ✅ Готово (PR #24). Файлы: **A=1 / M=1 / D=0** (`Application/Game.cs`, `GameStepTests.cs`). API для `@bloodherrzz` (4.4): `long CurrentStep` (старт 0), `IReadOnlyCollection<string> Agents`, `RegisterAgent(string)`, `bool TryAcceptStep(string playerId, long step)` (только текущий шаг и зарегистрированный агент, один раз на шаг), `bool AllAgentsAcceptedStep`, `void AdvanceStep()` (инкремент + сброс принятых), всё под lock |
| 4.4 | Поколения/шаги сообщений: `Step`/`PlayerId`, отклонение старых/будущих/дублей | `@bloodherrzz` | 🔴 Высокий | 4.3 (контракт) | ✅ Готово (PR завершения этапа 4). `CommandMessage` — опциональные `Id`/`PlayerId`/`Step` (старый формат совместим), `CommandMessageSerializer` читает/пишет поля; `IGameStepCoordinator` + `GameRuntime` (Join/AcceptResponse); интерпретатор: `Game.Join`, обязательная пара `Step`+`PlayerId`, отклонение старого/будущего/дубля/незарегистрированного агента через `AcceptResponse` → error-ответ, команда не исполняется; `GameRuntimeTests`/`CommandMessageInterpreterTests`/`CommandMessageSerializerTests` |
| 4.5 | Двусторонний WebSocket: ответы/ошибки, рассылка состояния, reconnect/восстановление, лимит подключений, один outbound-writer | `@bloodherrzz` | 🔴 Высокий | 4.4 (формат); транспорт можно начинать сразу | ✅ Готово (транспорт — PR #20, рассылка/reconnect — PR завершения этапа 4). Файлы PR #20: **добавлено 7 / изменено 7 / удалено 0** (новые `ResponseMessage.cs`, `ResponseMessageSerializer.cs`, `IResponsePublisher.cs`, `RespondingCommand.cs`, `ChannelResponsePublisher.cs`, `ConnectionRegistry.cs`, `WebSocketProtocolTests.cs`; правки `WebSocketHandler`, `WebSocketEndpoint`, `CommandMessageInterpreter`, доки). Транспорт: протокол ok/error, один писатель (channel + цикл, дренаж перед Close, сбой отправки отменяет чтение), `clientId`/лимиты/429. Добавлено: `GameStateMessage`/`GameStateMessageSerializer`/`IConnectionSink`, `ConnectionHub` (последнее состояние на игру, повторная отправка при reconnect), `ConnectionHubGameStateBroadcaster`, регистрация/снятие соединения в `WebSocketHandler`, провод в `GameRuntime`/`CreateApplication`; тесты `ConnectionHubTests`, `WebSocketEndpointTests` |
| 4.6 | Полная сериализация игры и очереди: pending-сообщения/команды, UUID, macro refs, scope/config при загрузке | `@bloodherrzz` | 🔴 Высокий | 4.5/4.4 (формат); модель снимка можно начинать сразу | ✅ Готово (v2 — PR #21, v3 — PR завершения этапа 4). Файлы PR #21: **добавлено 3 / изменено 11 / удалено 0** (новые `IOriginAwareCommandQueue.cs`, `OriginAwareQueue.cs`, `GameQueuePersistenceTests.cs`; правки `CommandQueue.cs`, `GameSnapshot`/`GameStateStore`/`GameStatePersistence`, интерпретатор, endpoint, тест версии, доки). Добавлено в v3: `PersistedQueue`/`PersistedCommand` (`Commands: {uuid → ...}`, `Queue: [uuid...]`, `Id`/`Command`/`ObjectId`/`Args`/`Commands`-ссылки для макросов), `Config` в снимке, восстановление config/регистраций scope через `Game.LoadConfiguration`, `Capture/Restore` (state + config + очередь), чтение v1/v2/v3, тесты roundtrip/макроса/окна доставки. Ограничение: pending без origin (прямые legacy-команды) не сериализуются, макрос хранит и Args, и дочерние UUID |
| 4.7 | Перенос игры между потоками/серверами: stop-serialize-transfer-start (или hot), спец. поток для сообщений перенесённой игры, cross-thread/устаревшие поколения | `@bloodherrzz` | 🟡 Средний | 4.6, 4.3/4.4 | ✅ Готово (PR завершения этапа 4). Новые `GameMigrationService.cs`, `PersistedQueue.cs`, `GameMigrationTests.cs`; правки `GameManager.DetachGame` (`GameCreated`, `startPerGameSchedulers`), `GameStatePersistence.Capture/Restore`, `Game` (`Journal`, config). Вариант stop-serialize-transfer-start: выделенный worker-поток с `BlockingCollection` извлекает игру из источника, снимает снимок v3, останавливает источник, восстанавливает state/config/pending в целевом менеджере (через `GameStatePersistence.Restore`), запоминает маршрут; `Post` ставит сообщения в очередь этого же потока и передаёт целевому интерпретатору (без прямых связей потоков/дедлоков). Тесты: перенос состояния+очереди, pending не теряются/не дублируются, cross-thread сообщения идут через выделенный поток, устаревший `Step` отклоняется координатором; варианты hot vs stop-the-world — в ADR |
| 4.8 | Нагрузочный тест throughput (десятки тысяч сообщений/с) + E2E «игра/рестарт через WebSocket» + финальный демо-сценарий | `@bloodherrzz` | 🟡 Средний | 4.5/4.6 для e2e; нагрузочную часть по очереди/планировщику можно сразу | ✅ Готово (PR #22, от main с #19–#21). Файлы: **добавлено 3 / изменено 4 / удалено 0** (новые `ThroughputTests.cs` — ядро 30k ≥ 10k msg/s (зафиксировано ≈ 210k) + транспорт 1k с ok-ответами ≥ 500 msg/s — уровни честно разделены; `ServerRestartE2ETests.cs` — рестарт продолжает игру, ответы читаются до Close + демо 2 игры/2 клиента; `docs/LOAD_TEST.md` — методика/результаты/что покрывает каждый сценарий; 4 дока: ADR/ROADMAP/COMPLIANCE/PROMPTS). Продакшн-код не менялся |
| 4.9 | Остаток 3.3: управление играми (список/удаление/остановка отдельной игры) | `@savagesuka` | 🟡 Средний | PR #17 в main | ✅ Готово (PR #24). Файлы: **A=1 / M=1 / D=0** (`Application/GameManager.cs`, `GameManagerLifecycleTests.cs`). `StopGame(id)`: под lock удаляет игру, вне lock `Dispose` (планировщик остановлен); неизвестный id → `false`; после `Dispose` менеджера → `ObjectDisposedException`; повторный `GetOrCreate(id)` создаёт новую игру; `Games` — список |
| 4.10 | Потокобезопасность root Scope/IoC: аудит + стресс-тесты | `@savagesuka` | 🟡 Средний | — | ✅ Готово (PR #24). Файлы: **A=1 / M=0 / D=0** (`IocConcurrencyTests.cs`). Аудит: `IocScope` на `ConcurrentDictionary`, `Scopes.Current` на `AsyncLocal` — исправлений не потребовалось; стресс-тесты параллельных `Ioc.Register`/`Resolve` в root, `Scopes.New`/`Current.Set` в Parallel и async-потоках; зафиксировано в ADR |
| 4.11 | Приёмочные тесты расширяемости правил без изменения кода (конфиг/IoC: новая команда/правило/макрокоманда) | `@savagesuka` | 🟡 Средний | — | ✅ Готово (PR #24). Файлы: **A=1 / M=0 / D=0** (`ExtensibilityTests.cs`). Тесты: новая команда/правило через `IoC.Register` + конфиг `*.config` исполняется через `Macro.Create` без правки существующих команд; новый интерфейс адаптера генерируется/резолвится через штатный `RegisterIoCDependencyAdapterFactory` без изменения генератора |
| 4.12 | Строгая семантика `CommandQueue` (3.11): unique entry id, `Remove`/FIFO, `CompleteAdding`/`Dispose` | `@bloodherrzz` | 🟡 Средний | — | ✅ Готово (PR #19). Файлы: **добавлено 1 / изменено 5 / удалено 0** (новый `CommandQueueStrictSemanticsTests.cs`; `Application/CommandQueue.cs` — целевой файл задачи: entry-модель `{Id, Command}` с `_live: ConcurrentDictionary<long, QueueEntry>`, без правки невозможно — это внутренности очереди; `CommandQueueTests.cs` — единственный тест старой дедупликации адаптирован под предписанную семантику «уникальная запись на каждый Receive»; доки). Сделано: уникальный `sequenceId` на каждый `Receive`, атомарный захват по Id из `_live` (O(1) `Count`, нет утечек), `Remove` по ссылке гасит все записи, FIFO не искажается после `Remove`, `Complete()`/`Dispose()` для graceful stop; контракт `Contracts/ICommandQueue` не менялся |
| 4.13 | Двухфазный коммит / журнал транзакций для составных команд и очереди (расширение транзакционности #12) | `@savagesuka` | 🟡 Средний | — | ✅ Готово (PR #24; интеграция в scope игры — PR завершения этапа 4). Файлы: **A=3 / M=0 / D=0** (`Core/Commands/TransactionJournal.cs`, `Core/Commands/TwoPhaseCommitCommand.cs`, `TwoPhaseCommitTests.cs`). `TransactionJournal` (Prepare/Begin → Committed/RolledBack, `RecoverPrepared`, восстановление снимков с агрегацией ошибок отката) + `TwoPhaseCommitCommand` (журнал → execute → commit; при ошибке rollback и проброс исходной/агрегированной ошибки). `Game.Journal` зарегистрирован в scope игры (`"Game.Journal"`), `Macro.Create`/`Commands.Macro` используют `TwoPhaseCommitCommand`, если журнал доступен (иначе fallback `TransactionalCommand` #12); журнал in-memory |

### План параллельного старта
- **`@savagesuka` сразу:** 4.3 (контракт шага — первым, 30–60 мин), 4.1, 4.2, 4.9, 4.10, 4.11, 4.13. После 4.3 — сообщить `@bloodherrzz`/зафиксировать сигнатуры в issue, чтобы та стартовала 4.4.
- **`@bloodherrzz` сразу:** 4.12 (очередь), транспортная часть 4.5 (outbound-writer/reconnect/лимиты), модель снимка очереди для 4.6, нагрузочная часть 4.8 (по очереди/планировщику). 4.4 — после контракта 4.3; 4.7 — после 4.6; e2e в 4.8 — после 4.5/4.6.
- **Не пересекаются по файлам** (см. таблицу зон). Если для задачи нужна правка в чужой зоне — сначала issue/сообщение владельцу, не смешивать в своём PR.
- **Статус на 2026-12-20:** задачи `@savagesuka` 4.1, 4.2, 4.3, 4.9, 4.10, 4.11, 4.13 реализованы в PR #24 (100% line/branch). Для 4.4 (`@bloodherrzz`) готов контракт `Game`: `CurrentStep`, `Agents`, `RegisterAgent`, `TryAcceptStep(playerId, step)`, `AllAgentsAcceptedStep`, `AdvanceStep`; для рассылки состояния — `IGameStateBroadcaster` (реализовать в Infrastructure).
- **Статус на 2026-12-22:** все задачи этапа 4 закрыты (PR #19–#22, #24 и PR завершения этапа 4 на ветке `feature/requirements-completion`): runtime real-time/кванты/рассылка/reconnect, шаги 4.4, формат v3 с config/scope/UUID/macro-ссылками и окном доставки, перенос игры на выделенном потоке, интеграция журнала 2PC в scope игры. Event Storming по решению пользователя не трогаем (обсуждение позже).

### Детали задач этапа 4

#### 4.1 Квантовый планировщик и «живые» игры без пользователя
- **Требование:** `ООАиП2.txt:17-20,31` — несколько потоков/планировщиков, кванты времени; очереди не должны быть полными, чтобы endpoint работал без задержек; если очередь пуста, но есть хотя бы одна игра — она не должна засыпать (сообщения/действия, которые проигрываются без пользователя); процессор не должен работать вхолостую.
- **Что сделать:** ввести/переработать планировщик квантов: игры получают кванты по fair-политике; запись команд из endpoint/других потоков неблокирующая; для активной игры с пустой очередью — idle/автономный тик (настраиваемые «фоновые» команды/сообщения); целевой цикл кванта ~50 мс (настраиваемый); без busy-wait.
- **Критерии:** тесты с 2+ играми (никто не голодает, кванты чередуются/справедливы); endpoint/писатель не блокируется; пустая очередь активной игры получает idle-тик; нет холостого CPU-цикла; тесты детерминированные (настраиваемый квант/таймауты); 100% line/branch; `ADR.md`.

#### 4.2 Real-time раунды с агентами: кворум, 10 тиков, таймаут
- **Требование:** `ООАиП2.txt:32-33` — 2 игрока одновременно выполняют ход; рассылаем всем состояние, ждём ответы; пока все не пришлют ответ — квант игре не выделяется; первый ответивший получает преимущество до 10 тиков; если после 10 тиков ответа нет — остановка обработки игры и ожидание до ответа (флажок в Execute) или уничтожение игры; целевой цикл ~50 мс; Receiver/готовность решает, выделять ли квант.
- **Что сделать:** реализовать `Receiver`/готовность и раундовый цикл: рассылка состояния через абстракцию (реализация транспорта — 4.5 `@bloodherrzz`), сбор ответов агентов, переход к следующему шагу только при кворуме, до 10 тиков преимущества первому ответившему, таймаут/пауза/уничтожение по ADR.
- **Критерии:** тесты-симуляции: все ответили → шаг; один молчит → квант не выделяется, по таймауту пауза/остановка/уничтожение; быстрый игрок получает до 10 тиков; `Receiver` возвращает готовность; цикл ~50 мс настраиваемый; 100%; `ADR.md` (включая выбранную политику таймаута).

#### 4.3 API шага/агентов в `Game` (контракт для 4.4)
- **Требование:** `ООАиП2.txt:34` — поколения/номер шага; фиксировать номер шага при рассылке; проверять, что сообщение от актуального шага (текущий 100, пришло для 90 → отклонить).
- **Что сделать:** добавить в `Game` (зона `@savagesuka`) состояние шага и агентов: текущий шаг, ожидаемые шаги по агентам, методы вида `long CurrentStep`, `bool TryAcceptStep(string playerId, long step)`, `void AdvanceStep()` (точные сигнатуры согласовать в issue с `@bloodherrzz` до реализации 4.4). Не трогать `Application/Serialization/**`.
- **Критерии:** API + тесты на принятие/отклонение (старый/будущий/дубль); 100%; короткая запись в `ADR.md` о контракте; сообщить сигнатуры `@bloodherrzz`.

#### 4.4 Поколения/шаги сообщений
- **Требование:** `ООАиП2.txt:34` — сообщения приходят с задержкой/не ровно; проверять номер шага, отклонять устаревшие; дубли/ошибки агентов не ломают игру.
- **Что сделать:** добавить в `CommandMessage`/протокол поля шага и игрока (`Step`, `PlayerId`; при необходимости `MessageId`), обратная совместимость со старыми сообщениями/тестами (описать в ADR); в интерпретаторе/обработчике проверять шаг через API из 4.3; отклонённые сообщения не исполняются, не роняют соединение (ответ/ошибка — в рамках 4.5).
- **Критерии:** тесты: актуальный шаг → исполнено; старый/будущий/дубль → отклонено; отсутствие шага/старый формат — по выбранной политике; 100%; `ADR.md`.

#### 4.5 Двусторонний WebSocket: ответы, рассылка состояния, reconnect, лимиты
- **Требование:** `ООАиП2.txt:24-27,46` — EndPoint двусторонний; перед запросом/по ходу отправлять агенту состояние игрового поля; при обрыве связи уметь восстанавливать и помнить, кому что отправлялось; ограничивать количество подключений от одного пользователя.
- **Что сделать:** ответы/ошибки на сообщения (ok/error), рассылка состояния игр агентам (через интерфейс из зоны `@savagesuka`, см. 4.2), reconnect/восстановление подписки с учётом шага/идентификатора клиента (не терять/не дублировать критичное), лимит активных подключений на пользователя, один писатель на сокет (outbound queue/channel + отдельный цикл отправки или `SemaphoreSlim` вокруг `SendAsync` без блокировки планировщика). Закрывает 3.2 и 3.12.
- **Критерии:** тесты in-memory WebSocket (`PipeStream`): ответы на валидные сообщения, ошибки исполнения/резолва доходят до клиента, невалидный JSON/неизвестная команда не рвут соединение; параллельная отправка без исключений/потерь; reconnect-сценарий; лимит подключений; 100%; `ADR.md`.

#### 4.6 Полная сериализация игры и очереди
- **Требование:** `ООАиП2.txt:38-61` — сохранять состояние игры и очередь сообщений/команд, которые ещё не дошли; команды как `{id uuid, command, object id}`, макросы `{id, command:"Commands.Macro", commands:[uuid...]}`, `queue:[uuid...]`; несериализуемые scope/IoC пересоздаются; при десериализации заново инициализировать Scope/конфиг игры; продумать окно доставки сообщений (двойной интервал/ожидание).
- **Что сделать:** расширить персистентность: снимок GameItem + pending-очередь игры (с UUID и ссылками на макросы/объекты), метаданные для пересоздания scope/config; формат версионировать (v2 + миграция v1, если нужно); восстановление очереди и исполнение команд в правильном scope/порядке; окно доставки/поведение с сообщениями после сохранения описать в ADR.
- **Критерии:** roundtrip состояния + очереди (включая макросы/несколько команд), Load восстанавливает очередь и исполняет; миграция старого формата; тесты на «сообщения пришли после сохранения»/окно доставки; 100%; `ADR.md`.

#### 4.7 Перенос игры между потоками/серверами
- **Требование:** `ООАиП2.txt:35,38-45` — перенос игры (горячий или stop-serialize-transfer-start); потоки напрямую не соединены; выделить специальный поток/маршрут для сообщений в перенесённые игры; тест на cross-thread/устаревшие поколения; «показать, какие есть варианты» в ADR.
- **Что сделать:** реализовать перенос игры (снимок → восстановление на новом GameManager/«сервере»/потоке), маршрутизацию сообщений к перенесённой игре через отдельный поток/очередь без дедлоков, сохранение pending-команд; описать варианты (stop-the-world vs dedicated thread) в ADR.
- **Критерии:** тест: состояние + очередь переносятся, игра продолжает принимать команды на новом месте; pending-команды не теряются/не дублируются; cross-thread сообщения со старым поколением отклоняются; нет дедлоков/блокировки потоков; 100%; `ADR.md` с вариантами.

#### 4.8 Нагрузочный тест throughput + E2E
- **Требование:** `ООАиП2.txt:28` — показать количество обрабатываемых сообщений в секунду (синтетический тест), желательно десятки тысяч, иначе могут не принять; плюс E2E «рестарт сервера продолжает игру» (3.6).
- **Что сделать:** синтетический нагрузочный тест/бенчмарк (WebSocket/интерпретатор/очередь/планировщик) с документированным результатом msg/s (цель — десятки тысяч или обоснование на имеющемся железе); E2E-тест: WebSocket-команды меняют игру → shutdown/Save → новый экземпляр/Load → команда продолжает игру; финальный демо-сценарий (2 игры/клиенты) и раздел запуска/результатов в README/HANDOFF/`docs/LOAD_TEST.md`.
- **Критерии:** тесты стабильны (тяжёлые — отдельная категория/скрипт с инструкцией запуска, не ломают обычный CI по времени), результат msg/s зафиксирован; e2e проходит; 100% для затрагиваемого продакшн-кода; обновлены docs.

#### 4.9 Остаток 3.3: управление играми
- **Что сделать:** список игр, удаление/остановка отдельной игры (планировщик остановлен, очередь больше не исполняет, повторное создание с тем же id — по ADR), потокобезопасно с учётом `CloseForShutdown`/lock из PR #15/#17.
- **Критерии:** тесты на список/удаление/остановку, отсутствие «утёкших» планировщиков, 100%; `ADR.md` при изменении контракта.

#### 4.10 Потокобезопасность root Scope/IoC
- **Требование:** `ООАиП2.txt:85` — root-скоуп должен быть потоко-безопасным (и это не всё решение проблемы).
- **Что сделать:** аудит `Ioc`/`IocScope`/`Scopes.New/Current.Set/Register` под конкурентной нагрузкой; исправить найденные гонки; стресс-тесты параллельных регистраций/резолвов/создания scope; зафиксировать ограничения (например, регистрация в root во время работы игр) в ADR.
- **Критерии:** стресс-тесты без исключений/порчи; 100%; `ADR.md`.

#### 4.11 Приёмочные тесты расширяемости правил без изменения кода
- **Требование:** `ООАиП1.txt:23,224-227` — старый код не переписывается; новые требования (например, «скорость меньше скорости корабля», «корабли отскакивают» и т.п.) реализуются расширением через IoC/конфиг/новые классы, а не правкой существующих команд/адаптеров.
- **Что сделать:** добавить приёмочные тесты-примеры: новая команда/правило/макрокоманда подключается через регистрацию в IoC/config без изменения `MoveCommand`/адаптеров; изменение поведения (лимит скорости/отскок/доп. проверка) — новым расширением; показать в README/ADR.
- **Критерии:** тесты проходят, существующие классы не переписаны, 100%; `ADR.md`/README.

#### 4.12 Строгая семантика `CommandQueue` (3.11)
- **Требование:** см. 3.11 — уникальный entry id (`sequenceId`) на каждый `Receive`, `Remove`/FIFO без перестановки при `Receive → Remove → Receive`, `CompleteAdding`/`Dispose` (или `Complete()`) для graceful stop, политика `Count`.
- **Что сделать:** реализовать в `Application/CommandQueue.cs` (зона `@bloodherrzz`); при изменении `ICommandQueue` — согласовать контракт с `@savagesuka`.
- **Критерии:** тест порядка `Receive → Remove → Receive`; удалённые записи не выдаются/не копятся; стресс-тесты `Receive/Take/Remove`; 100%; `ADR.md`.

#### 4.13 Двухфазный коммит / журнал транзакций для составных команд и очереди
- **Требование:** `ООАиП2.txt:89-94` — составная команда/движение может выполнить часть операций и упасть; нужна транзакционность (в лекции — двухфазный коммит). Сейчас #12 делает snapshot/restore для макрокоманд; это покрывает базовый случай, но не внешние эффекты/очередь/журнал.
- **Что сделать:** расширить транзакционность до явного двухфазного коммита/журнала: prepare/commit/rollback для составных команд и связанных изменений очереди/состояния; при ошибке — откат/компенсация; сохранить обратную совместимость `TransactionalCommand`/`MacroCommandFactory`; описать соответствие лекционному 2PC и ограничения в ADR.
- **Критерии:** тесты: успешный commit, ошибка в prepare/commit → rollback/агрегированная ошибка, журнал/повтор после сбоя; 100%; `ADR.md`.

## Принципы

- Старый код не переписывается — только дополняется.
- Аудит соблюдения требования «добавлять, а не переписывать» (статистика A/M/D, изменённые файлы фундамента, правила) — в `docs/COMPLIANCE.md`.
- Каждая задача закрывается тестами; цель — 100% line/branch.
- Изменения архитектуры фиксируются в `ADR.md`.
- Один PR — одна задача; ветка от актуального `main`.
