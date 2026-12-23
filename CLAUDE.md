# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

NuvTools.AspNetCore is a suite of helper libraries for ASP.NET Core applications targeting .NET 8, .NET 9, .NET 10, and .NET 11. The solution contains:

- **NuvTools.AspNetCore**: General-purpose library with composite localization
- **NuvTools.AspNetCore.EntityFrameworkCore**: Entity Framework Core helpers with database migration extensions
- **NuvTools.AspNetCore.Blazor**: Blazor JavaScript interop services (clipboard, local/session storage)
- **NuvTools.AspNetCore.Blazor.MudBlazor**: MudBlazor components, converters, and utilities
- **NuvTools.AspNetCore.Tests**: Test project using NUnit

All libraries are published as NuGet packages.

## Build and Test Commands

**Note:** This solution uses the modern `.slnx` (XML-based solution) format introduced in Visual Studio 2022 v17.11.

### Build the solution
```bash
dotnet build NuvTools.AspNetCore.slnx
```

### Build for specific configuration
```bash
dotnet build NuvTools.AspNetCore.slnx --configuration Release
```

### Run all tests
```bash
dotnet test NuvTools.AspNetCore.slnx
```

### Run tests for specific project
```bash
dotnet test tests/NuvTools.AspNetCore.Tests/NuvTools.AspNetCore.Tests.csproj
```

### Build NuGet packages
All projects have `GeneratePackageOnBuild` set to `true`, so packages are automatically generated during Release builds:
```bash
dotnet build NuvTools.AspNetCore.slnx --configuration Release
```

### Clean build artifacts
```bash
dotnet clean NuvTools.AspNetCore.slnx
```

## Architecture and Key Components

### Multi-Targeting Strategy
All library projects target four frameworks: `net8.0`, `net9.0`, `net10.0`, and `net11.0` (building requires the .NET 11 SDK). Platform dependencies (`Microsoft.Extensions.*`, `Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore.*`, `Microsoft.JSInterop`) are conditionally referenced per target framework from that framework's own .NET line: `net8.0` → 8.0.x, `net9.0` → 9.0.x, `net10.0` → 10.0.x, `net11.0` → 11.0.x.

`NuvTools.AspNetCore.Blazor` suppresses analyzer `BL0016` (new in SDK 11, asks for every JS interop call to be wrapped in try/catch) on purpose: these are library services, so a failed JS interop call is reported to the caller, who decides what it means.

### NuvTools.AspNetCore Library

This library provides foundational helpers organized into namespaces:

#### Localization (`NuvTools.AspNetCore.Localization`)
- **CompositeLocalizer**: Enables multiple localization sources with fallback mechanism. Supports prefixed keys (e.g., `"Errors:ValidationFailed"`) to target specific localizers.
- **LocalizationServiceExtensions**: Extension method `AddCompositeLocalizer()` for registering the composite localization system with named and unnamed resource types.

Key pattern: The CompositeLocalizer allows you to combine multiple IStringLocalizer instances and resolve localization keys with prefix-based routing or fallback logic.

### NuvTools.AspNetCore.Blazor Library

Provides JavaScript interop and common services for Blazor applications:

- **IClipboardService / ClipboardService**: Clipboard read/write operations
- **ILocalStorageService / LocalStorageService**: Browser localStorage access with JSON serialization
- **ISessionStorageService / SessionStorageService**: Browser sessionStorage access with JSON serialization
- **ILoadingService / LoadingService**: Counter-based loading indicator with nested call support. Use `RunAsync()` for exception-safe loading.

Register services using `AddBlazorServices()` extension method.

### NuvTools.AspNetCore.Blazor.MudBlazor Library

MudBlazor-specific components and utilities:

#### Components
- **MudTablePageBase<TItem, TFilter, TOrdering>**: Abstract base class for server-side paged MudTable with session storage filter persistence. Override `OnFetchDataFailed()` to customize error handling.

#### Converters (`NuvTools.AspNetCore.Blazor.MudBlazor.Converters`)
- **PatternStringConverter**: Pattern-based input masking for MudTextField. Pattern chars: `A`=alphanumeric, `N`=numeric, `L`=letter.
- **UpperCaseConverter**: Converts input to uppercase.
- **VinConverter**: Vehicle Identification Number formatting.

#### Country-Specific Converters
- **Brazil** (`Brazil.Converters.BrazilianDocumentConverters`): MobilePhone, LandlinePhone, Cpf, Cnpj, Cep
- **United States** (`UnitedStates.Converters.USDocumentConverters`): Phone, MobilePhone, LandlinePhone, Ssn, ZipCode, ZipCodePlus4
- **Mercosul** (`Mercosul.Converters.MercosulDocumentConverters`): License plate formats

