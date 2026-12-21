# Space Battle

Проект по дисциплине «Объектно-ориентированный анализ и программирование» (ООАиП).

## Команда

- **`@savagesuka`** — owner / ведущий разработчик: всё, что сделано в этапах 1–2 (фундамент, IoC + scopes, кодогенерация адаптеров/фабрик, игровые правила, сервер и очередь, WebSocket, персистентность, CI).
- **`@bloodherrzz`** — разработчик: подключается к этапу 3 (транзакционность, ошибки/ответы, жизненный цикл игр, миграция состояния, нагрузочные и e2e-тесты).

Актуальное распределение ролей и правила работы: [`docs/ROLES.md`](docs/ROLES.md).

## Документация

| Файл | Что внутри |
|------|------------|
| [`docs/ROLES.md`](docs/ROLES.md) | Роли, зоны ответственности, правила работы, Definition of Done, статус PR |
| [`docs/ROADMAP.md`](docs/ROADMAP.md) | План: этапы 1–2 (готово) и этап 3 (задачи для `@bloodherrzz` с критериями приёмки) |
| [`docs/HANDOFF.md`](docs/HANDOFF.md) | Текущее состояние кода, архитектура, потоки, ключи IoC, ограничения, чек-лист для ИИ |
| [`docs/ADR.md`](docs/ADR.md) | Архитектурные решения |
| [`docs/COMPLIANCE.md`](docs/COMPLIANCE.md) | Соответствие требованию преподавателя «код не переписывается, а дописывается»: статистика A/M/D, изменённые файлы фундамента, правила |
| [`docs/PROMPTS.md`](docs/PROMPTS.md) | История промптов + стартовый промпт для ИИ второго разработчика |

## Фундамент

Начальный код основан на репозитории [dennrbone/urban-chainsaw](https://github.com/dennrbone/urban-chainsaw), ветка `task20`.

## Структура решения

```
space-battle-project/
├── docs/                       # Документация (ROLES, ROADMAP, HANDOFF, ADR, PROMPTS)
├── src/
│   ├── SpaceBattle.Contracts   # Контракты (ICommand, IGameItem, ICommandQueue, IAdapterFactory, ...)
│   ├── SpaceBattle.Core        # IoC + scopes, Roslyn-шаблоны адаптеров/фабрик, MacroCommand, Actions, SendCommand
│   ├── SpaceBattle.Game        # GameItem, Move/Rotate/BurnFuel, Angle/NVector, правила (MacroCommandFactory)
│   └── SpaceBattle.Server      # Сервер:
│       ├── Application/        #   очередь, планировщик, Game, GameManager, интерпретатор сообщений
│       └── Infrastructure/     #   WebSocket endpoint/handler, IocCommandResolver, персистентность
├── tests/
│   └── SpaceBattle.Tests       # xUnit + Moq
├── .github/workflows/ci.yml    # CI: все PR, 100% line/branch coverage
└── SpaceBattle.sln
```

## Сборка, тесты, покрытие

```bash
dotnet build SpaceBattle.sln
dotnet test SpaceBattle.sln
dotnet format SpaceBattle.sln --verify-no-changes

# покрытие
dotnet test --collect:"XPlat Code Coverage" --results-directory ./TestResults
reportgenerator -reports:./TestResults/*/coverage.cobertura.xml \
  -targetdir:./TestResults/coverage-report -reporttypes:TextSummary
cat ./TestResults/coverage-report/Summary.txt
```

CI требует **100% line и 100% branch** покрытия на каждом PR.

## Текущий статус

- **Этап 1 — готово (в `main`):** IoC + scopes, `GameItem`, кодогенерация адаптеров/фабрик через Roslyn-шаблоны, игровые команды, макрокоманды.
- **Этап 2 — готово (PR #8 `feature/game-server → main`):** потокобезопасная очередь и планировщик на каждую игру, `Game` со своим scope, `GameManager`, WebSocket `/ws` + JSON-сообщения, персистентность `game-state.json` (save при остановке, restore при старте), слои `Application`/`Infrastructure`, отказ от статического IoC в рантайме, CI с обязательным 100% покрытием.
- **Этап 3 — готово:** транзакционные макросы, потокобезопасный `GameItem`, deferred resolve в scope игры, живучесть планировщика, версионирование состояния, graceful shutdown, строгая очередь, WebSocket-ответы и лимиты подключений.
- **Этап 4 — готово (кроме Event Storming — отложен по решению пользователя):** квантовый планировщик и idle-тики, real-time раунды с шагами/поколениями, рассылка состояния и reconnect через `ConnectionHub`, персистентность v3 с config/scope/UUID-очередью и macro-ссылками, перенос игры на выделенном потоке, двухфазный журнал транзакций, нагрузочные и E2E-тесты. Детали и актуальные статусы — в `docs/ROADMAP.md` и `docs/ADR.md`.

Сейчас: **246 тестов, покрытие 100% line / 100% branch (461/461) / 100% method (296/296).**
