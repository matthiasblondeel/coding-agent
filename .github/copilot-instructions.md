# Copilot Instructions — CodingAgent

## Build / Test / Run

```powershell
dotnet build CodingAgent.sln
dotnet test CodingAgent.sln

# Run a single test by fully-qualified name
dotnet test tests/CodingAgent.App.Tests --filter "FullyQualifiedName~AgentSessionTests.BuildPrompt_UsesDefaultWhenGoalEmpty"

# Run the app
dotnet run --project src/CodingAgent.App -- "your goal here"
```

## Architecture

This is a .NET 10 console application that implements a coding agent. The entry point is `src/CodingAgent.App/Program.cs` (top-level statements). Core logic lives in `AgentSession`, which is intended to evolve into a pipeline of plan → execute → verify steps.

- **Solution**: `CodingAgent.sln` (single solution at repo root)
- **App project**: `src/CodingAgent.App` — the agent runtime
- **Test project**: `tests/CodingAgent.App.Tests` — xUnit tests referencing the app project

## Conventions

- **Nullable reference types** and **implicit usings** are enabled repo-wide (`Directory.Build.props`).
- **Warnings are errors** — the build fails on any warning. Do not suppress warnings without justification.
- **Central package management** — all NuGet package versions are declared in `Directory.Packages.props`. Individual `.csproj` files use `<PackageReference>` without a `Version` attribute.
- **Code style** — prefer `var` everywhere (`.editorconfig`); avoid `this.` qualification.
- **Test framework** — xUnit with `[Fact]` / `[Theory]`. Tests use the Arrange-Act-Assert pattern.
- **SDK pinning** — `global.json` pins to .NET SDK 10.0.x (rollForward: latestFeature).
