# Services/Catalog

Каталог маркетплейсу: головні розділи, товари, загальний пошук, облік залишків.
.NET 8, Clean Architecture, MediatR, FluentValidation, EF Core + PostgreSQL, RabbitMQ (MassTransit).

## Зміст
1. Що робить сервіс
2. Структура
3. API
4. Запуск (Windows PowerShell)
5. Перевірка роботи (чекліст)
6. Перевірка RabbitMQ
7. Облікові дані та налаштування
8. Міграції
9. Вирішення проблем
10. Що треба узгодити з командою

---

## 1. Що робить сервіс

**Роль у системі.** Каталог працює на загальному рівні. Після вибору конкретного розділу (наприклад, «навушники») пошук за параметрами виконує окремий сервіс **Subcatalog**.

| Модуль | Що отримує від Catalog |
|---|---|
| Header | Список головних розділів (`GET /api/categories`) |
| Home | Популярні товари (`GET /api/products/popular`) |
| Subcatalog | Актуальні дані по списку id (`GET /api/products/by-ids`) |
| Orders | Каталог слухає `OrderPlacedIntegrationEvent` і списує залишки |

**Головне правило: каталог не показує те, чого немає.**
Публічні запити повертають лише доступні товари: `IsActive = true`, `IsDeleted = false`, `Stock > 0`.
- Товар без залишку не потрапляє в пошук, популярні та `by-ids`, а його картка повертає 404.
- Категорія без доступних товарів не потрапляє в Header.
- Коли залишок стає 0 (наприклад, після замовлення), товар і порожня категорія зникають автоматично.
- Адмін бачить усе: `GET /api/categories?includeEmpty=true` і картку недоступного товару.

---

## 2. Структура

```
Services/Catalog/
  Catalog.Domain          Category, Product та бізнес-правила (без залежностей)
  Catalog.Application     MediatR queries/commands, FluentValidation, ValidationBehavior, інтерфейси
  Catalog.Infrastructure  EF Core (БД каталогу), репозиторії, consumer OrderPlacedIntegrationEvent
  Catalog.Api             контролери, JWT (роль Admin), Swagger, /health
  docker-compose.yml      PostgreSQL + RabbitMQ
```

Залежності: `Api → Infrastructure → Application → Domain`.

---

## 3. API

| Запит/команда MediatR | Ендпоінт | Доступ |
|---|---|---|
| `GetCategoriesQuery` | `GET /api/categories` (лише розділи з доступними товарами; `?includeEmpty=true` діє тільки для Admin) | публічно |
| `GetCategoryByIdQuery` | `GET /api/categories/{id}` | публічно |
| `GetProductByIdQuery` | `GET /api/products/{id}` (недоступний товар → 404, Admin бачить усе) | публічно |
| `SearchProductsQuery` | `GET /api/products?q=&categoryId=&page=&pageSize=` | публічно |
| `GetPopularProductsQuery` | `GET /api/products/popular?take=12&categoryId=` | публічно |
| `GetProductsByIdsQuery` | `GET /api/products/by-ids?ids=..&ids=..` | публічно |
| `CreateCategoryCommand` | `POST /api/categories` | Admin |
| `UpdateCategoryCommand` | `PUT /api/categories/{id}` | Admin |
| `DeleteCategoryCommand` | `DELETE /api/categories/{id}` (409, якщо є товари) | Admin |
| `CreateProductCommand` | `POST /api/products` | Admin |
| `UpdateProductCommand` | `PUT /api/products/{id}` | Admin |
| `UpdateProductStockCommand` | `PATCH /api/products/{id}/stock` | Admin |
| `DeleteProductCommand` | `DELETE /api/products/{id}` (soft delete) | Admin |
| `ProcessOrderPlacedCommand` | викликається consumer-ом з RabbitMQ | — |

Додатково: `GET /health` (перевірка стану та БД), `/swagger` (лише в Development).

Помилки повертаються у форматі ProblemDetails: 400 (валідація), 403/401 (права), 404, 409 (конфлікт), 422 (порушення бізнес-правил).

