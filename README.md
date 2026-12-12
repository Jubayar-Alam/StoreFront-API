# StoreFront.API

E-commerce REST API built with ASP.NET Core (.NET 10), Entity Framework Core, and PostgreSQL.

## Stack

- ASP.NET Core Web API (.NET 10)
- Entity Framework Core 10 with Npgsql (PostgreSQL)
- JWT Bearer authentication (HS256) with refresh token rotation
- Swagger / OpenAPI (Swashbuckle)

## What's implemented

- Category and product CRUD with `DeleteBehavior.Restrict` on categories that still have products
- Product search (`ILike`), filtering (category, price range, stock, active flag), sorting, and pagination
- SKU lookup and stock updates protected by PostgreSQL `xmin` optimistic concurrency
- Customer registration, login, token refresh with reuse detection (revokes all sessions on replay), logout, and `/me`
- Role-based access (`Customer` and `Admin`)
- Persistent per-user shopping cart with stock validation
- Transactional checkout (`POST /api/v1/orders/checkout`) with consistent product lock ordering, atomic stock deduction, and order item price/SKU snapshots
- Order status flow (`Pending -> Paid -> Shipped -> Delivered`, or `Cancelled` with stock restored)
- Consistent JSON response wrapper (`ApiResponse<T>`) and global exception middleware

## Running locally

Prerequisites: .NET 10 SDK, PostgreSQL 14+ (or Docker), and `dotnet-ef`.

1. Start a local PostgreSQL instance (example using Docker):

```bash
docker run --name storefront-postgres \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres \
  -e POSTGRES_DB=StoreFrontDb \
  -p 5432:5432 \
  -d postgres:16-alpine
```

2. Set the database connection string and JWT signing key via .NET User Secrets (kept empty in `appsettings.json`):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=StoreFrontDb;Username=postgres;Password=postgres;"
dotnet user-secrets set "Jwt:SecretKey" "replace-with-a-random-secret-key-at-least-32-characters-long"
```

You can also pass these as environment variables (`ConnectionStrings__DefaultConnection` and `Jwt__SecretKey`).

3. Apply migrations and run the API:

```bash
dotnet ef database update
dotnet run
```

By default the app listens on `http://localhost:5007` (HTTPS on `https://localhost:7039`). In `Development`, Swagger UI is at `/swagger`. Sample requests are in `StoreFront.API.http`.

## Main endpoints

- **Health:** `GET /health`
- **Auth:** `POST /api/v1/auth/register`, `POST /api/v1/auth/login`, `POST /api/v1/auth/refresh`, `POST /api/v1/auth/logout`, `GET /api/v1/auth/me`
- **Categories:** `GET /api/v1/categories`, `GET /api/v1/categories/{id}`, `POST /api/v1/categories` (Admin), `PUT /api/v1/categories/{id}` (Admin), `DELETE /api/v1/categories/{id}` (Admin)
- **Products:** `GET /api/v1/products`, `GET /api/v1/products/{id}`, `GET /api/v1/products/sku/{sku}`, `POST /api/v1/products` (Admin), `PUT /api/v1/products/{id}` (Admin), `PATCH /api/v1/products/{id}/stock` (Admin), `DELETE /api/v1/products/{id}` (Admin)
- **Cart:** `GET /api/v1/cart`, `POST /api/v1/cart/items`, `PUT /api/v1/cart/items/{productId}`, `DELETE /api/v1/cart/items/{productId}`, `DELETE /api/v1/cart`
- **Orders:** `POST /api/v1/orders/checkout`, `GET /api/v1/orders/my`, `GET /api/v1/orders/{id}`, `POST /api/v1/orders/{id}/cancel`, `GET /api/v1/orders` (Admin), `PATCH /api/v1/orders/{id}/status` (Admin)
