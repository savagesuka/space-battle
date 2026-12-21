# Промпты

Здесь фиксируются все промпты, использованные для генерации/помощи в проекте.

## Стартовый промпт для ИИ-ассистента второго разработчика (@bloodherrzz)

> Скопируй этот текст в свою нейросеть перед началом работы.

```text
Ты — ИИ-ассистент разработчика @bloodherrzz в проекте Space Battle (C# / .NET 9, xUnit, Moq, Roslyn).
Проект делается в команде: @savagesuka уже реализовал этапы 1 и 2, ты подключаешься к этапу 3.

Перед любыми изменениями прочитай документы в таком порядке:
1. docs/ROLES.md — роли, зоны ответственности, правила работы, Definition of Done.
2. docs/ROADMAP.md — задачи; твои задачи находятся в разделе «Этап 3 — Задачи для @bloodherrzz».
3. docs/HANDOFF.md — текущее состояние кода, архитектура, команды сборки/тестов, известные ограничения.
4. docs/ADR.md — принятые архитектурные решения.

Правила:
- Возьми ОДНУ задачу этапа 3 (приоритет 🔴 — 3.1, 3.2, 3.7, 3.8 или 3.9), не смешивай несколько задач.
- Создай ветку от актуального main (или от feature/game-server, если PR #8 ещё не вмёржен — уточни у @savagesuka): feature/<кратко-о-задаче>.
- Не переписывай уже сделанное (очередь, планировщик, Game/GameManager, WebSocket, персистентность, слои — см. ROADMAP/PR #8).
- Не вызывай статический Ioc в SpaceBattle.Server.Application — зависимости через конструкторы и порты; адаптеры и composition root — в Infrastructure.
- Очередь уже потокобезопасная (BlockingCollection + ConcurrentDictionary), не добавляй ручные lock.
- Каждая задача закрывается тестами; цель — 100% line/branch (CI падает ниже 100%).
- Перед PR: dotnet build, dotnet test, dotnet format --verify-no-changes.
- Обнови ROADMAP.md (статус) и ADR.md (если было архитектурное решение).
- Открой PR в main; в описании укажи номер задачи (ROADMAP 3.x), что сделано и как проверено.

Сначала выведи краткий план выбранной задачи и список файлов, которые планируешь изменить. Не начинай писать код, пока план не согласован.
```

## Как передать проект нейросети `@bloodherrzz` (инструкция для `@savagesuka`)

1. **Доступ к актуальному коду.** Дождись мерджа PR #8 в `main` (там документация, сервер, очередь, слои и задачи этапа 3). Если мерджа ещё нет — попроси коллегу делать ветки от `feature/game-server` (по договорённости) либо подождать мердж.
2. **Передай ссылку** на репозиторий https://github.com/savagesuka/space-battle и попроси сделать `git fetch && git checkout main && git pull` (или `git clone`).
3. **Скопируй в её нейросеть стартовый промпт выше** (блок `text` в начале файла) — он заставит ИИ прочитать `ROLES.md`, `ROADMAP.md`, `HANDOFF.md`, `ADR.md` и выбрать одну задачу этапа 3.
4. **Первая сессия:** попроси ИИ сначала вывести план и список файлов для выбранной задачи, согласуй его, потом разрешай писать код.
5. **PR #10** (`feature/queue-thread-safety`): попроси ребейзнуть ветку на актуальный `feature/game-server` (или после мерджа #8 — на `main`), чтобы в PR остался только `CommandQueueTests.cs` (+131) с её стресс-тестами. Если проще — можно забрать коммит `fbbc982` в PR #8, а #10 закрыть.
6. **Проверка результата:** в каждом её PR — номер задачи `ROADMAP 3.x`, зелёный CI с 100% line/branch, обновлённые `ROADMAP.md`/`ADR.md`.

Короткое сообщение, которое можно отправить ей в чат:

