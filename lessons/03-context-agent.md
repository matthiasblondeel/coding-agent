# Lesson 3: Context Sub-Agent

## Concept

A coding agent needs to understand the codebase it's working in. But loading the entire codebase into context is impractical — it would blow the token budget. Instead, we use a **context sub-agent**: a separate agent whose job is to find and return the relevant files for the current task.

This introduces the **multi-agent pattern**:
- **Main Agent** (coding): has editing tools, writes code
- **Context Agent** (reader): has search tools, finds relevant context

The main agent delegates "find me the relevant code" to the context agent, receives the results, and then proceeds with its coding task.

### Why a Sub-Agent?

| Approach | Problem |
|----------|---------|
| Load everything | Token limit exceeded |
| User picks files | Slow, error-prone |
| Keyword search | Misses semantic relevance |
| **Sub-agent** | Uses LLM reasoning to find relevant context |

The context agent can reason about *what* to search for, execute multiple searches, read candidate files, and return only the relevant portions.

---

## Copilot Prompt

> **Prompt:**
>
> Add a context sub-agent to the coding agent. Create `src/CodingAgent.App/Agents/ContextAgent.cs`:
>
> 1. Create a `ContextAgentFactory` class with a method `CreateContextAgent` that:
>    - Creates a new agent from the same Responses client (`responseClient.AsAIAgent(model: deploymentName, ...)`) but with its own instructions:
>      "You are a codebase reader. Your job is to find files relevant to a given task. Use the search and read tools to explore the codebase, then return a summary of the relevant files and their contents. Be selective — only return code that is directly relevant."
>    - Gives it these tools: `FindFiles`, `ReadFile`, `ListDirectory`, and a new `GrepSearch` tool
>    - Returns the configured agent
>
> 2. Add a new tool `GrepSearch(string pattern, string? fileGlob = null)` to `FileTools.cs` that searches file contents using a simple string match across all files (or files matching the glob). Returns matching lines with file paths and line numbers.
>
> 3. Update `Program.cs` to:
>    - Create the context agent using the factory
>    - Add a new tool `GatherContext` for the main agent that:
>      - Takes a `taskDescription` parameter
>      - Internally calls `contextAgent.RunAsync($"Find relevant code for: {taskDescription}")` 
>      - Returns the context agent's response (the relevant file contents)
>    - Register `GatherContext` as a tool on the main agent
>
> The main agent can now call `GatherContext("implement user authentication")` and get back relevant file snippets without needing to search itself.

---

## Expected Outcome

**`src/CodingAgent.App/Tools/FileTools.cs`** — add `GrepSearch`:

```csharp
[Description("Search file contents for a pattern. Returns matching lines with file:line format.")]
public static string GrepSearch(
    [Description("Text pattern to search for")] string pattern,
    [Description("File glob to limit search (e.g., '*.cs'). Null searches all files.")] string? fileGlob = null)
{
    var dir = Directory.GetCurrentDirectory();
    var files = fileGlob is not null
        ? Directory.GetFiles(dir, fileGlob, SearchOption.AllDirectories)
        : Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories);

    var results = new List<string>();
    foreach (var file in files)
    {
        var lines = File.ReadAllLines(file);
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                var relativePath = Path.GetRelativePath(dir, file);
                results.Add($"{relativePath}:{i + 1}: {lines[i].TrimStart()}");
            }
        }
        if (results.Count > 50) break; // Limit results
    }

    return results.Count == 0
        ? "No matches found."
        : string.Join("\n", results);
}
```

**`src/CodingAgent.App/Agents/ContextAgent.cs`**:

```csharp
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI.Responses;
using CodingAgent.App.Tools;

namespace CodingAgent.App.Agents;

public static class ContextAgentFactory
{
    private const string Instructions = """
        You are a codebase reader. Your job is to find files relevant to a given task.
        Use the search and read tools to explore the codebase, then return a summary
        of the relevant files and their key contents. Be selective — only return code
        that is directly relevant to the task. Include file paths and relevant snippets.
        """;

    public static AIAgent CreateContextAgent(ResponsesClient responseClient, string model)
    {
        var tools = new AITool[]
        {
            AIFunctionFactory.Create(FileTools.FindFiles),
            AIFunctionFactory.Create(FileTools.ReadFile),
            AIFunctionFactory.Create(FileTools.ListDirectory),
            AIFunctionFactory.Create(FileTools.GrepSearch),
        };

        return responseClient.AsAIAgent(
            model: model,
            instructions: Instructions,
            name: "ContextAgent",
            tools: tools);
    }
}
```

**Updated `Program.cs`** — add context gathering:

```csharp
using CodingAgent.App.Agents;

// Create context sub-agent (shares the same Responses client)
var responseClient = aoaiClient.GetResponsesClient();
var contextAgent = ContextAgentFactory.CreateContextAgent(responseClient, deploymentName);

// Create a tool that delegates to the context agent
[Description("Find relevant codebase context for a task. Returns relevant file snippets.")]
static async Task<string> GatherContext(
    [Description("Description of the task to find context for")] string taskDescription)
{
    var result = await contextAgent.RunAsync(
        $"Find relevant code for this task: {taskDescription}");
    return result?.ToString() ?? "No relevant context found.";
}

// Add GatherContext to the main agent's tools
var mainTools = new[]
{
    AIFunctionFactory.Create(FileTools.FindFiles),
    AIFunctionFactory.Create(FileTools.ReadFile),
    AIFunctionFactory.Create(FileTools.ListDirectory),
    AIFunctionFactory.Create(FileTools.CreateFile),
    AIFunctionFactory.Create(FileTools.EditFile),
    AIFunctionFactory.Create(FileTools.DeleteFile),
    AIFunctionFactory.Create(GatherContext),
};
```

---

## Verify

```powershell
dotnet build CodingAgent.sln
dotnet run --project src/CodingAgent.App
```

Try:

```
> I want to add a new configuration option. Find the relevant code first, then suggest where to add it.
```

The agent should:
1. Call `GatherContext` → which triggers the context agent
2. Context agent searches for config-related files
3. Main agent receives the context and makes its suggestion

---

## What You Learned

- **Multi-agent delegation**: one agent can invoke another as a tool
- **Separation of concerns**: reading/searching vs. coding are different skills
- **Token efficiency**: only relevant context enters the main agent's window
- The context agent has its own tool set (read-only) and instructions
- Sub-agents are stateless by default — each call is independent

---

## Architecture So Far

```
┌─────────────────────────────────────────────┐
│  Main Agent (CodingAgent)                   │
│  Tools: Find, Read, List, Create, Edit,     │
│         Delete, GatherContext                │
│                      │                      │
│                      ▼                      │
│         ┌─────────────────────┐             │
│         │  Context Agent      │             │
│         │  Tools: Find, Read, │             │
│         │         List, Grep  │             │
│         └─────────────────────┘             │
└─────────────────────────────────────────────┘
```

---

**Next:** [Lesson 4: Skills →](./04-skills.md)
