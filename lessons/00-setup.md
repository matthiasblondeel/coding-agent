# Lesson 0: Prerequisites & Setup

## What You Need

| Requirement | Details |
|-------------|---------|
| .NET 10 SDK | [Download](https://dotnet.microsoft.com/download/dotnet/10.0) — verify with `dotnet --version` |
| Azure OpenAI | An endpoint + deployed model (e.g., `gpt-4o-mini`). You need the endpoint URL and either an API key or Entra ID access. |
| VS Code | With [GitHub Copilot](https://marketplace.visualstudio.com/items?itemName=GitHub.copilot) extension installed |
| Git | To clone the starter repo |

## Clone & Verify the Scaffold

```powershell
git clone <repo-url> coding-agent
cd coding-agent
dotnet build CodingAgent.sln
dotnet test CodingAgent.sln
```

You should see **2 tests passed**. The app is a minimal skeleton we'll evolve into a full coding agent.

## Configure Azure OpenAI Credentials

Create `src/CodingAgent.App/appsettings.json` (this file is gitignored):

```json
{
  "AzureOpenAI": {
    "Endpoint": "https://<your-resource>.openai.azure.com",
    "DeploymentName": "gpt-4o-mini"
  }
}
```

Authentication uses `DefaultAzureCredential` (falls back to Azure CLI, VS Code, managed identity). If you prefer an API key instead:

```json
{
  "AzureOpenAI": {
    "Endpoint": "https://<your-resource>.openai.azure.com",
    "DeploymentName": "gpt-4o-mini",
    "ApiKey": "<your-key>"
  }
}
```

> **Note on model APIs:** The lessons use the **Responses API** (`GetResponsesClient()`), which works for both Chat and reasoning/codex models. Reasoning/codex deployments (e.g. `gpt-5.3-codex`) support the Responses API *only* — Chat Completions returns HTTP 400. For an Azure AI Foundry / AI Services resource the endpoint may look like `https://<your-resource>.cognitiveservices.azure.com/` or `https://<your-resource>.services.ai.azure.com/`; use the deployment name (not the model name) for `DeploymentName`.

## Add appsettings.json to .gitignore

Make sure your secrets don't get committed:

```powershell
echo "appsettings.json" >> .gitignore
```

## What's Already in the Repo

```
coding-agent/
├── src/CodingAgent.App/       ← Main app (we'll evolve this)
│   ├── Program.cs             ← Entry point
│   └── AgentSession.cs        ← Placeholder we'll replace
├── tests/CodingAgent.App.Tests/
├── .agent/system-prompt.md    ← Default system prompt
├── .github/copilot-instructions.md
├── lessons/                   ← You are here
└── CodingAgent.sln
```

## Ready?

Once `dotnet build` succeeds and you have your Azure OpenAI endpoint ready, move on to [Lesson 1: Basic Chat Loop](./01-chat-loop.md).
