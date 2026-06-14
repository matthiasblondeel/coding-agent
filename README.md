# Coding Agent — Workshop

Build a coding agent from scratch using **Microsoft Agent Framework** + **Azure OpenAI** in ~1 hour. Each lesson adds a new concept, with a Copilot prompt that generates the implementation.

## Lessons

| # | Topic | What You Build |
|---|-------|----------------|
| [0](lessons/00-setup.md) | Prerequisites & Setup | Environment, credentials, verify scaffold |
| [1](lessons/01-chat-loop.md) | Basic Chat Loop | Interactive REPL, system prompt, multi-turn memory |
| [2](lessons/02-editing-tools.md) | Editing Tools | File find/read/create/edit/delete as function tools |
| [3](lessons/03-context-agent.md) | Context Sub-Agent | A helper agent that finds relevant codebase context |
| [4](lessons/04-skills.md) | Skills | Progressive disclosure — metadata always loaded, instructions JIT |

## Quick Start

```powershell
dotnet build CodingAgent.sln
dotnet test CodingAgent.sln
dotnet run --project src/CodingAgent.App
```

## Prerequisites

- .NET SDK 10.0+
- Azure OpenAI endpoint with a deployed model
- VS Code with GitHub Copilot

## Architecture (Final)

```
Main Agent (chat loop + editing tools + GatherContext + LoadSkill)
    ├── Context Sub-Agent (read-only search tools)
    └── Skills (progressive disclosure: metadata → instructions → resources)
```

## Project Structure

- **Solution**: `CodingAgent.sln`
- **App project**: `src/CodingAgent.App`
- **Test project**: `tests/CodingAgent.App.Tests`
- **Lessons**: `lessons/`
- **Skills**: `skills/`
- **Agent config**: `.agent/system-prompt.md`
