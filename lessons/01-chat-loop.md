# Lesson 1: Basic Chat Loop

## Concept

Every agent starts with a **chat loop**: read user input → send to LLM → display response → repeat. Microsoft Agent Framework wraps this pattern with `ChatClientAgent` and `AgentSession`, giving you multi-turn conversation memory out of the box.

In this lesson you'll build:
- An interactive REPL powered by Azure OpenAI
- A system prompt loaded from a file (`.agent/system-prompt.md`)
- Instructions loaded from `.github/copilot-instructions.md`
- Basic observability: see token usage and message count each turn

### Key Types

| Type | Purpose |
|------|---------|
| `AzureOpenAIClient` | Connection to your Azure OpenAI resource |
| `ChatClientAgent` | The agent type produced by `AsAIAgent` — handles the LLM call + tool loop |
| `AgentSession` | Holds conversation history across turns |
| `AIFunctionFactory` | (Next lesson) Turns C# methods into tools |

---

## Copilot Prompt

Give this prompt to Copilot in VS Code (Ctrl+I in `Program.cs` or via Copilot Chat). It should generate the full implementation:

> **Prompt:**
>
> Rewrite Program.cs and AgentSession.cs to implement an interactive coding agent using Microsoft Agent Framework with Azure OpenAI.
>
> Requirements:
> 1. Load config from `appsettings.json` with keys `AzureOpenAI:Endpoint` and `AzureOpenAI:DeploymentName` (optional `AzureOpenAI:ApiKey`).
> 2. Create an `AzureOpenAIClient` — use `DefaultAzureCredential` if no API key, or `AzureKeyCredential` if key is provided.
> 3. Get a responses client with `client.GetResponsesClient()` and create an agent via `.AsAIAgent(model: deploymentName, instructions: systemPrompt)`. (We use the **Responses API** because reasoning/codex deployments such as `gpt-5.3-codex` only support Responses, not Chat Completions.)
> 4. Load the system prompt by reading `.agent/system-prompt.md` from the project root.
> 5. Load `.github/copilot-instructions.md` and append it to the system prompt as additional context.
> 6. Implement a REPL loop:
>    - Print `> ` prompt, read user input
>    - If input is "exit" or "quit", break
>    - Call `agent.RunAsync(input, session)` and print the response
>    - After each turn, print a debug line: `[tokens: {input}/{output} | messages: {count}]`
> 7. Use `AgentSession` (via `agent.CreateSessionAsync()`) for multi-turn memory.
> 8. Add NuGet references: `Microsoft.Agents.AI.OpenAI`, `Azure.AI.OpenAI`, `OpenAI`, `Azure.Identity`, `Microsoft.Extensions.Configuration.Json`.
>
> Note: `GetResponsesClient()` is currently an experimental API — add `<NoWarn>$(NoWarn);OPENAI001</NoWarn>` to the project (the repo treats warnings as errors).
>
> Use top-level statements. Keep it simple — no dependency injection container.

---

## Expected Outcome

After Copilot generates the code:

**`src/CodingAgent.App/CodingAgent.App.csproj`** should have new package references (note: `Azure.AI.OpenAI` must be new enough to align with the `OpenAI` version pulled in by the Agent Framework — e.g. `Azure.AI.OpenAI 2.9.0-beta.1` with `OpenAI 2.10.0`):
```xml
<PackageReference Include="Microsoft.Agents.AI.OpenAI" />
<PackageReference Include="Azure.AI.OpenAI" />
<PackageReference Include="OpenAI" />
<PackageReference Include="Azure.Identity" />
<PackageReference Include="Microsoft.Extensions.Configuration.Json" />
<PackageReference Include="Microsoft.Extensions.Configuration.EnvironmentVariables" />
```

**`src/CodingAgent.App/Program.cs`** should look roughly like:
```csharp
using System;
using System.IO;
using Azure;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Responses;

// Load configuration
var config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var endpoint = config["AzureOpenAI:Endpoint"]!;
var deploymentName = config["AzureOpenAI:DeploymentName"]!;
var apiKey = config["AzureOpenAI:ApiKey"];

// Create Azure OpenAI client
AzureOpenAIClient aoaiClient = string.IsNullOrEmpty(apiKey)
    ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
    : new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(apiKey));

// Load system prompt + instructions
var systemPrompt = File.ReadAllText(".agent/system-prompt.md");
if (File.Exists(".github/copilot-instructions.md"))
{
    systemPrompt += "\n\n" + File.ReadAllText(".github/copilot-instructions.md");
}

// Create the agent via the Responses API (required by reasoning/codex deployments)
var responseClient = aoaiClient.GetResponsesClient();
AIAgent agent = responseClient.AsAIAgent(model: deploymentName, instructions: systemPrompt, name: "CodingAgent");
var session = await agent.CreateSessionAsync();

// REPL
Console.WriteLine("Coding Agent (type 'exit' to quit)");
Console.WriteLine("─────────────────────────────────");

while (true)
{
    Console.Write("> ");
    var input = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(input)) continue;
    if (input is "exit" or "quit") break;

    var response = await agent.RunAsync(input, session);
    Console.WriteLine(response);
    Console.WriteLine();
}
```

---

## Verify

```powershell
dotnet build CodingAgent.sln
dotnet run --project src/CodingAgent.App
```

Type a message and verify you get a response from the LLM. Type `exit` to quit.

### Debug Mode (stretch goal)

Add a `--debug` flag that prints the full message history and token counts after each turn. This helps participants understand context window growth.

---

## What You Learned

- `AsAIAgent` on a Responses client wraps the model into a tool-capable agent
- `AgentSession` holds multi-turn conversation state
- System prompt = the agent's core identity/behavior
- Instructions file = additional project-specific context
- Each `RunAsync` call sends the full history + new message to the LLM

---

**Next:** [Lesson 2: Editing Tools →](./02-editing-tools.md)
