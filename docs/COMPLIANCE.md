# Compliance: «добавлять, а не переписывать» (требование преподавателя)

Этот файл отслеживает фактическую статистику изменений каждого PR от @bloodherrzz
(измерено `git diff --name-status origin/main...HEAD` в момент создания ветки; для вмерженных PR —
относительно merge-base на момент мерджа). Цифры не выдуманы — только измеренные.

## Правило

- Новые файлы/классы/интерфейсы/обёртки добавляются как **новые** файлы.
- Правки существующих файлов — минимальные и обоснованные (обоснование в колонке и/или ADR).
- Файлы **не удаляются** (D=0 в каждом PR).
- Публичные API этапа 1 не ломаются: старые вызовы работают, новые возможности — через перегрузки/интерфейсы.

## PRs @bloodherrzz

| PR | Задача(и) | Добавлено | Изменено | Удалено | Обоснование правок существующих файлов |
|----|-----------|-----------|----------|---------|---------------------------------------|
| #11 | 3.9 | 0 | 6 | 0 | `CommandScheduler.cs` — целевой файл задачи (жизненный цикл не исправить без правки); `SpaceBattle.Server.csproj` — только `InternalsVisibleTo`, чтобы `ExecuteNext` стал `internal` без расширения public API; тесты и доки |
| #12 | 3.1 | 1 | 6 | 0 | Новый `TransactionalCommand.cs`; `MacroCommandFactory.cs` + `RegisterIoCDependencyMacroCommandFactory.cs` — единственные точки, где известен `IGameItem` (ADR: транзакционность всех путей); тесты и доки |
| #13 | 3.8 | 0 | 5 | 0 | `Game/GameItem.cs` — целевой файл задачи: `Dictionary` → `ConcurrentDictionary`, публичный контракт не менялся (ADR); тесты и доки |
| #14 | 3.7 | 1 | 5 | 0 | Новый `ResolveAndExecuteCommand.cs`; `CommandMessageInterpreter.cs` — единственная точка маршрутизации, замена eager-резолва на отложенный (ADR); тесты и доки |
| #15 | 3.10 | 0 | 5 | 0 | `Application/GameManager.cs` — целевой файл задачи: `_disposed` под `_sync`, без него гонку не закрыть (ADR); тесты и доки |
| #16 | 3.4 | 1 | 5 | 0 | Новый `StoredValueTests.cs`; `GameStateStore.cs` + `StoredValue.cs` — целевые файлы формата (ADR: версионирование + устойчивое разрешение типа); тесты и доки |
| #17 | 3.3 частично | 0 | 10 | 0 | `GameManager.cs` — атомарный shutdown-gate; `GameStatePersistence.cs` — единственное место, где сходятся менеджер, стор и lifetime; `CommandMessageInterpreter.cs` — предсказуемость при shutdown; тесты и доки |
| **#19–#22** | 4.12 / 4.5 / 4.6 / 4.8 | — | — | — | **Закрыты как консолидированные** — ревью выявило конфликты между ними (две несовместимые реализации `CommandQueue`, гонка origin, утечки). Их содержимое вошло в единый согласованный PR (см. ниже), секции ADR сохранены |

## Консолидированный PR (закрывает #19/#20/#21/#22)

**Добавлено 15 / изменено 15 / удалено 0** — фактический `git diff --name-status` на момент ветки.

### Новые файлы (15)

| Файл | Зона | Зачем |
|------|------|-------|
| `Application/IOriginAwareCommandQueue.cs` | Application (зона задачи) | Интерфейс вместо жёстких кастов `(CommandQueue)game.Queue` |
| `Application/OriginAwareQueue.cs` | Application (зона задачи) | Статический helper с безопасным fallback для очереди без интерфейса |
| `Serialization/ResponseMessage.cs` | Serialization | DTO ответа ok/error |
| `Serialization/ResponseMessageSerializer.cs` | Serialization | JSON-сериализация ответа |
| `Serialization/IResponsePublisher.cs` | Serialization | Порт публикации (планировщик не ждёт сеть) |
| `Serialization/RespondingCommand.cs` | Serialization | Обёртка: ok/error клиенту + rethrow в `CommandFailed` |
| `Infrastructure/ChannelResponsePublisher.cs` | Infrastructure | Адаптер: channel → `IResponsePublisher` |
| `Infrastructure/ConnectionRegistry.cs` | Infrastructure | Лимит подключений на `clientId` (lock, нулевые ключи удаляются) |
| `tests/CommandQueueStrictSemanticsTests.cs` | tests | FIFO, Complete/Dispose, re-receive после Remove |
| `tests/GameQueuePersistenceTests.cs` | tests | Origins FIFO, double-origin, стресс без утечек, shutdown→save→load→replay |
| `tests/WebSocketProtocolTests.cs` | tests | Ответы ok/error, соединение живо, лимиты/429, 50 сообщений через один писатель |
| `tests/OriginAwareQueueTests.cs` | tests | Fallback (Moq), реестр (лимит/429/accept-failure/zero-key/конкурентность), send-failure сокета |
| `tests/ServerRestartE2ETests.cs` | tests | E2E рестарт + демо 2 игры/2 клиента |
| `tests/ThroughputTests.cs` | tests | Ядро 30k ≥ 10k msg/s + транспорт 1k ≥ 500 msg/s |
| `docs/LOAD_TEST.md` | docs | Методика, зафиксированные результаты, честное разделение уровней |