```text
Привет! Документация по проекту готова в репозитории:
- docs/ROLES.md — роли и правила (ты @bloodherrzz, задачи этапа 3)
- docs/ROADMAP.md — задачи: раздел «Этап 3 — Задачи для @bloodherrzz» (начни с 🔴: 3.1, 3.2, 3.7, 3.8 или 3.9)
- docs/HANDOFF.md — архитектура и состояние кода
- docs/ADR.md — принятые решения

Скопируй стартовый промпт из docs/PROMPTS.md (раздел «Стартовый промпт для ИИ-ассистента второго разработчика») в свою нейросеть — она сама прочитает доки и поможет выбрать одну задачу. Ветку делай от актуального main (или от feature/game-server, если #8 ещё не вмерджен). Один PR = одна задача, покрытие 100% line/branch, dotnet format обязателен.

По PR #10: ветка сделана от старой версии feature/game-server — ребейзни её на актуальный feature/game-server (или на main после мерджа #8), чтобы в диффе остались только твои тесты (+131). Либо можно забрать коммит fbbc982 в #8.
```

## 2026-11-28 — Первичное обсуждение проекта

**Промпт пользователя:**
> короче нужно сделать проект по ооаип. информация от преподавателя находится в папке C:\Users\Пользователь\Desktop\оаипчик. короче нужно делать все строго по его тз, я в этом мало че понимаю поэтому надеюсь на тебя. работа будет разбита на несколько этапов: Кодогенерация адаптеров, фабрик адаптеров и правил игры из команд, сервер и очередь,потом еще будет. давай сначала обсудим все моменты а потом будем делать. буду делать в команде из двух человек, поэтому нужно как то придумать чтобы второй человек мог как то параллельно делать, вот подумай как можно разбить работу чтобы не мешать друг другу, а помогать. ну естественно делать все будем в новом гите(обрати внимание, в новом гите!). гит в котором возьмешь фундмаент: https://github.com/dennrbone/urban-chainsaw. там есть незапушенные ветки, но их тоже можно учесть, вроде норм, ну потом проверим как понадобятся. короче давай ознакомься и обсудим как будем работать

**Результат:**
- Ознакомление с материалами преподавателя.
- Ознакомление с фундаментом urban-chainsaw (ветки task1–task20).
- Предложена архитектура, разделение работы на двоих, git-стратегия, roadmap.

## 2026-11-28 — Уточнение параметров

**Промпт пользователя:**
> 1) да стек такой
> 2) оставляем от преподавателя
> 3) я не особо понимаю что это, почитай комментарий ниже после ответов на вопросы, и сам определись
> 4) сроки - 3 недели, работа планируется не каждый день
> 5) без разницы кто за что будет отвечать, оба будем нейронить, просто сделай так, чтобы другая нейронка легко поняла че сделал предыдущая и сделала свою часть. файлики там какие то вести мб, с задачами для следующего и что сделано предыдущим
> 6) репозиторий создан, но он полностью пустой
> ...
> первый этап - кодогенерация агрегатов и фабрик, второй этап - сервер и очередь и тд. сейчас пока разберемся с началом (сохранение репозитория-фундамента, микро шагов для поднятия чего то что нужно) и самой кодогенерации. 2 этап пока не трогаем. так же нужны тесты (я думаю что xunit, но мб ты думаешь что другие лучше будут)
> еще пару моментов: кодогенерация в рантайме + рефлексия и по поводу скопа: Адаптер хранит ссылку на IGameItem и резолвит через Scopes.Current

**Результат:**
- Подтверждён C#/.NET 9 + xUnit.
- Выбран `Reflection.Emit` для runtime кодогенерации.
- Решено делать в чистой папке `C:\g\space-battle-project`.
- Фундамент перенесён из urban-chainsaw/task20.
- Созданы ADR, ROADMAP, PROMPTS.

## 2026-12-11 — Сервер, очередь, Game со scope, WebSocket и персистентность

