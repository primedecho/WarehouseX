# WarehouseX

WarehouseX is a .NET 10 performance optimization project for an order management system. This repository currently contains the solution scaffold and the strategic optimization plan. Application functionality has not been implemented yet.

## Solution structure

```text
WarehouseX/
├── WarehouseX.sln
├── WarehouseX.App/          C# console application
├── WarehouseX.Tests/        NUnit test project
├── docs/                    Project documentation
├── sql/                     Database scripts
├── benchmarks/              Performance benchmarks
├── submission/              Submission artifacts
├── global.json              Pins the .NET 10 SDK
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

## Run the console application

```powershell
dotnet run --project WarehouseX.App
```

## Repository notes

Generated databases, build artifacts, and sensitive configuration are excluded from version control. Optimization functionality is not implemented in this stage.

The optimization strategy is documented in [docs/Optimization-Plan.md](docs/Optimization-Plan.md). Proposed targets in that plan are not measured results.