### Изменённые файлы (15) — каждый обоснован

| Файл | Почему без правки нельзя |
|------|--------------------------|
| `Application/CommandQueue.cs` | Целевой файл задач 4.12/4.6: единая entry-модель `{Id, Command, Origin}`, `_live`-словарь без утечек, O(1) `Count`, `Complete()`/`Dispose()` — другие решения затрагивают только его внутренности (ADR «Консолидация…») |
| `Serialization/CommandMessageInterpreter.cs` | Единственная точка маршрутизации: publisher-перегрузка + origin-aware постановка через `OriginAwareQueue` (без кастов) — старый `Interpret(message)` сохранён как перегрузка |
| `Infrastructure/WebSocketHandler.cs` | Единственная точка чтения сокета: один писатель (channel + цикл), при сбое отправки отмена чтения (без зависаний) — это поведение нельзя добавить извне (ADR «Двусторонний WebSocket…») |
| `Infrastructure/WebSocketEndpoint.cs` | Точка приёма соединений: `clientId`/лимиты/429, освобождение слота при упавшем Accept, провод интерпретатора в персистентность |
| `Infrastructure/Persistence/GameSnapshot.cs` | Целевой файл формата 4.6: `Pending` — снимок очереди |
| `Infrastructure/Persistence/GameStateStore.cs` | Целевой файл формата 4.6: версия v2, миграция v1, `Undefined` → null |
| `Infrastructure/Persistence/GameStatePersistence.cs` | Единственное место, где менеджер, стор, lifetime и интерпретатор сходятся: сохранение/переигрывание pending через `OriginAwareQueue.SnapshotOrigins` (без кастов) |
| `tests/CommandQueueTests.cs` | **Один** тест старой дедупликации адаптирован под предписанную задачей 4.12 семантику «уникальная запись на каждый Receive» — обосновано самой задачей |
| `tests/GameStateStoreTests.cs` | **Один** ассерт версии обновлён 1→2 — обосновано сменой формата (4.6) |
| `docs/ADR.md` | Требование: архитектурные решения с датой (5 секций: 4.12, 4.5, 4.6, 4.8 + консолидация; секции от #19–#22 сохранены) |
| `docs/ROADMAP.md` | Требование: честные статусы, статистика, остатки |
| `docs/HANDOFF.md` | Требование: актуализация описания потока и ограничений |
| `docs/PROMPTS.md` | Требование преподавателя: все промпты для защиты |
| `docs/LOAD_TEST.md` | Методика и зафиксированные результаты (добавлен как новый файл, отредактирован при консолидации) |

## Кумулятивная сводка (все PR @bloodherrzz)

| Метрика | Значение |
|---------|----------|
| PR создано | 10 (#11, #12, #13, #14, #15, #16, #17 + консолидированный) |
| PR вмержено | 7 (#11–#17) |
| PR закрыты как консолидированные | 4 (#19–#22, вошли в один согласованный PR) |
| Новых файлов суммарно | 17 |
| Изменённых файлов суммарно | 58 |
| Удалено файлов | **0** (во всех PR) |

## Оговорки

- Цифры для #11–#17 зафиксированы в момент создания каждой ветки (merge-base относительно `main` на тот момент); консолидированный PR — относительно `c4ac2af` (актуальный `main`).
- `tests/CommandQueueTests.cs` и `tests/GameStateStoreTests.cs` — единственные тестовые файлы @savagesuka, которые пришлось править (по одной адаптации каждый), оба случая обоснованы в ADR и в таблице выше; все остальные новые тесты — в новых файлах.
- В консолидированном PR продакшн-код задачи 4.8 не менялся — только тесты и доки.
