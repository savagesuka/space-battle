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
| 3.1 | Транзакционность макрокоманд (rollback при ошибке) | 🔴 Высокий | ⏳ Ожидает | `@bloodherrzz` | `Core/Commands/MacroCommand.cs`, `Game/Rules/*`, `tests/SpaceBattle.Tests/MacroCommandTests.cs` |
| 3.2 | Ошибки и ответы клиенту по WebSocket | 🔴 Высокий | ⏳ Ожидает | `@bloodherrzz` | `Application/CommandScheduler.cs`, `Application/Serialization/*`, `Infrastructure/WebSocketHandler.cs`, `WebSocketEndpointTests.cs` |
| 3.3 | Жизненный цикл игр и graceful shutdown | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `Application/Game.cs`, `Application/GameManager.cs`, `Infrastructure/WebSocketEndpoint.cs` (host), `Infrastructure/Persistence/*` |
| 3.4 | Версионирование и миграция состояния игры | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `Infrastructure/Persistence/*`, `GameItemTests`/`GameStateStoreTests`/`GameStatePersistenceTests` |
| 3.5 | Нагрузочные тесты очереди/планировщика/WebSocket | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `tests/SpaceBattle.Tests/*` (новые файлы или категория тестов) |
| 3.6 | E2E-тест «рестарт сервера продолжает игру» | 🟡 Средний | ⏳ Ожидает | `@bloodherrzz` | `tests/SpaceBattle.Tests/*` (in-memory WebSocket / temp state file) |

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

## Вне этапа 3 / по договорённости

- **PR #9** (`feature/thread-safe-command-queue`, `@bloodherrzz`) — дублирует очередь из PR #8. Закрыть как дубль; тесты-стресс-кейсы забрать в PR #8 или отдельным PR (см. задачу 3.5).
- Обновление `README.md`/документации при изменении структуры проекта.
- Ревью PR друг друга.

## Принципы

- Старый код не переписывается — только дополняется.
- Каждая задача закрывается тестами; цель — 100% line/branch.
- Изменения архитектуры фиксируются в `ADR.md`.
- Один PR — одна задача; ветка от актуального `main`.
