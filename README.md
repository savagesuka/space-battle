# Space Battle

Проект по дисциплине «Объектно-ориентированный анализ и программирование» (ООАиП).

## Команда

- savagesuka

## Фундамент

Начальный код основан на репозитории [dennrbone/urban-chainsaw](https://github.com/dennrbone/urban-chainsaw), ветка `task20`.

## Структура решения

```
space-battle-project/
├── docs/                       # Документация, решения, roadmap, промпты
│   ├── ADR.md                  # Архитектурные решения
│   ├── ROADMAP.md              # План работы
│   └── PROMPTS.md              # Использованные промпты
├── src/
│   ├── SpaceBattle.Contracts   # Общие интерфейсы (ICommand, IGameItem, ...)
│   ├── SpaceBattle.Core        # IoC, scopes, кодогенерация адаптеров/фабрик, базовые команды
│   ├── SpaceBattle.Game        # Игровые объекты, команды, правила
│   └── SpaceBattle.Server      # Очереди, планировщик, endpoint (второй этап)
├── tests/
│   └── SpaceBattle.Tests       # xUnit + Moq
└── SpaceBattle.sln
```

## Сборка и тесты

```bash
dotnet build
dotnet test
```

## Текущий этап

Разработка кодогенерации адаптеров и фабрик адаптеров, поддержки Scopes в IoC и базовых игровых команд.
