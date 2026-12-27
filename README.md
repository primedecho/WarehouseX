# WarehouseX

WarehouseX is a .NET 10 performance optimization project for an order management system. The repository now includes the SQLite and Entity Framework Core baseline: `Product` and `Order` models, reproducible synthetic data, the original sales query, and measured SQL timings.

## Solution structure

```text
WarehouseX/
├── WarehouseX.sln
├── WarehouseX.App/                  C# console application
│   ├── Models/                      Product and Order models
│   └── Data/                        EF Core context, seed data, SQL measurement
├── WarehouseX.Tests/                NUnit test project
├── docs/                            Project documentation
├── sql/
│   ├── 01-Schema.sql                Baseline schema
│   └── 02-Original-Query.sql        Original Electronics sales query
├── benchmarks/
│   └── 01-SQL-Baseline.md           Unoptimized query plan and timings
├── submission/                      Submission artifacts
├── global.json                      Pins the .NET 10 SDK
├── .gitignore
└── README.md
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (supported LTS release)

## Build

```powershell
dotnet restore WarehouseX.sln
dotnet build WarehouseX.sln
```

## Test

```powershell
dotnet test WarehouseX.sln
```

## Create the baseline database

```powershell
dotnet run --project WarehouseX.App -- --recreate
```

This writes `warehousex.db` in the repository root. Generated database files are excluded from version control.

## Measure the original SQL query

```powershell
dotnet run --project WarehouseX.App -- --measure-sql
```

## Repository notes

Generated databases, build artifacts, and sensitive configuration are excluded from version control. The original query has not been optimized.

The optimization strategy is documented in [docs/Optimization-Plan.md](docs/Optimization-Plan.md). Proposed targets in that plan are separate from the measured SQL baseline in [benchmarks/01-SQL-Baseline.md](benchmarks/01-SQL-Baseline.md).
