# Нагрузочные тесты и E2E (ROADMAP 4.8)

## Что измеряется — два уровня, честно разделённые

### 1. Пайплайн-ядро: `ThroughputTests.Pipeline_ProcessesTensOfThousandsMessagesPerSecond`

Синтетический сквозной прогон ядра обработки одного сообщения:

```
JSON parse (CommandMessageSerializer.TryParse)
  → CommandMessageInterpreter.Interpret (маршрутизация по gameId, deferred-resolve)
  → CommandQueue (постановка + извлечение)
  → CommandScheduler игры (исполнение)
```

- Объём: **30 000 сообщений** одним прогоном (одна игра, один планировщик — консервативный сценарий).
- Время до полного исчерпания очереди (`executed == total`, ожидание условия, не тайминги).
- Зафиксированный результат (машина разработки, Windows 11, .NET 9, Release): весь тест, включая
  жизненный цикл xUnit и дренаж, укладывается в **~142 мс на 30 000 сообщений ≈ 210 000 msg/s** ядра.
- Ассерт: **≥ 10 000 msg/s** — минимальный порог из требования («десятки тысяч в секунду») с ~10-кратным
  запасом, чтобы тест был стабилен на CI-раннерах.

### 2. Транспортный уровень: `ThroughputTests.WebSocketTransport_Throughput_WithResponses`

Отдельный замер **websocket-транспорта** — это не ядро, цифры не смешиваются:

- In-memory пара сокетов (правильное websocket-кадрирование), **1 000 сообщений**, на каждое клиент
  дожидается **ok-ответа** (полный round trip: кадр → parse → очередь → планировщик → ответ).
- Объём и порог (`≥ 500 msg/s`) выбраны консервативно, чтобы тест был стабильным в CI и не выдавал
  пропускную способность ядра за пропускную способность транспорта.
- Фактические значения печатаются в вывод теста (`ITestOutputHelper`); больший объём — правкой
  константы `WsTotal` локально.

## Как запустить

```bash
dotnet test --filter "FullyQualifiedName~ThroughputTests"
dotnet test --filter "FullyQualifiedName~ServerRestartE2ETests"
dotnet test --filter "FullyQualifiedName~GameQueuePersistenceTests"
```

Все тесты детерминированы (ожидание условия с разумным таймаутом, без жёстких sleep-проверок) и
выполняются в обычном CI за секунды — отдельная категория/исключение не требуются.

## E2E «рестарт сервера продолжает игру» (бывшая 3.6)

`ServerRestartE2ETests.ServerRestart_ContinuesGame_ThroughWebSocket` — компонентный уровень, без сетевого порта:

1. Менеджер A + игра `g1`; WebSocket-команда `Game.Increment` меняет `GameItem` через in-memory сокет.
2. `ApplicationStopping` (fake lifetime) → упорядоченный shutdown → `Save` в temp-файл.
3. Новый менеджер B + `Load` → игра восстановлена.
4. Вторая WebSocket-команда → счётчик продолжается со сохранённого значения (1 → 2).

**Что сценарий покрывает и что нет:** рестарт-сценарий E2E проверяет непрерывность **состояния `GameItem`**
по WebSocket. Восстановление **pending-очереди** (сообщение, не исполненное на момент shutdown →
переигрывается после Load) покрыто отдельным детерминированным тестом
`GameQueuePersistenceTests.Shutdown_CapturesStateAndPending_LoadRestoresAndReplaysQueue` —
в E2E это не дублируется, потому что детерминированно «заморозить» исполнение на живом
планировщике без гонок сложнее, а тот же инвариант уже проверен на уровне компонентов.

`ServerRestartE2ETests.TwoGamesTwoClients_DemoScenario_IndependentRouting` — демо-сценарий на две игры
и двух клиентов: команды маршрутизируются по `gameId` независимо, каждая игра обрабатывается своим
планировщиком. Совместим с протоколом ответов: клиентские хелперы дочитывают все ok/error-ответы до
Close-кадра.