#### Validators
- **MudFormValidatorBase**: Base class for MudBlazor form validation integration.

### NuvTools.AspNetCore.EntityFrameworkCore Library

Provides Entity Framework Core helpers:

- **ApplicationBuilderExtensions**: Contains `DatabaseMigrate<TContext>()` extension method for running EF Core migrations during application startup with optional timeout configuration.

## Code Style and Conventions

- **Nullable reference types** are enabled (`<Nullable>enable</Nullable>`)
- **Implicit usings** are enabled (`<ImplicitUsings>enable</ImplicitUsings>`)
- **Code style enforcement** is enabled during build (`<EnforceCodeStyleInBuild>True</EnforceCodeStyleInBuild>`)
- **XML documentation generation** is required (`<GenerateDocumentationFile>True</GenerateDocumentationFile>`)
- Check `.editorconfig` for additional style rules

## Dependencies

### NuvTools.AspNetCore
- Microsoft.Extensions.Localization.Abstractions (version varies by target framework)
- Microsoft.Extensions.Logging.Abstractions (version varies by target framework)

### NuvTools.AspNetCore.EntityFrameworkCore
- NuvTools.Data.EntityFrameworkCore
- Microsoft.EntityFrameworkCore.Relational (version varies by target framework)
- Microsoft.AspNetCore.App (framework reference)

### NuvTools.AspNetCore.Blazor
- Microsoft.AspNetCore.Components.Web and Microsoft.JSInterop (version varies by target framework)

### NuvTools.AspNetCore.Blazor.MudBlazor
- MudBlazor
- NuvTools.AspNetCore.Blazor (project reference)

## Testing

Tests use NUnit framework (version 5.0.0) with NUnit3TestAdapter. The test project targets `net10.0` and `net11.0` and covers all four libraries, one folder each (`Localization`, `Blazor`, `MudBlazor`, `EntityFrameworkCore`):

- JS interop services run against `Fakes/FakeJSRuntime`, which records every call (module calls separately) instead of a browser. Its module fake answers through `Respond` too, so a module's `create` can hand back an instance fake. The project suppresses `BL0016` because the analyzer flags that fake. Captures (camera, signature) come back from the module as a `CaptureTransfer` holding a stream reference, never as a data URL return value (Blazor Server refuses incoming messages above 32 KB): tests answer `capture` with one built over `FakeJSStreamReference`, and `CaptureTransferTests` checks the real serializer builds it from the module.s JSON.
- Components run in `Fakes/TestRenderer`, a minimal `Renderer` subclass (no bUnit) that runs the full lifecycle, `OnAfterRenderAsync` included: `NuvCamera`, `NuvSignaturePad` and `MudTablePageBase` (call `ServerReload` through `renderer.Dispatcher`). The project suppresses `BL0006` because that renderer uses RenderTree types. Static markup (`NuvQrCode`, `NuvTextDiff`) goes through `StaticHtml`, over the framework's `HtmlRenderer`.
- The QR encoder is checked against ISO/IEC 18004 values (Reed-Solomon worked example, format and version information tables, capacities, alignment positions) and end to end by ZXing, from the module grid and from the decoded PNG.
- `DatabaseMigrate` runs against an in-memory SQLite connection with a hand-written migration: EF Core 11 fails `Migrate()` on an assembly without migrations (`MigrationsNotFound`). A second context with a broken migration checks the timeout is restored after a failure.
- NUnit reuses one fixture instance for all of its tests: reset every field in `[SetUp]`.

### Run a single test
```bash
dotnet test --filter "FullyQualifiedName~TestClassName.TestMethodName"
```

## CI and Releasing

`.github/workflows/ci.yml` builds the solution in Release with `-warnaserror` and runs the tests on every push and pull request to `main`.

Each package has its own manually-run publish workflow (`aspnetcore-publish.yml`, `blazor-publish.yml`, `mudblazor-publish.yml` and `entityframeworkcore-publish.yml`), calling the reusable `package-publish.yml`. It reads `<Version>` from the `.csproj` (never computes it), verifies the package, pushes through nuget.org trusted publishing behind the `nuget` environment, and then writes the release tag (`aspnetcore-vX.Y.Z`, `blazor-vX.Y.Z`, `mudblazor-vX.Y.Z` and `entityframeworkcore-vX.Y.Z`). See *Releasing* in the README.

- A new package needs its own small workflow file and a row in the README table.
- The SourceLink and symbol settings (`PublishRepositoryUrl`, `EmbedUntrackedSources`, `IncludeSymbols`, `snupkg`) must be in every packable project: the workflow fails a package without its `.snupkg`.
- A package referenced as a project by another of this repository is published first; see *Releasing* in the README for the order.
