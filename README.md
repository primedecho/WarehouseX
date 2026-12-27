# WarehouseX

WarehouseX is a .NET 10 performance optimization project for an order management system. The repository includes the SQLite baseline, SQL query optimization results, and the original N+1 order reporting implementation with measured application timings.

## Solution structure

```text
WarehouseX/
├── WarehouseX.sln
├── WarehouseX.App/                  C# console application
│   ├── Baseline/                    Original N+1 order reporting logic
│   ├── Models/                      Product and Order models
│   └── Data/                        EF Core context, seed data, SQL measurement
├── WarehouseX.Tests/                NUnit test project
├── docs/
│   ├── Optimization-Plan.md
│   └── examples/
│       └── Original-Application-Code.txt
├── sql/
│   ├── 01-Schema.sql                Baseline schema
│   ├── 02-Original-Query.sql        Original Electronics sales query
│   ├── 03-Indexes.sql               Selected covering indexes
│   └── 04-Optimized-Query.sql       Revised sales query
├── benchmarks/
│   ├── 01-SQL-Baseline.md           Unoptimized query plan and timings
│   ├── 02-SQL-Optimization.md       Index and query optimization results
│   └── 03-Application-Baseline.md   Original order reporting measurements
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

## Apply indexes and compare the revised query

```powershell
dotnet run --project WarehouseX.App -- --apply-indexes --compare-sql
```

## Measure the original order reporting logic

```powershell
dotnet run --project WarehouseX.App -- --measure-app-baseline
```

This runs the baseline N+1 implementation. Database initialization and seeding are excluded from the reported query count.

## Repository notes

Generated databases, build artifacts, and sensitive configuration are excluded from version control. The original order reporting implementation has not been optimized.

The optimization strategy is documented in [docs/Optimization-Plan.md](docs/Optimization-Plan.md). Application baseline measurements are in [benchmarks/03-Application-Baseline.md](benchmarks/03-Application-Baseline.md).