Тіла запитів:
```json
// POST /api/categories
{ "name": "Електроніка", "sortOrder": 1, "imageUrl": null }

// POST /api/products
{
  "name": "Навушники Sony WH-1000",
  "description": "Бездротові",
  "keywords": "навушники headphones",
  "price": 8999.00,
  "currency": "UAH",
  "stock": 10,
  "categoryId": "<GUID категорії>",
  "subcategoryId": null,
  "imageUrls": ["https://example.com/1.jpg"],
  "isActive": true
}

// PATCH /api/products/{id}/stock
{ "stock": 10 }
```

---

## 4. Запуск (Windows PowerShell)

### Потрібно мати
- .NET 8 SDK (`dotnet --version` показує 8.x)
- Docker Desktop (запущений)

### Крок 1. Підготовка
У PowerShell 5.1 `curl` є псевдонімом `Invoke-WebRequest`, тому нижче використовуються `Invoke-RestMethod`.

```powershell
cd Services\Catalog
```

Усі команди `docker compose` запускайте з цієї папки, де лежить `docker-compose.yml`.
Інакше буде помилка `no configuration file provided: not found`; тоді додайте `-f Services\Catalog\docker-compose.yml`.

### Крок 2. Створіть solution (один раз)
```powershell
dotnet new sln -n Catalog
dotnet sln add Catalog.Domain\Catalog.Domain.csproj Catalog.Application\Catalog.Application.csproj Catalog.Infrastructure\Catalog.Infrastructure.csproj Catalog.Api\Catalog.Api.csproj
```

### Крок 3. Підніміть PostgreSQL і RabbitMQ
```powershell
docker compose up -d
docker compose ps
```
Обидва контейнери (`catalog-db`, `rabbitmq`) мають бути `running`.

### Крок 4. Виправлення помилки збірки (якщо ви ще не застосували)
Якщо `dotnet build` падає з `CS0411` у `Catalog.Infrastructure\DependencyInjection.cs`, замініть рядок:
```csharp
if (config.GetValue("RabbitMq:Enabled", true))
```
на:
```csharp
if (!string.Equals(config["RabbitMq:Enabled"], "false", StringComparison.OrdinalIgnoreCase))
```
Або додайте пакет: `dotnet add Catalog.Infrastructure package Microsoft.Extensions.Configuration.Binder --version 8.0.2`.

### Крок 5. Збірка
```powershell
dotnet restore
dotnet build
```

### Крок 6. Запуск API
```powershell
dotnet run --project Catalog.Api -- --environment Development --urls http://localhost:5080
```
`--environment Development` обов'язковий: він вмикає Swagger, dev-авторизацію та автоматичне створення таблиць. Без нього запити під роллю Admin повернуть 401.
Без RabbitMQ додайте в кінець `--RabbitMq:Enabled=false`.

Перевірка: http://localhost:5080/health має показати `Healthy`, Swagger на http://localhost:5080/swagger.

### Авторизація в Development
Використовуються заголовки `X-User-Id` (будь-який GUID) і `X-User-Roles: Admin`. Swagger їх не додає, тому запити із записом робіть через PowerShell або Postman.

Відкрийте нове вікно PowerShell (API працює в першому) і задайте змінні:
```powershell
$h = @{ "X-User-Id" = "11111111-1111-1111-1111-111111111111"; "X-User-Roles" = "Admin" }
$api = "http://localhost:5080"
```

---

## 5. Перевірка роботи (чекліст)

PowerShell 5.1 псує кирилицю в тілі запиту, якщо не вказати кодування. Тому тіло передається як UTF-8 байти.

### 5.1 Порожній каталог нічого не показує
```powershell
Invoke-RestMethod "$api/api/categories"
```
Очікується порожній список.

### 5.2 Створення категорії та товару
```powershell
$body = [Text.Encoding]::UTF8.GetBytes('{"name":"Електроніка","sortOrder":1}')
$cat = Invoke-RestMethod -Method Post -Uri "$api/api/categories" -Headers $h -ContentType "application/json; charset=utf-8" -Body $body
$cat

$product = @{
  name = "Навушники Sony WH-1000"; description = "Бездротові"; keywords = "навушники headphones"
  price = 8999.00; currency = "UAH"; stock = 10; categoryId = $cat.id
  imageUrls = @("https://example.com/1.jpg")
}
$body = [Text.Encoding]::UTF8.GetBytes(($product | ConvertTo-Json))
$p = Invoke-RestMethod -Method Post -Uri "$api/api/products" -Headers $h -ContentType "application/json; charset=utf-8" -Body $body
$p
```
Після цього `$p.id` містить id товару.