**Промпт пользователя (ключевые запросы):**
> короче теперь надо сделать сервер и очередь. давай все обсудим и начнешь приступать по команде
> ... отдельными пул реквестами: 1) commandqueue и command scheduler 2) game со scope 3) сериализация вебсокет
> ... объедини все эти 3 пул реквеста в один и сделай так чтобы при закрытии сервера сохраняются данные об игре и при открытии вновь игра продолжается
> ... очередь на игру. и сделай очереди потокобезопасной
> ... препод говорит очередь все равно не потокобезопасная ... надо разделение на слои сделать и ioc в рантайме не дергать

**Результат:**
- `CommandQueue` на `BlockingCollection` + `ConcurrentDictionary` (reference equality), блокирующий `Take`, ленивый `Remove`, логический `Count`.
- `CommandScheduler` на игру, `Game` со своим `IocScope` и очередью, `GameManager` (`Lazy<Game>` — один инстанс на id).
- JSON-сообщения (`CommandMessage`), интерпретатор с `gameId` и портом `ICommandResolver`; Kestrel WebSocket endpoint `/ws` через DI.
- Персистентность: `GameStatePersistence` (Save на `ApplicationStopping`, Load на `ApplicationStarted`), `GameStateStore`, `StoredValue` (тип + JSON).
- `SpaceBattle.Server` разделён на `Application` и `Infrastructure`; статический `Ioc` убран из рантайм-кода.
- CI: workflow запускается на все PR, `thresholds: '100 100'`, branch rate в комментарии.
- Тесты: 102 теста, 100% line/branch/method.

## 2026-12-17 — Роли, roadmap и документация для второго разработчика

**Промпт пользователя:**
> сделай короче нам нормальное распределение по ролям. все что было сделано - сделано мной. щас подключается мой коллега по проекту - девушк. там роад мап помнишь делали? вот надо им щас заняться. оформить чтобы понятно все было кто че делает. чтоб ее нейронка открыла и поняла че делать. потом тот файлик с промтами. короче документацию по сути надо сделать.

