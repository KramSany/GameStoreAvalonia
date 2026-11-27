# GameStore

Магазин игр: ASP.NET Core API + десктопный клиент на Avalonia + подключение оплаты
(ЮKassa / ЮMoney / тестовая касса) через единый интерфейс.

Проект разложен по слоям (Clean Architecture): домен и бизнес-правила не зависят от
EF Core, HTTP и UI, а платёжная система подключается как сменный адаптер.

---

## Быстрый старт

```bash
# 1. Сборка
dotnet build GameStore.sln

# 2. API (http://localhost:5066, OpenAPI: /openapi/v1.json, health: /health)
dotnet run --project GameStore.API

# 3. Клиент (в отдельном терминале, API должен быть запущен)
dotnet run --project GameStore.Client

# 4. Тесты
dotnet test GameStore.Tests
```

При первом запуске API сам применяет миграции и добавляет 5 демонстрационных игр
(только в `Development`). База — SQLite-файл `GameStore.API/gamestore.db`.

Адрес API для клиента задаётся переменной окружения `GAMESTORE_API_URL`
(по умолчанию `http://localhost:5066/api/v1/`).

---

## Структура решения

| Проект | Назначение | Зависит от |
|---|---|---|
| `GameStore.Domain` | Сущности (`Game`, `User`, `Order`, `OrderItem`), перечисления, `DomainException`. Инварианты и переходы статусов заказа | — |
| `GameStore.Contracts` | DTO для API и клиента (единый контракт) | — |
| `GameStore.Application` | Сценарии: каталог, пользователи, заказы, оплата. Интерфейсы репозиториев, `IPaymentProvider`, `IUnitOfWork`, `IClock`, `IPasswordHasher` | Domain, Contracts |
| `GameStore.Infrastructure` | EF Core + SQLite, репозитории, PBKDF2-хешер, платёжные провайдеры (mock, ЮKassa, ЮMoney), DI | Application, Contracts, Domain |
| `GameStore.API` | Тонкие контроллеры, ProblemDetails-middleware, регистрация DI, миграции | Application, Infrastructure, Contracts |
| `GameStore.Client` | Avalonia MVVM: каталог, аккаунт, оплата, заказы. Типизированные API-клиенты | Contracts |
| `GameStore.Tests` | xUnit + FluentAssertions + Moq: домен, сервисы, оплата, EF-маппинг в SQLite | все слои |

Правило зависимостей: стрелки идут только внутрь (`API → Infrastructure → Application → Domain`).
Домен не знает про EF Core, Application — про ASP.NET, клиент — про EF Core.

### Деньги

Цены — `decimal` в рублях. В SQLite они хранятся **целыми копейками** (`long`) через
`ValueConverter`: иначе EF кладёт `decimal` в TEXT, и сортировка/сравнение по цене ломаются.
Сумма заказа всегда считается из позиций на сервере — клиент не может подменить цену.

### Статусы заказа

```
Pending ──► AwaitingPayment ──► Paid ──► Refunded
   │               │
   ├──────────────►Failed ──► (повторная оплата)
   └──► Cancelled
```

Переходы проверяет сам `Order` (например, нельзя отменить оплаченный заказ), а не сервисы.

---

## Оплата: как подключить ЮKassa, ЮMoney или свой микросервис

Вся оплата идёт через один интерфейс —
`GameStore.Application/Abstractions/Payments/IPaymentProvider.cs`:

```csharp
public interface IPaymentProvider
{
    string Name { get; }                          // "yookassa"
    string DisplayName { get; }                   // "ЮKassa"
    bool IsConfigured { get; }                    // заполнены ли ключи
    bool RequiresServerSideVerification { get; }  // подписаны ли вебхуки

    Task<PaymentInitResult> CreatePaymentAsync(PaymentRequest request, CancellationToken ct = default);
    Task<PaymentInfo> GetPaymentAsync(string providerPaymentId, CancellationToken ct = default);
    Task<RefundResult> RefundAsync(string providerPaymentId, decimal amount, CancellationToken ct = default);
    PaymentNotification? ParseNotification(string rawBody, IReadOnlyDictionary<string, string> headers);
}
```

`PaymentService` не знает ни одного конкретного API: он выбирает провайдера из реестра,
проверяет права на заказ, создаёт платёж, обрабатывает вебхуки и переводит заказ в `Paid`.

### Что уже есть

| Провайдер | Имя | Создание платежа | Статус | Возврат | Вебхук |
|---|---|---|---|---|---|
| Тестовая касса | `mock` | ссылка на локальную страницу оплаты | из памяти | да | JSON |
| ЮKassa | `yookassa` | `POST /v3/payments` + `Idempotence-Key` | `GET /v3/payments/{id}` | `POST /v3/refunds` | JSON, статус перепроверяется через API |
| ЮMoney | `yoomoney` | ссылка quickpay | нет (нужен OAuth) | через личный кабинет | form-urlencoded + sha1 |

Тестовая касса включается в `appsettings.Development.json` (`Payments:Mock:Enabled`).
В `appsettings.json` она выключена — в production нельзя принимать «mock-оплату».

### Добавить новую кассу за 3 шага

1. Реализовать `IPaymentProvider` в `GameStore.Infrastructure/Payments`.
2. Зарегистрировать в `GameStore.Infrastructure/DependencyInjection.cs`:

```csharp
services.AddSingleton<IPaymentProvider, RobokassaPaymentProvider>();
```

3. Добавить секцию настроек (`PaymentOptions` + `ReadPaymentOptions`) и заполнить её
   в `appsettings.json`.