### 5.3 Товар видно покупцю
```powershell
$q = [uri]::EscapeDataString("навушники")
Invoke-RestMethod "$api/api/categories"
Invoke-RestMethod "$api/api/products?q=$q&page=1"
Invoke-RestMethod "$api/api/products/popular"
Invoke-RestMethod "$api/api/products/$($p.id)"
Invoke-RestMethod "$api/api/products/by-ids?ids=$($p.id)"
```
Очікується: категорія й товар є в усіх відповідях.

### 5.4 Каталог ховає недоступне
```powershell
Invoke-RestMethod -Method Patch -Uri "$api/api/products/$($p.id)/stock" -Headers $h -ContentType "application/json" -Body ([Text.Encoding]::UTF8.GetBytes('{"stock":0}'))
```
Повторіть запити з 5.3. Очікуваний результат:

| Запит | Результат |
|---|---|
| `/api/categories` | порожній список |
| `/api/products?q=...` | порожній список |
| `/api/products/popular` | порожній список |
| `/api/products/by-ids` | порожній список |
| `/api/products/{id}` | 404 (PowerShell покаже виняток) |

Адмін бачить усе:
```powershell
Invoke-RestMethod "$api/api/categories?includeEmpty=true" -Headers $h
Invoke-RestMethod "$api/api/products/$($p.id)" -Headers $h
```
Поверніть залишок:
```powershell
Invoke-RestMethod -Method Patch -Uri "$api/api/products/$($p.id)/stock" -Headers $h -ContentType "application/json" -Body ([Text.Encoding]::UTF8.GetBytes('{"stock":10}'))
```

### 5.5 Захист ролі
```powershell
Invoke-RestMethod -Method Post -Uri "$api/api/categories" -ContentType "application/json" -Body '{"name":"Test"}'
```
Очікується 401 Unauthorized. Це правильна поведінка. З роллю не `Admin` буде 403.

