# Roadmap

## Этап 1 — Кодогенерация адаптеров, фабрик, правил игры

| # | Задача | Статус | Изменённые/добавленные файлы | Примечание |
|---|--------|--------|------------------------------|------------|
| 1.1 | Создать новый репозиторий и перенести фундамент urban-chainsaw (task20) | ✅ Готово | Все файлы solution, README, docs | Структура решения разбита на 4 проекта + тесты |
| 1.2 | Расширить IoC поддержкой Scopes | ✅ Готово | `src/SpaceBattle.Core/IoC/IocScope.cs`, `InSeparateScopeCommand.cs`, обновление `IoC.cs` | Иерархические scopes, `Scopes.Current` |
| 1.3 | Ввести `IGameItem` и `GameItem` | ✅ Готово | `src/SpaceBattle.Contracts/IGameItem.cs`, `src/SpaceBattle.Game/GameItem.cs` | Хранилище свойств объекта |
| 1.4 | Реализовать runtime кодогенерацию адаптеров | ✅ Готово | `src/SpaceBattle.Core/Adapters/AdapterGenerator.cs` | Reflection.Emit |
| 1.5 | Реализовать фабрики адаптеров | ✅ Готово | `src/SpaceBattle.Core/Adapters/AdapterFactoryGenerator.cs`, `IAdapterFactory<T>` | Генерация фабрик под каждый адаптер |
| 1.6 | Регистрация адаптеров и фабрик в IoC | ✅ Готово | `RegisterIoCDependencyAdapterFactory.cs`, `RegisterIoCDependencyGameProperties.cs`, `RegisterIoCDependencyGameCommands.cs` | Автоматическая регистрация по интерфейсу |
| 1.7 | Базовые игровые команды | ✅ Готово | `MoveCommand`, `RotateCommand`, `BurnFuelCommand` | Через адаптеры и scopes |
| 1.8 | Правила игры через конфиг-макрокоманды | ✅ Готово | `MacroCommandFactory`, `RegisterIoCDependencyMacroCommandFactory` | `ДвигатьсяПоПрямой` = BurnFuel + Move |
| 1.9 | Тесты xUnit на первый этап | ✅ Готово | `tests/SpaceBattle.Tests/...` | 45 тестов пройдено, покрытие 100% |
| 1.10 | Подготовка к передаче второму разработчику | ✅ Готово | `docs/HANDOFF.md`, `docs/ROADMAP.md` | Чёткие интерфейсы для этапа 2 |

## Этап 2 — Сервер и очередь (пока не начат)

| # | Задача | Статус | Примечание |
|---|--------|--------|------------|
| 2.1 | Многопоточная очередь команд | ⏳ Ожидает | `ICommandQueue` + реализация |
| 2.2 | Планировщик (scheduler) | ⏳ Ожидает | Распределение квантов времени между играми |
| 2.3 | WebSocket endpoint | ⏳ Ожидает | Двусторонний обмен, поколения шагов |
| 2.4 | Сериализация и миграция игр | ⏳ Ожидает | JSON, UUID команд, scopes |
| 2.5 | Транзакционность | ⏳ Ожидает | Двухфазный коммит для макрокоманд |
| 2.6 | Нагрузочные тесты | ⏳ Ожидает | Десятки тысяч сообщений в секунду |

## Принципы

- Старый код не переписывается — только дополняется.
- Каждая задача закрывается тестами.
- Изменения фиксируются в ADR.