Больше ничего менять не нужно: API `GET /api/v1/payments/providers` сам покажет новый
способ оплаты, а клиент даст его выбрать.

### Подключить микросервис оплаты

**Вариант А — микросервис как ещё одна касса.** Пишем `IPaymentProvider`, который
ходит по HTTP в ваш сервис:

```csharp
public sealed class PaymentMicroserviceProvider : IPaymentProvider
{
    private readonly HttpClient _http;

    public string Name => "payments-service";
    public string DisplayName => "Оплата (сервис)";
    public bool IsConfigured => true;
    public bool RequiresServerSideVerification => true;

    public async Task<PaymentInitResult> CreatePaymentAsync(PaymentRequest request, CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync("api/payments", new
        {
            orderId = request.OrderId,
            amount = request.Amount,
            currency = request.Currency
        }, ct);

        var dto = await response.Content.ReadFromJsonAsync<PaymentInitResult>(ct);
        return dto!;
    }

    // GetPaymentAsync / RefundAsync / ParseNotification — аналогично.
}
```

**Вариант Б — вынести в микросервис всю логику оплаты.** Тогда заменяется реализация
`IPaymentService` на HTTP-клиент, а `PaymentsController` и клиент Avalonia остаются
без изменений — они работают через интерфейс, а не через конкретный класс.

### Безопасность платежей

- **Идемпотентность:** повторный клик «Оплатить» не создаёт второй платёж; для ЮKassa
  передаётся `Idempotence-Key`.
- **Вебхук — не доверенный источник:** если `RequiresServerSideVerification = true`,
  статус перепроверяется запросом к API провайдера. Подделать «оплачено» нельзя.
- **Сверка суммы:** если сумма из уведомления не совпадает с суммой заказа — уведомление
  отклоняется.
- **Один платёж = один заказ:** уникальный индекс `(PaymentProvider, ProviderPaymentId)`.

---

## API

| Метод | Путь | Описание |
|---|---|---|
| GET | `/api/v1/games?search=&page=1&pageSize=20` | каталог с поиском и пагинацией |
| GET | `/api/v1/games/{id}` | карточка игры |
| POST | `/api/v1/games` | добавить игру |
| PUT | `/api/v1/games/{id}` | изменить игру |
| DELETE | `/api/v1/games/{id}` | мягкое удаление |
| POST | `/api/v1/users/register` | регистрация (пароль хешируется) |
| POST | `/api/v1/users/login` | вход |
| GET | `/api/v1/users` | список пользователей |
| POST | `/api/v1/orders` | создать заказ |
| GET | `/api/v1/orders` | мои заказы |
| GET | `/api/v1/orders/{id}` | заказ |
| POST | `/api/v1/orders/{id}/cancel` | отменить заказ |
| GET | `/api/v1/payments/providers` | доступные способы оплаты |
| POST | `/api/v1/payments/orders/{orderId}` | создать платёж → ссылка на оплату |
| GET | `/api/v1/payments/orders/{orderId}` | статус платежа |
| POST | `/api/v1/payments/orders/{orderId}/refund` | возврат |
| POST | `/api/v1/payments/webhook/{provider}` | вебхук кассы |
| GET | `/api/v1/payments/mock/checkout/{paymentId}` | тестовая страница оплаты (Dev) |

Заказы и оплата требуют заголовок `X-User-Id` (см. «Ограничения»).

### Пример полного цикла

```bash
curl -X POST http://localhost:5066/api/v1/users/register \
  -H "Content-Type: application/json" \
  -d '{"username":"player","password":"secret123"}'

curl -X POST http://localhost:5066/api/v1/orders -H "X-User-Id: 1" \
  -H "Content-Type: application/json" -d '{"items":[{"gameId":1,"quantity":1}]}'

curl -X POST http://localhost:5066/api/v1/payments/orders/<orderId> -H "X-User-Id: 1" \
  -H "Content-Type: application/json" -d '{"provider":"mock"}'
# открыть confirmationUrl в браузере → нажать «Оплатить»
curl http://localhost:5066/api/v1/payments/orders/<orderId> -H "X-User-Id: 1"
```

---

## Тесты

69 тестов: правила заказа (нельзя оплатить пустой/отменить оплаченный, повторный
вебхук идемпотентен), сервисы заказов и пользователей, весь сценарий оплаты на фейковом
провайдере (включая подмену суммы и неверную подпись), PBKDF2, подпись ЮMoney,
маппинг денег в копейки и индексы на реальной SQLite.

```bash
dotnet test GameStore.Tests
```

---

## Ограничения и следующие шаги

- **Аутентификация временная:** пользователь передаётся заголовком `X-User-Id`.
  Заменить на JWT: реализовать `ICurrentUser` через claims (класс `HttpCurrentUser`
  в API) и выдавать токен в `users/login`. Слои Application/Client менять не нужно.
- **Корзина — один товар на заказ** (API уже принимает несколько позиций).
- **Поиск** фильтрует каталог в памяти: SQLite не умеет регистронезависимый поиск
  для кириллицы. При росте каталога — FTS5 или колонка с нормализованным названием.
- **Роли** (`UserRole.Admin`) в домене есть, но эндпоинты управления каталогом ещё
  не ограничены — сделать после JWT.
- **Секреты** касс — в `appsettings`/переменных окружения; для production вынести
  в secret store.

---

## Заметки по сборке без интернета

Пакеты берутся из локального кеша NuGet: `NuGet.offline.config` (пустой список
источников). Используется явно и не меняет поведение обычной сборки:

```bash
dotnet restore GameStore.sln --configfile NuGet.offline.config
```
