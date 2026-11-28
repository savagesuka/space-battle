# Передача второму разработчику (Handoff)

## Что сделано на первом этапе

1. **Фундамент** перенесён из `urban-chainsaw/task20`.
2. **IoC + Scopes**: каждая игра будет выполняться в своём scope (`Scopes.New`, `Scopes.Current`, `InSeparateScopeCommand`).
3. **IGameItem + GameItem**: объекты игры — это словари свойств.
4. **Кодогенерация адаптеров** (`Reflection.Emit`):
   - `AdapterGenerator.GenerateAdapter(typeof(IMovingObject))` — создаёт тип адаптера.
   - `AdapterFactoryGenerator.CreateFactory<IMovingObject>()` — создаёт фабрику.
   - Адаптер хранит `IGameItem` и резолвит свойства через `Ioc.Resolve`.
5. **Базовые команды**: `MoveCommand`, `RotateCommand`, `BurnFuelCommand`.
6. **Макрокоманды**: `MacroCommandFactory.Create(item, "ДвигатьсяПоПрямой")` читает config и выполняет список команд.
7. **Тесты**: 45 тестов, все проходят.
8. **Покрытие кода**: 100% по строкам, веткам и методам.

## Главные контракты для второго этапа (сервер/очередь)

### Интерфейсы (SpaceBattle.Contracts)

- `ICommand` — всё, что можно выполнить.
- `IGameItem` — хранилище свойств объекта.
- `ICommandReceiver` — получатель команд (`Receive(ICommand)`).
- `ICommandQueue` — очередь команд (`Receive` + `Remove`).
- `IAdapterFactory<T>` — фабрика адаптеров.

### IoC-зависимости, которые уже есть

- `IoC.Register` — регистрация зависимости.
- `Scopes.New` — создать child scope.
- `Scopes.Current` — получить текущий scope.
- `Scopes.Current.Set` — установить текущий scope.
- `Commands.Move`, `Commands.Rotate`, `Commands.BurnFuel` — базовые команды.
- `Commands.Macro` — макрокоманда.
- `Macro.Create` — фабрика макрокоманд.
- `Adapters.{FullName}.Factory` — фабрика адаптера для интерфейса.

### Где что лежит

- `src/SpaceBattle.Core` — IoC, scopes, адаптеры, фабрики, базовые команды.
- `src/SpaceBattle.Game` — игровые объекты, интерфейсы адаптеров, команды, правила.
- `src/SpaceBattle.Server` — **пустой, здесь будет ваша работа**.

## Рекомендации по второму этапу

1. **Очередь команд**: реализовать `ICommandQueue` (например, на `ConcurrentQueue<ICommand>`).
2. **Планировщик**: создать `IScheduler`/`Scheduler`, который берёт команды из очереди и выделяет кванты времени играм.
3. **Игра**: создать `Game` — набор `IGameItem` + свой scope. Каждый тик игры — `MacroCommand` или набор команд.
4. **Endpoint**: интерфейс `IEndpoint` уже можно добавить в `SpaceBattle.Contracts`. Реализацию WebSocket делать в `SpaceBattle.Server`.
5. **Сериализация**: `GameItem` сериализуется как словарь; команды — как `{ command: "Commands.Move", object: id }`.
6. **Транзакционность**: макрокоманды должны откатываться при ошибке (пока не реализовано).

## Важные ограничения

- **Не переписывайте** существующий код — дополняйте.
- **Старые тесты должны продолжать проходить**.
- **Добавляйте свои тесты** в `tests/SpaceBattle.Tests`.
- **Обновляйте ADR/ROADMAP** при новых решениях.

## Как запустить

```bash
dotnet build
dotnet test
```
