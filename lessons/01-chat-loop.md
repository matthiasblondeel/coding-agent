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
> 1. Load config from `appsettings.json` with keys `AzureOpenAI:Endpoint` and `AzureOpenAI:DeploymentName` (optional `AzureOpenAI:ApiKey`). Set the configuration base path to the agent's home directory (see step 4) so the agent's own credentials load no matter where it's launched from.
> 2. Create an `AzureOpenAIClient` — use `DefaultAzureCredential` if no API key, or `AzureKeyCredential` if key is provided.
> 3. Get a responses client with `client.GetResponsesClient()` and create an agent via `.AsAIAgent(model: deploymentName, instructions: systemPrompt)`. (We use the **Responses API** because reasoning/codex deployments such as `gpt-5.3-codex` only support Responses, not Chat Completions.)
> 4. Load the system prompt from `.agent/system-prompt.md`. This is the agent's own identity, so **resolve it relative to the agent's home directory — not the current working directory** — so the agent can be run from any folder (e.g. against another codebase). Discover the home directory by walking up from `AppContext.BaseDirectory` (the folder containing the built binary) until you find the one containing `.agent/`. Fall back to the current directory if no marker is found.
> 5. Load `.github/copilot-instructions.md` from the **current working directory** (it's project context that belongs to whatever codebase you're working in) and append it to the system prompt as additional context.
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

// Resolve the agent's home directory (where its bundled .agent/system-prompt.md
// and appsettings.json live) by walking up from the binary location. The agent's
// own identity and credentials load from here; project instructions and skills
// come from the current working directory, so you can run it against any codebase.
static string FindAgentHome()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
        if (Directory.Exists(Path.Combine(dir.FullName, ".agent")))
            return dir.FullName;
        dir = dir.Parent;
    }
    return Directory.GetCurrentDirectory();
}

var agentHome = FindAgentHome();

// Load configuration from the agent home (appsettings.json holds the agent's
// own credentials, so it travels with the agent — not the target codebase)
var config = new ConfigurationBuilder()
    .SetBasePath(agentHome)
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

// System prompt (the agent's identity) loads from the agent home...
var systemPrompt = File.ReadAllText(Path.Combine(agentHome, ".agent", "system-prompt.md"));
// ...but project instructions come from the working directory (the target codebase)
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

> **Why `FindAgentHome()`?** The agent's own **system prompt** (`.agent/system-prompt.md`) and **credentials** (`appsettings.json`) travel with the agent, so they're resolved relative to the **agent home** (discovered from the binary location) and always load no matter where you launch from. Project-specific things — `.github/copilot-instructions.md`, the `skills/` folder (Lesson 4), and the file tools (Lesson 2) — are resolved against the **current working directory**, because they belong to whatever codebase you're pointing the agent at. That separation is what lets you `cd` into any project and run the agent against it: the agent keeps its identity and settings while picking up that project's instructions and skills.

### Debug Mode

Two levels of introspection:

| Flag (or env var) | What it prints |
|-------------------|----------------|
| `--debug` (`CODING_AGENT_DEBUG=1`) | The **pretty-printed, syntax-highlighted request _and_ response JSON** for every Responses API call (via a pipeline policy), plus a role-tagged summary of the messages added each turn and token counts. |
| `--debug-raw` (`CODING_AGENT_DEBUG_RAW=1`) | Everything in `--debug` **and** the raw single-line JSON bytes exactly as sent/received on the wire. |

```powershell
dotnet run --project src/CodingAgent.App -- --debug
```