### 5.6 Валідація
```powershell
$bad = [Text.Encoding]::UTF8.GetBytes('{"name":"A","sortOrder":1}')
Invoke-RestMethod -Method Post -Uri "$api/api/categories" -Headers $h -ContentType "application/json" -Body $bad
```
Очікується 400 з описом помилок (ім'я коротше 2 символів).

### 5.7 Перегляд даних у БД
```powershell
docker compose exec catalog-db psql -U catalog -d catalog -P pager=off -x -c "select * from products;"
```
`-x` показує кожен рядок стовпчиком, `-P pager=off` прибирає `(END)`. Якщо pager усе ж відкрився, вийдіть клавішею `q`.

---

## 6. Перевірка RabbitMQ (списання залишку)

Консьюмер створює exchange `Marketplace.Contracts.Orders:OrderPlacedIntegrationEvent` і чергу `catalog.order-placed`.

1. Відкрийте http://localhost:15672 (логін `guest`, пароль `guest`) → вкладка **Exchanges** → виберіть цей exchange.
2. У блоці **Publish message** у Properties додайте `content_type` зі значенням `application/vnd.masstransit+json`.
3. У Payload вставте (підставте id свого товару, при цьому `stock` має бути 10):

```json
{
  "messageType": ["urn:message:Marketplace.Contracts.Orders:OrderPlacedIntegrationEvent"],
  "message": {
    "orderId": "22222222-2222-2222-2222-222222222222",
    "occurredAtUtc": "2026-11-29T10:00:00Z",
    "items": [{ "productId": "<ID_ТОВАРУ>", "quantity": 2 }]
  }
}
```

Очікувані результати:

| Дія | Результат |
|---|---|
| Опублікували повідомлення | `stock` став 8, `SalesCount` став 2 |
| Опублікували те саме ще раз | нічого не змінилося, у логах `already processed, skipping` |
| Новий `orderId`, `quantity` більший за залишок | 5 повторів, потім повідомлення в черзі `catalog.order-placed_error`, залишок не змінився |
| Новий `orderId`, `quantity` дорівнює залишку | `stock` = 0, товар і категорія зникли з публічних запитів |

Як це працює:
- **Ідемпотентність:** таблиця `processed_order_events` (ключ `OrderId`).
- **Атомарність:** `UPDATE ... WHERE Stock >= qty` в одній транзакції на все замовлення. Нестача означає відкат усього замовлення.
- **Надійність:** 5 повторів із наростаючою затримкою, далі error-черга.

---

## 7. Облікові дані та налаштування

| Сервіс | Адреса | Логін / пароль |
|---|---|---|
| PostgreSQL | `localhost:5432`, БД `catalog` | `catalog` / `catalog` |
| RabbitMQ (AMQP) | `localhost:5672` | `guest` / `guest` |
| RabbitMQ (веб-інтерфейс) | http://localhost:15672 | `guest` / `guest` |

Налаштування лежать у `Catalog.Api/appsettings.json`:
```json
"ConnectionStrings": { "Catalog": "Host=localhost;Port=5432;Database=catalog;Username=catalog;Password=catalog" },
"RabbitMq": { "Enabled": true, "Host": "localhost", "VirtualHost": "/", "Username": "guest", "Password": "guest" },
"Auth": { "UseDevAuth": false, "Authority": "https://your-identity-provider", "Audience": "catalog-api" }
```
- У Development `UseDevAuth = true` (заголовки). У проді використовується JWT Bearer, id користувача береться з claim `sub`, роль `Admin`.
- Акаунт `guest` у RabbitMQ працює лише з локальної машини. Для спільних середовищ додайте в `docker-compose.yml` змінні `RABBITMQ_DEFAULT_USER` і `RABBITMQ_DEFAULT_PASS` та змініть їх в `appsettings`. Вони діють лише при першому створенні тому, тож потрібен `docker compose down -v` (це видаляє дані БД).

---

## 8. Міграції (для staging і production)

У `Program.cs` замініть `EnsureCreatedAsync()` на `MigrateAsync()`, потім:
```powershell
dotnet tool install --global dotnet-ef
dotnet ef migrations add Initial -p Catalog.Infrastructure -s Catalog.Api
dotnet ef database update -p Catalog.Infrastructure -s Catalog.Api
```
Після зміни моделі в Development `EnsureCreated` не оновлює існуючу схему: виконайте `docker compose down -v` і запустіть заново.

---

## 9. Вирішення проблем

| Симптом | Що робити |
|---|---|
| `curl -X ...` не працює в PowerShell | `curl` там є псевдонімом `Invoke-WebRequest`. Використовуйте `Invoke-RestMethod` з розділу 5 або Git Bash/Postman. |
| `no configuration file provided: not found` | Запускайте `docker compose` з `Services\Catalog` або додайте `-f Services\Catalog\docker-compose.yml`. |
| `CS0411` під час збірки в Infrastructure | Див. розділ 4, крок 4. |
| `Connection refused` на 5432 | Перевірте `docker compose ps`. Якщо порт зайнятий, змініть його в compose і в `ConnectionStrings`. |
| 401 на POST/PUT/PATCH | Немає `--environment Development` або заголовків `X-User-Id`/`X-User-Roles`. |
| 403 на POST | Роль має бути саме `Admin`. |
| Категорія створена, але `/api/categories` порожній | Це нормально, у ній ще немає товару зі `stock > 0`. Перевірте через `?includeEmpty=true`. |
| Кирилиця перетворилася на `????` | Не вказано UTF-8: передавайте тіло як байти (розділ 5.2). |
| Помилки RabbitMQ у логах при старті | Запустіть брокер (MassTransit перепідключається сам) або вимкніть його: `--RabbitMq:Enabled=false`. |
| Повідомлення з RabbitMQ UI не споживається | Перевірте `content_type` і що `messageType` збігається з exchange до символу. |
| `(END)` у `psql` | Це pager. Вийдіть клавішею `q` або додайте `-P pager=off`. |

---

## 10. Що треба узгодити з командою

1. **Контракт `OrderPlacedIntegrationEvent`.** Форма (`OrderId`, `Items[ProductId, Quantity]`) є припущенням. MassTransit ідентифікує тип за namespace та назвою, тому контракт має лежати у спільному пакеті з тим самим namespace (зараз `Marketplace.Contracts.Orders`).
2. **Поле `SubcategoryId`.** Чи потрібно його зберігати в товарі, чи достатньо `CategoryId`.

