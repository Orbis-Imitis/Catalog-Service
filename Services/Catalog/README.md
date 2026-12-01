# Services/Catalog

Каталог маркетплейсу: головні розділи, товари, пошук. .NET 8, Clean Architecture, MediatR, EF Core + PostgreSQL, RabbitMQ (MassTransit).

```
Catalog.Domain          Category, Product (+ бізнес-правила)
Catalog.Application     MediatR queries/commands, FluentValidation, ValidationBehavior, інтерфейси
Catalog.Infrastructure  EF Core (окрема БД каталогу), репозиторії, consumer OrderPlacedIntegrationEvent
Catalog.Api             контролери, JWT (роль Admin), Swagger, /health
```

## MediatR

| Запит/команда | Ендпоінт | Доступ |
|---|---|---|
| `GetCategoriesQuery` | GET `/api/categories` (Header). Лише розділи з доступними товарами; `?includeEmpty=true` — тільки для Admin | публічно |
| `GetProductByIdQuery` | GET `/api/products/{id}` (недоступні → 404; Admin бачить усе) | публічно |
| `GetProductsByIdsQuery` | GET `/api/products/by-ids?ids=..&ids=..` — актуальні ціна/залишок/фото для Subcatalog/BFF | публічно |
| `SearchProductsQuery` | GET `/api/products?q=&categoryId=&page=&pageSize=` — загальний пошук | публічно |
| `GetPopularProductsQuery` | GET `/api/products/popular?take=12&categoryId=` (Home) | публічно |
| `CreateCategoryCommand` | POST `/api/categories` | Admin |
| `UpdateCategoryCommand` / `DeleteCategoryCommand` | PUT / DELETE `/api/categories/{id}` | Admin |
| `CreateProductCommand` | POST `/api/products` | Admin |
| `UpdateProductCommand` / `DeleteProductCommand` | PUT / DELETE `/api/products/{id}` | Admin |
| `UpdateProductStockCommand` | PATCH `/api/products/{id}/stock` | Admin |
| `ProcessOrderPlacedCommand` | викликається consumer-ом з RabbitMQ | — |

Усі запити проходять `ValidationBehavior` (FluentValidation) → помилки повертаються як 400 ProblemDetails.

## Правило: каталог не показує те, чого немає

Публічні запити повертають тільки **доступні** товари: `IsActive && !IsDeleted && Stock > 0`.
Категорія без доступних товарів не потрапляє в Header. Коли залишок зменшується до 0 (наприклад, після замовлення), товар і порожня категорія зникають автоматично. Адмін бачить усе (`includeEmpty`, `GetProductById`).

## Межа відповідальності: Catalog vs Subcatalog

- **Catalog** — загальний рівень: головні розділи, популярні товари, картка товару, загальний текстовий пошук, облік залишків.
- **Subcatalog** (окремий сервіс, інший розробник) — вибір підкатегорії (наприклад, «навушники») і пошук/фільтрація за параметрами цієї підкатегорії.
  Фільтри за ціною/брендом/рейтингом/характеристиками в Catalog **навмисно відсутні**.

## Інтеграція з іншими модулями

- **Header** — `GET /api/categories` (плоский список головних розділів).
- **Home** — `GET /api/products/popular`; популярність = `SalesCount` (росте від замовлень), потім рейтинг.
- **Subcatalog** — при виборі категорії фронт/BFF бере її `Id` і запитує підкатегорії та параметричний пошук у Subcatalog. Каталог зберігає лише `CategoryId` та необов'язковий `SubcategoryId` (без FK між сервісами). Щоб показати результати Subcatalog з актуальними ціною й залишком, можна викликати `GET /api/products/by-ids`.
- **Orders → Catalog** — consumer черги `catalog.order-placed` на `OrderPlacedIntegrationEvent`:
  - **ідемпотентність**: таблиця `processed_order_events` (PK = `OrderId`) — повторна доставка не списує двічі;
  - **атомарність**: `UPDATE ... SET Stock = Stock - @qty WHERE Id = @id AND Stock >= @qty` в одній транзакції на все замовлення; нестача → відкат + виняток;
  - **надійність**: 5 повторів з наростаючою затримкою, далі — черга `catalog.order-placed_error`.

## Запуск

```bash
docker compose up -d
dotnet new sln -n Catalog && dotnet sln add Catalog.Domain Catalog.Application Catalog.Infrastructure Catalog.Api
dotnet run --project Catalog.Api
```
Swagger: `/swagger`. Локально (`Auth:UseDevAuth=true`): заголовки `X-User-Id: <guid>`, `X-User-Roles: Admin`.
Без брокера: `RabbitMq:Enabled=false`.

Міграції (замість `EnsureCreated` у проді):
```bash
dotnet ef migrations add Initial -p Catalog.Infrastructure -s Catalog.Api
dotnet ef database update -p Catalog.Infrastructure -s Catalog.Api
```

## ⚠️ Що треба узгодити з командою
1. **Контракт `OrderPlacedIntegrationEvent`.** Форма (`OrderId`, `Items[ProductId, Quantity]`) — припущення. MassTransit ідентифікує тип за **namespace + назвою**, тому контракт має лежати у спільному пакеті з тим самим namespace (зараз `Marketplace.Contracts.Orders`).
2. **Що робити при нестачі товару** (скасувати замовлення компенсуючою подією? просто логувати?). Зараз — виняток, retry, далі error-черга.
3. **Звідки Subcatalog бере товари**: власна БД/індекс, події від Catalog чи читає Catalog через `by-ids`? Від цього залежить, чи треба Catalog публікувати події `ProductCreated/Updated`.
4. Скасування замовлення → потрібна зворотна подія (`OrderCancelled`) для повернення залишків; поки не реалізовано.

## Прибрано з попередньої версії (поза описом завдання)
Бренди, характеристики, відгуки, кабінет продавця, завантаження файлів, ієрархія категорій. Зображення — це список URL.
