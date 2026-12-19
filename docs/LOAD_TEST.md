# Нагрузочный тест и E2E (ROADMAP 4.8)

## Что измеряется

`ThroughputTests.Pipeline_ProcessesTensOfThousandsMessagesPerSecond` — синтетический сквозной прогон
полного пайплайна обработки одного сообщения:

```
JSON parse (CommandMessageSerializer.TryParse)
  → CommandMessageInterpreter.Interpret (маршрутизация по gameId, deferred-resolve)
  → CommandQueue (постановка + извлечение)
  → CommandScheduler игры (исполнение)
```

- Объём: **30 000 сообщений** одним прогоном (одна игра, один планировщик — консервативный сценарий).
- Время замеряется до полного исчерпания очереди (`executed == total`, ожидание условия, не тайминги).
- Ассерт: пайплайн обрабатывает **не меньше 10 000 msg/s** — это зафискированный минимальный порог из требования
  («десятки тысяч в секунду»); на реальном железе пропускная способность много выше (см. ниже), порог выбран с
  ~10-кратным запасом, чтобы тест был стабилен на CI-раннерах.

## Зафиксированный результат

- Машина разработки (Windows 11, .NET 9, Release): весь тест, включая жизненный цикл xUnit и ожидание дренажа,
  укладывается в **~142 мс на 30 000 сообщений ≈ 210 000 msg/s** end-to-end.
- Порог ассерта: 10 000 msg/s (см. выше).
- Транспортный уровень (кадрирование WebSocket) покрыт отдельным протокольным тестом
  (`WebSocketProtocolTests.Endpoint_FiftyMessages_AllOkResponsesDelivered` в PR #20 — 50 сообщений через один сокет);
  кадрирование не является узким местом пайплайна.

## Как запустить

```bash
dotnet test --filter "FullyQualifiedName~ThroughputTests"
dotnet test --filter "FullyQualifiedName~ServerRestartE2ETests"
```

Оба теста детерминированы и укладываются в доли секунды — они выполняются в обычном CI и не ломают его по времени
(весь suite с ними проходит за секунды). Большие объёмы (100k+) можно снять локально, поменяв константу `total`.

## E2E «рестарт сервера продолжает игру» (бывшая 3.6)

`ServerRestartE2ETests.ServerRestart_ContinuesGame_ThroughWebSocket` — компонентный уровень, без сетевого порта:

1. Менеджер A + игра `g1`; WebSocket-команда `Game.Increment` меняет `GameItem` через in-memory сокет.
2. `ApplicationStopping` (fake lifetime) → упорядоченный shutdown → `Save` в temp-файл.
3. Новый менеджер B + `Load` → игра восстановлена.
4. Вторая WebSocket-команда → счётчик продолжается со сохранённого значения (1 → 2).

`ServerRestartE2ETests.TwoGamesTwoClients_DemoScenario_IndependentRouting` — демо-сценарий на две игры и двух
клиентов: команды маршрутизируются по `gameId` независимо, каждая игра обрабатывается своим планировщиком.