The request JSON is the real wire format sent to `POST /openai/responses` — it shows the `model`, the `instructions` (system prompt + project instructions + skill metadata = your full context), the `input` messages (roles + content, including tool results), and the `tools` array (each function's name + JSON-Schema parameters). The **response** JSON (the full `resp_...` object, including `output`, `status`, and `usage`) is printed right after. Because the agent runs a tool loop, you'll see one request/response pair per model call:

```jsonc
POST https://<resource>.cognitiveservices.azure.com/openai/responses?api-version=2025-04-01-preview
{
  "model": "gpt-5.3-codex",
  "tools": [
    { "type": "function", "name": "ListDirectory",
      "parameters": { "type": "object", "properties": { "path": { "type": ["string","null"] } } } },
    { "type": "function", "name": "EditFile", "parameters": { /* ... */ } }
    // ... one entry per registered tool
  ],
  "input": [
    { "role": "user", "content": [ { "type": "input_text", "text": "List the files in the lessons directory." } ] }
  ],
  "instructions": "# You are a coding agent\n...## Available Skills\n- refactor: ...\n"
}
```

After each turn a concise summary is also printed:

```
===== DEBUG: context added this turn (3 message(s)) =====
[user] List the files in the lessons directory.
[assistant] I’ll check the `lessons` directory and list its contents.
[assistant] → tool call: ListDirectory(path=lessons)
[tool] ← tool result: 00-setup.md ...
[assistant] Here are the files in `lessons`: ...
=====================================================
[tokens: 2170/90 | messages: 3]
```

The raw JSON dump is implemented as a `System.ClientModel` `PipelinePolicy` (`RawJsonLoggingPolicy`) added to `AzureOpenAIClientOptions` only when a debug flag is set — a clean way to inspect the exact bytes on the wire without changing the agent code.

#### Pretty-printing & syntax highlighting

The wire JSON is compact single-line bytes, which is unreadable for anything but the tiniest payload. `JsonConsole.Format` re-indents it and adds **ANSI syntax highlighting** in a single pass over the bytes using `Utf8JsonReader` (no external dependencies):

- property names, string values, numbers, `true`/`false`/`null`, and punctuation each get their own colour;
- strings are re-serialized with `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` so unicode (e.g. em dashes in the instructions) stays readable;
- colour is emitted only when writing to a real terminal — it auto-disables when output is redirected/piped or when the [`NO_COLOR`](https://no-color.org/) environment variable is set;
- if the body isn't valid JSON, it's printed unchanged.

Use `--debug-raw` when you need the exact unformatted bytes (e.g. to diff or replay a request) in addition to the pretty view.

### Stateful vs Stateless (`--stateless`)

By default the Agent Framework runs the Responses API in **stateful** mode: the first request sends the full input, and every later request sends only the *new* delta plus a `previous_response_id` pointing at the server-stored conversation. The transcript lives on the service, so `--debug` shows only the incremental message each turn.

Pass `--stateless` (or `CODING_AGENT_STATELESS=1`) to flip to **stateless** mode:

```powershell
dotnet run --project src/CodingAgent.App -- --stateless --debug
```

Now every request carries the **entire transcript** (all prior user/assistant/tool messages) and there is no `previous_response_id` — exactly like the Chat Completions API. This makes context management fully visible under `--debug`.

The only switch required is disabling server-side storage:

```csharp
var chatOptions = new ChatOptions
{
    Instructions = systemPrompt,
    Tools = tools,
    RawRepresentationFactory = _ => new CreateResponseOptions { StoredOutputEnabled = false },
};
var agentOptions = new ChatClientAgentOptions { Name = "CodingAgent", ChatOptions = chatOptions };
agent = responseClient.AsAIAgent(agentOptions, model: deploymentName);
```

Setting `StoredOutputEnabled = false` (`"store": false` on the wire) is sufficient: with no retrievable server-side response to chain against, the framework automatically keeps the transcript client-side and resends it every turn. A custom `ChatHistoryProvider` is **not** required (and no in-memory implementation ships out of the box).

---

## What You Learned

- `AsAIAgent` on a Responses client wraps the model into a tool-capable agent
- `AgentSession` holds multi-turn conversation state
- System prompt = the agent's core identity/behavior
- Instructions file = additional project-specific context
- By default the Responses API is **stateful** (`previous_response_id` chaining); `--stateless` (`store: false`) resends the full history each call, like Chat Completions
- A `PipelinePolicy` can tap the raw wire JSON; a tiny `Utf8JsonReader`-based formatter (`JsonConsole`) pretty-prints and syntax-highlights it for readable `--debug` output

---

**Next:** [Lesson 2: Editing Tools →](./02-editing-tools.md)