**Результат:**
- Создан `docs/ROLES.md` (роли, зоны ответственности, правила, Definition of Done, статус PR #8/#9).
- Обновлён `docs/ROADMAP.md`: этапы 1–2 отмечены выполненными (@savagesuka), добавлен этап 3 с задачами для @bloodherrzz и критериями приёмки.
- Обновлён `docs/HANDOFF.md` (архитектура, потоки, ограничения, чек-лист для ИИ).
- Дополнен `docs/ADR.md` (Roslyn-шаблоны, очередь на игру, конкурентная очередь, слои/без IoC в рантайме, персистентность, CI).
- Добавлен стартовый промпт для нейросети второго разработчика (выше в этом файле).
- `feature/game-server` перебазирована на актуальный `main` (включая game-rules PR #4).

## 2026-12-17 — Замечания по потокобезопасности в задачи коллеги

**Промпт пользователя:**
> а сам че думаешь насчет потокобезопасности? улучшить можно? ... ты вот это все напиши в ее задачи. и скажи как ей передать ее нейронке чтобы она влилась в наш проект

**Результат:**
- В `ROADMAP.md` добавлены задачи этапа 3: 3.7 (deferred resolve в scope игры), 3.8 (потокобезопасный `GameItem` и порядок Save), 3.9 (живучесть `CommandScheduler`), 3.10 (гонка `GameManager.Dispose`/`GetOrCreate`), 3.11 (строгая семантика `CommandQueue`), 3.12 (сериализация исходящих WebSocket-отправок).
- В `HANDOFF.md`/`ROLES.md` отражены ограничения и актуальный статус PR #8/#9/#10.
- В `PROMPTS.md` добавлена инструкция «Как передать проект нейросети @bloodherrzz» и готовое сообщение для чата.

## 2026-12-17 — Старт сессии ИИ-ассистента @bloodherrzz (этап 3)

**Промпт пользователя (стартовый, дословно из раздела выше):**
> Ты — ИИ-ассистент разработчика @bloodherrzz в проекте Space Battle (C# / .NET 9, xUnit, Moq, Roslyn). Репозиторий: https://github.com/savagesuka/space-battle, актуальная ветка main. Перед любыми изменениями обязательно прочитай документы в таком порядке: 1. docs/ROLES.md — роли, зоны ответственности, правила работы, Definition of Done. 2. docs/ROADMAP.md — задачи; твои задачи в разделе «Этап 3». 3. docs/HANDOFF.md — архитектура, состояние кода. 4. docs/ADR.md — принятые архитектурные решения. ... Возьми ОДНУ задачу этапа 3 ... Сначала выведи краткий план выбранной задачи и список файлов, которые планируешь изменить. Не начинай писать код, пока план не согласован.

**Промпт пользователя (согласование):**
> одобряю

**Результат:**
- Выбрана задача 3.9 (живучесть `CommandScheduler`), план согласован.
- PR #11: per-run CTS (рестарт после `Stop`), самозачистка `_workerThread` в `RunLoop` (инвариант одного исполнителя), изоляция подписчиков `CommandFailed` (`GetInvocationList` + try/catch), `ExecuteNext` → `internal` + `InternalsVisibleTo`; +6 тестов; 100% line/branch; ADR-запись.

## 2026-12-17/18 — Серия задач этапа 3 (по одной за PR)

**Промпты пользователя (ключевые запросы):**
> продолжай
> да
> делаем по задаче за PR. нельзя смешивать разные задачи в одном PR
> Задание от тимлида: Делай дальше таски все которые у тебя есть и которые он сможет сделать от маина текущего, а не от новых им созданных пул реквестов

**Результат (каждая — отдельная ветка от main, отдельный PR, 100% line/branch, ADR-запись, доки обновлены):**
- **PR #12 (3.1):** `TransactionalCommand` — снимок `IGameItem` → восстановление при ошибке; обёртка в `MacroCommandFactory`; `AggregateException` при ошибке отката; границы задокументированы.
- **PR #13 (3.8):** `GameItem` на `ConcurrentDictionary` (публичная семантика сохранена); стресс-тест 10 потоков (запись/чтение/удаление/снимок); порядок остановки отнесён к 3.3.
- **PR #14 (3.7):** `ResolveAndExecuteCommand` — отложенный резолв в scope игры на потоке планировщика; тесты game-scope-only, root-fallback, ошибка резолва → `CommandFailed`.
- **PR #15 (3.10):** `_disposed` под `_sync` в `GameManager`; `GetOrCreate` после `Dispose` → `ObjectDisposedException`; снапшот+очистка под lock, остановка игр вне lock; гоночный тест без утечек планировщиков.
- **PR #16 (3.4):** версионированный корень `{ "Version": 1, "Games": [...] }`; legacy-массив читается как v0 (миграция); неизвестная версия/формат → понятное `InvalidOperationException`.

## 2026-12-18 — Ревью-требования преподавателя по PR #11–#16 и доработки

**Промпт пользователя (ключевые запросы):**
> Учёт требований преподавателя: в ROADMAP для каждой задачи — статистика файлов «добавлено/изменено/удалено» и обоснование правок существующих; в PROMPTS.md — все промпты для защиты
> Транзакционность макрокоманд: транзакционность во всех путях с IGameItem; откат восстанавливает ВСЕ items, ошибки собираются в AggregateException; ADR — соответствие двухфазному коммиту и ограничения снимка
> CommandScheduler: self-join — Stop/Dispose из команды планировщика не должны тупиковать
> Shutdown: при ApplicationStopping — остановить планировщики → сохранить → освободить; интерпретатор не должен ронять соединение при ObjectDisposedException
> Персистентность: Games не-массив → понятная ошибка; переносимость StoredValue.Type с fallback-разрешением и обратной совместимостью
> Проверь, что статического Ioc в Application/Infrastructure нет, кроме адаптера и composition root; InSeparateScopeCommand не переписывай — лекционный паттерн
> Покрытие 100% line/branch/method, формат, сборка; САМ PR НЕ МЕРДЖ

**Результат:**
- PR #11 дополнен: `Stop`/`Dispose` пропускают `Join` при `ReferenceEquals(thread, Thread.CurrentThread)` — self-call без тупика; +2 теста; ADR дополнен.
- PR #12 дополнен: транзакционность проведена через регистрацию `"Commands.Macro"` (необязательный аргумент `IGameItem`, старые вызовы без item работают как прежде); откат восстанавливает все предметы, `AggregateException` собирает исходную ошибку и все ошибки восстановления; тесты границ и in-place мутации (ограничение снимка); ADR — соответствие лекционной транзакционности.
- PR #16 дополнен: `Games` отсутствует/не-массив → `InvalidOperationException` с описанием формата; `StoredValue.ResolveType` — `Type.GetType` → fallback по полному имени среди загруженных сборок → понятная ошибка; формат записи не менялся (обратная совместимость v1); новый `StoredValueTests`.
- Новый PR (3.3, частично): `ApplicationStopping` → остановить планировщики игр → `Save` итогового снимка → освободить `GameManager`, идемпотентно (`Interlocked`); тесты с fake `IHostApplicationLifetime`; ROADMAP 3.3 помечен частично, остаток зафиксирован.
- Проверка статического `Ioc`: только composition root `WebSocketServerHost.CreateApplication` и адаптер `IocCommandResolver` — зафиксировано в ADR/HANDOFF; `InSeparateScopeCommand` не переписывался.
- Все проверки локально: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`, покрытие 100% line/branch; PR не мержились.

## 2026-12-18 — Ревью PR #17 и подготовка к мерджу (замечания тимлида)

**Промпт пользователя (ключевые запросы):**
> 1) Атомарный shutdown-gate в GameManager (используй lock _sync и _disposed из PR #15): Shutdown перебирает manager.Games, но не запрещает конкурентный GetOrCreate — сделай CloseForShutdown: под lock выставить _disposed, забрать все Game, очистить словарь, вернуть список; Dispose не должен дублировать
> 2) GameStatePersistence.Shutdown: CloseForShutdown → game.Dispose() → сохранить состояние из ЭТОГО списка (SaveGames(IEnumerable<Game>)), не из _manager.Games; без игр файл всё равно пишется; повторный Shutdown не ломает файл; Save() публичный не ломай; Load не трогай
> 3) CommandMessageInterpreter: GetOrCreate во время/после закрытия кидает ObjectDisposedException — оберни в try/catch и игнорируй сообщение; другие исключения не глотай; тесты
> 4) Тесты: детерминированный гоночный GetOrCreate vs Shutdown (созданные игры в файле, планировщики остановлены, только ObjectDisposedException), идемпотентность, пустой первый Shutdown, Load после Save
> и подготовь его к мерджу

**Результат:**
- PR #17 дополнен: `GameManager.CloseForShutdown()` — атомарный gate под `_sync` (изымает игры и запрещает создание одной критической секцией); `Dispose` переиспользует gate без дублирования.
- `GameStatePersistence.Shutdown`: gate → остановка планировщиков → `SaveGames` из изъятого списка (публичный `Save()` делегирует туда же) → `_manager.Dispose()`; без игр первый Shutdown пишет пустой документ; Interlocked-guard сохранён.
- `CommandMessageInterpreter.Interpret`: `catch (ObjectDisposedException)` — сообщение в shutdown-окне игнорируется, соединение не роняется; прочие исключения идут в существующую обработку.
- Тесты: gate (возврат игр, блокировка `GetOrCreate`, идемпотентность), интерпретатор при закрытом менеджере, детерминированный race `GetOrCreate` vs `Shutdown` (8×200 против остановки; все созданные игры в сохранённом файле — Assert.Subset; пробы в очередях не исполняются; только `ObjectDisposedException`), пустой первый Shutdown, повторный FireStopping через второй lifetime.
- Ветка ребейзнута на актуальный `main` (включая PR #11–#16), доки развязаны; локально: format/build/test/coverage 100%.

## 2026-12-20 — Задачи @savagesuka этапа 4 (PR #24)

**Промпт пользователя:**
> делай мои таски

**Результат (ветка `feature/stage4-savagesuka`, PR #24):**
- 4.3: `Game` — API шага/агентов (`CurrentStep`, `Agents`, `RegisterAgent`, `TryAcceptStep`, `AllAgentsAcceptedStep`, `AdvanceStep`) + `GameStepTests`.
- 4.1: `QuantumParticipant` + `GameQuantumScheduler` — round-robin кванты, неблокирующий `TryTake`, idle-тики, фоновый цикл без busy-wait + тесты.
- 4.2: `IGameStateBroadcaster` (Contracts) + `RealTimeRound` — broadcast состояния, кворум через `Game.TryAcceptStep`, до 10 тиков преимущества первому ответившему, таймаут + тесты.
- 4.9: `GameManager.StopGame(id)` — остановка/удаление отдельной игры, повторное создание с тем же id + тесты.
- 4.10: аудит потокобезопасности root Scope/IoC (исправлений не потребовалось) + стресс-тесты `IocConcurrencyTests`.
- 4.11: `ExtensibilityTests` — новое правило/команда через IoC/конфиг и новый адаптер без изменения существующего кода/генератора.
- 4.13: `TransactionJournal` + `TwoPhaseCommitCommand` — prepare/commit/rollback, журнал, `RecoverPrepared`, агрегация ошибок отката + тесты.
- Итог: 186 тестов, 100% line/branch/method, `dotnet format` чистый; ROADMAP/ADR/HANDOFF/COMPLIANCE обновлены.

## 2026-12-20 — Разбивка консолидированного PR #25 на 4 отдельных PR от свежего main

**Промпт пользователя (ключевые запросы):**
> Консолидированный PR #25 закрыт владельцем — новый общий PR НЕ открывай. Нужно разбить его содержимое обратно на 4 отдельных PR по задачам 4.12, 4.5 (transport), 4.6, 4.8, пересобранных от актуального main
> Сначала прочитай docs/ROLES.md, docs/ROADMAP.md, docs/HANDOFF.md, docs/ADR.md, docs/PROMPTS.md и ОБЯЗАТЕЛЬНО docs/COMPLIANCE.md
> Сделай git fetch origin и возьми актуальный origin/main
> Существующие PR #19–#22 сейчас сделаны от старого main и конфликтуют; можно переиспользовать их номера/ветки, пересобрав ветки от свежего main и сделав force-push --force-with-lease
> Каждый PR: ADR/ROADMAP/PROMPTS/COMPLIANCE с фактическими A/M/D, 100% line/branch, format чистый, CI зелёный
> 4.12: QueueEntry {Id, Command}, _live ConcurrentDictionary<long, QueueEntry>, origin НЕ добавляй (он в 4.6)
> 4.5: ответы ok/error + ConnectionRegistry (lock, zero-key, failed-Accept), один писатель, send-failure не глотать
> 4.6: origin В САМОЙ записи, IOriginAwareCommandQueue + OriginAwareQueue без кастов, v2 persistence, честный статус Partial
> 4.8: только тесты + LOAD_TEST.md, ядро и транспорт честно разделены, опечатка исправлена
> Порядок мерджа: 4.12 → 4.5 → 4.6 → 4.8; после каждого мерджа следующий ребейзи

**Результат (PR #19, задача 4.12, ветка от origin/main 90c1558):**
- Entry-модель `QueueEntry {Id, Command}`: уникальный `sequenceId` (Interlocked), `_live: ConcurrentDictionary<long, QueueEntry>`, `Count => _live.Count` (O(1)), `Remove` по ссылке через итерацию `_live`, `Complete()`/`Dispose()`.
- `Contracts/ICommandQueue` не менялся; origin НЕ добавлен (по указанию — он в 4.6).
- Новый `CommandQueueStrictSemanticsTests.cs` (6 тестов: FIFO после Receive→Remove→Receive, re-receive после Remove, Complete/Receive-throw, Complete-drain, Dispose-idempotent, removed-not-returned).
- `CommandQueueTests.cs`: единственный тест дедупликации адаптирован под предписанную семантику («уникальная запись на каждый Receive»).
- A=1 / M=6 / D=0 (сверено по merge-коммиту #19 6b5a963); ADR-запись; ROADMAP 4.12 ✅ + 3.11 ✅; COMPLIANCE-строка; локально 100% line/branch, format чистый.

**Результат (PR #20, 4.5 транспорт):**
- 7 новых (Serialization DTO + `ChannelResponsePublisher`/`ConnectionRegistry` + `WebSocketProtocolTests`), 7 правок (`WebSocketHandler`, `WebSocketEndpoint`, `CommandMessageInterpreter` — перегрузка с publisher; + 4 дока ADR/ROADMAP/COMPLIANCE/PROMPTS).
- RespondingCommand rethrow; один писатель; ConnectionRegistry (lock, zero-key, `TrackedClientCount`, failed-Accept-safe, 429, анонимные без лимита).
- A=7 / M=7 / D=0 (фактический `git diff --name-status origin/main...HEAD` после ребейза на свежий main с #19); ADR; ROADMAP 4.5 → 🔄; 3.2 → 🔄; 3.12 → ✅; COMPLIANCE; 100% line/branch, format чистый.
- После ребейза на main с #19: `ConnectionRegistry` ветвь `Release` при count>1 покрывалась только гонкой конкурентного теста → добавлен детерминированный `ConnectionRegistry_Release_WhenMultipleConnections_DecrementsWithoutRemovingKey`; проверено 8 прогонами под CPU-нагрузкой (DOTNET_PROCESSOR_COUNT=2) — 100% стабильно.

## 2026-12-20 — Ребейз/мердж #20, пересборка #21 и #22 после мерджа #19

**Промпт пользователя (ключевые запросы):**
> нужно ребейз/мердж #20.
> Пересобрать #21 от актуального main (уже с #19+#20) и оставить только 4.6: Origin в entry без гонки, IOriginAwareCommandQueue/OriginAwareQueue, интерпретатор через origin-aware постановку (с RespondingCommand из #20), v2 Pending + миграция v1/v0, replay, честный статус Partial (scope/config, прямые команды, UUID/макросы — остаток), новые тесты; CI зелёный.
> Пересобрать #22 после #21 и оставить только 4.8: core throughput (30k, floor ≥10k), отдельный WS-throughput (1k, floor ≥500) с честным разделением в LOAD_TEST.md, E2E рестарта с чтением ответов до Close, опечатка; выяснить/перезапустить упавший шаг Code Coverage Summary, добиться зелёного CI.
> В каждом PR — актуальные A/M/D, минимум правок существующих файлов с обоснованием, старые API не ломать, файлы не удалять.

**Результат:**
- **#20 (4.5):** ребейзнут на актуальный main с #19 (развязка ADR/COMPLIANCE/PROMPTS/ROADMAP: взята main-версия #19-части + дельта #20; `=======` в ADR.md на строке 110 — предсуществующий на main остаток, не тронут). Фактические A/M/D исправлены: **A=7 / M=7 / D=0** (ранее ошибочно M=3 — без доков); строка #19 в COMPLIANCE исправлена **M=5→6** (сверено с merge-коммитом 6b5a963); сумма с вмёрженным #19: **A=104, M=79, D=0**.
- **Причина падения Code Coverage Summary на старом #22:** `FAIL: Overall line rate below minimum threshold of 100%` — 2340/2344 строк и 700/702 ветвей. Воспроизведено локально под CPU-нагрузкой: не покрывались `ConnectionRegistry.Release` строки 68/70 и ветвь 62 (path `current > 1`) — их трогала только гонка конкурентного теста. Исправлено в #20 детерминированным тестом; 8/8 нагрузочных прогонов — 100%. #20: CI success, mergeable=true, clean.
- **#21 (4.6):** пересобран поверх свежего main с #19+#20 (база = tip #20), только дельта 4.6: `QueueEntry.Origin` в самой записи + `Receive(command, origin)`/`SnapshotPendingOrigins`; новые `IOriginAwareCommandQueue` + `OriginAwareQueue`; интерпретатор ставит `RespondingCommand` с origin-сообщением; `GameSnapshot.Pending` (v2), миграция v1/v0, `Args: Undefined` → null; `GameStatePersistence` c интерпретатором переигрывает pending; `CreateApplication` передаёт интерпретатор в персистентность (в прошлой сборке этой проводки не было). Фактические **A=3 / M=11 / D=0**. Статус 4.6 — честный 🔄 Partial (scope/config при Load, pending без origin, UUID/macro — остатки). CI зелёный.
- **#22 (4.8):** пересобран поверх свежего #21, только дельта 4.8: `ThroughputTests.cs` — ядро 30 000 сообщений (порог ≥ 10 000 msg/s, зафиксировано ≈ 210 000 msg/s) + отдельный транспортный замер 1 000 сообщений с ok-ответами (порог ≥ 500 msg/s); `ServerRestartE2ETests.cs` — рестарт продолжает игру + демо 2 игры/2 клиента, ответы читаются до Close; `docs/LOAD_TEST.md` (методика/результаты/что покрывает каждый сценарий, опечатка исправлена). Фактические **A=3 / M=4 / D=0** (4 дока: ADR/ROADMAP/COMPLIANCE/PROMPTS); в ADR добавлена запись о методике нагрузки и E2E; продакшн-код не менялся. CI зелёный.

## 2026-12-22 — Завершение оставшихся требований преподавателя (ветка `feature/requirements-completion`)

**Промпт пользователя:**
> делай короче все, что не хватает до требований преподавателя. все что написано в файликах (даже если рекомендовано) должно быть реализовано. но ивент шторминг пока не трогай. его позже обсудим.

**Результат (ветка `feature/requirements-completion`):**
- **4.4/4.5 runtime-контур:** `CommandMessage` (`Id`/`PlayerId`/`Step`), `IGameStepCoordinator`, `CommandMessageInterpreter` (`Game.Join`, валидация шагов/игрока, error-ответы), `GameRuntime` + `GameSession` (квантовый планировщик, idle-тики, real-time раунды, advantage-тики, таймаут → `StopGame`), `ConnectionHub`/`ConnectionHubGameStateBroadcaster`/`GameStateMessage` (рассылка состояния, reconnect по `clientId`), регистрация/снятие соединения в `WebSocketHandler`; host собирает runtime и регистрирует игровые команды/адаптеры/макросы/`Actions.Start/Stop`.
- **4.6 v3:** `PersistedQueue`/`PersistedCommand` (UUID `Id`, `Command`, `ObjectId`, `Args`, `Commands`-ссылки макросов; `Queue` — порядок UUID), `Config` в снимке, `Game.LoadConfiguration`/`Configure`/`ConfigurationSnapshot`, `Capture/Restore`, миграция v1/v2→v3, окно доставки; тесты `GamePersistenceV3Tests`.
- **4.7:** `GameManager.DetachGame`, `GameMigrationService` на выделенном worker-потоке (stop-serialize-transfer-start, pending сохраняются, `Post` маршрутизирует сообщения, устаревший `Step` отклоняется); тесты `GameMigrationTests`.
- **4.13:** `Game.Journal` (`"Game.Journal"` в scope) и интеграция `TwoPhaseCommitCommand` в `Macro.Create`/`Commands.Macro` (fallback `TransactionalCommand` вне игры).
- Итог: 246 тестов, 100% line / 100% branch (461/461) / 100% method (296/296), `dotnet format` чистый; ROADMAP/ADR/HANDOFF/README/COMPLIANCE обновлены.
