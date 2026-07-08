# Lesson 2: Editing Tools

## Concept

An agent without tools is just a chatbot. **Function tools** let the agent interact with the real world — in our case, the file system. When the agent decides it needs to read or modify a file, it calls a tool, gets the result, and uses that to continue reasoning.

Microsoft Agent Framework makes this simple:
1. Write a regular C# method
2. Decorate it with `[Description]` attributes
3. Wrap it with `AIFunctionFactory.Create`
4. Pass it to the agent

The framework handles the tool-calling protocol automatically: the LLM returns a tool-call request → the framework invokes your method → the result is sent back to the LLM.

### Tools We'll Add

| Tool | Purpose | Destructive? |
|------|---------|:---:|
| `FindFiles` | Glob-search for files by pattern | No |
| `ReadFile` | Read file contents | No |
| `CreateFile` | Create a new file | Yes |
| `EditFile` | Replace text in an existing file | Yes |
| `DeleteFile` | Delete a file | Yes |
| `ListDirectory` | List files/folders in a directory | No |

### Tool Approval

For destructive tools (create/edit/delete), we'll add a simple human-in-the-loop confirmation before the agent executes them. This teaches participants the principle that agents should ask before acting.

---

## Copilot Prompt

> **Prompt:**
>
> Add file-system tools to the coding agent. Create a new file `src/CodingAgent.App/Tools/FileTools.cs` with the following static methods, each decorated with `[Description]` attributes:
>
> 1. `FindFiles(string globPattern, string? directory = null)` — searches for files matching a glob pattern (using `Directory.GetFiles` with `SearchOption.AllDirectories`). Returns file paths relative to the working directory.
> 2. `ReadFile(string filePath)` — reads and returns the full content of a file. Returns an error message if the file doesn't exist.
> 3. `ListDirectory(string? path = null)` — lists files and subdirectories at the given path (defaults to current directory). Returns names with indicators (/ for directories).
> 4. `CreateFile(string filePath, string content)` — creates a new file with the given content. Fails if file already exists. Returns confirmation or error.
> 5. `EditFile(string filePath, string oldText, string newText)` — replaces exactly one occurrence of `oldText` with `newText` in the file. Returns confirmation or error if not found/multiple matches.
> 6. `DeleteFile(string filePath)` — deletes a file. Returns confirmation or error.
>
> Then update `Program.cs` to:
> - Create `AIFunction` instances from each method using `AIFunctionFactory.Create`
> - Pass them as the `tools` parameter when creating the agent
> - Add a simple approval mechanism: before any destructive tool (Create/Edit/Delete) executes, print the tool name and arguments, then ask the user to confirm (y/n). Use the Agent Framework's tool approval pattern if available, otherwise wrap the methods.
>
> Keep all tool methods in a `FileTools` static class under the `CodingAgent.App.Tools` namespace.

---

## Expected Outcome

**`src/CodingAgent.App/Tools/FileTools.cs`** should look roughly like:

```csharp
using System.ComponentModel;
using System.IO;
using Microsoft.Extensions.FileSystemGlobbing;
using Microsoft.Extensions.FileSystemGlobbing.Abstractions;

namespace CodingAgent.App.Tools;

public static class FileTools
{
    [Description("Search for files matching a glob pattern (supports '*', '?' and '**'). A bare filename pattern like '*.cs' searches recursively.")]
    public static string FindFiles(
        [Description("Glob pattern like '*.cs', 'src/*.json' or '**/*.md'")] string globPattern,
        [Description("Directory to search in (defaults to current directory)")] string? directory = null)
    {
        var dir = directory ?? Directory.GetCurrentDirectory();
        if (!Directory.Exists(dir))
            return $"Error: Directory '{dir}' not found.";

        // A bare filename pattern (no path part) searches recursively.
        var pattern = globPattern.Replace('\\', '/');
        if (!pattern.Contains('/'))
            pattern = "**/" + pattern;

        var matcher = new Matcher();
        matcher.AddInclude(pattern);
        var result = matcher.Execute(new DirectoryInfoWrapper(new DirectoryInfo(dir)));

        return result.HasMatches
            ? string.Join("\n", result.Files.Select(f => f.Path))
            : "No files found.";
    }

    [Description("Read the full content of a file.")]
    public static string ReadFile(
        [Description("Path to the file to read")] string filePath)
    {
        if (!File.Exists(filePath))
            return $"Error: File '{filePath}' not found.";
        return File.ReadAllText(filePath);
    }

    [Description("List files and subdirectories at the given path.")]
    public static string ListDirectory(
        [Description("Directory path (defaults to current directory)")] string? path = null)
    {
        var dir = path ?? Directory.GetCurrentDirectory();
        if (!Directory.Exists(dir))
            return $"Error: Directory '{dir}' not found.";

        var entries = Directory.GetFileSystemEntries(dir)
            .Select(e => Directory.Exists(e) ? Path.GetFileName(e) + "/" : Path.GetFileName(e));
        return string.Join("\n", entries);
    }

    [Description("Create a new file with the given content. Fails if file already exists.")]
    public static string CreateFile(
        [Description("Path for the new file")] string filePath,
        [Description("Content to write to the file")] string content)
    {
        if (File.Exists(filePath))
            return $"Error: File '{filePath}' already exists.";

        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(filePath, content);
        return $"Created: {filePath}";
    }

    [Description("Replace exactly one occurrence of oldText with newText in a file.")]
    public static string EditFile(
        [Description("Path to the file to edit")] string filePath,
        [Description("Text to find (must match exactly once)")] string oldText,
        [Description("Replacement text")] string newText)
    {
        if (!File.Exists(filePath))
            return $"Error: File '{filePath}' not found.";

        var content = File.ReadAllText(filePath);
        var count = content.Split(oldText).Length - 1;
        if (count == 0) return "Error: oldText not found in file.";
        if (count > 1) return $"Error: oldText found {count} times. Must match exactly once.";

        content = content.Replace(oldText, newText);
        File.WriteAllText(filePath, content);
        return $"Edited: {filePath}";
    }

    [Description("Delete a file.")]
    public static string DeleteFile(
        [Description("Path to the file to delete")] string filePath)
    {
        if (!File.Exists(filePath))
            return $"Error: File '{filePath}' not found.";

        File.Delete(filePath);
        return $"Deleted: {filePath}";
    }
}
```

> **Gotcha — don't use `Directory.GetFiles` for globs.** Its `searchPattern` doesn't understand `**` or path separators, so a pattern like `**/*.json` or `.github/**` throws `IOException: The filename, directory name, or volume label syntax is incorrect`. Use `Microsoft.Extensions.FileSystemGlobbing.Matcher` instead — it supports `*`, `?`, and `**`. Add the package (its version must match what the Agent Framework already pulls in, e.g. `10.0.6`):
>
> ```xml
> <PackageReference Include="Microsoft.Extensions.FileSystemGlobbing" />
> ```

### Tool approval via a `DelegatingAIFunction`

Rather than duplicating each destructive method, wrap its `AIFunction` in a small `DelegatingAIFunction`. This preserves the tool's name, description, and JSON schema while injecting a confirmation prompt before the real method runs — and it returns a message (instead of throwing) when denied, so the model can react gracefully:

```csharp
using Microsoft.Extensions.AI;

static AIFunction RequireApproval(AIFunction inner) => new ApprovalAIFunction(inner);

internal sealed class ApprovalAIFunction(AIFunction inner) : DelegatingAIFunction(inner)
{
    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        Console.WriteLine($"⚠ Tool requires approval: {Name}");
        foreach (var arg in arguments)
            Console.WriteLine($"    {arg.Key} = {arg.Value}");
        Console.Write("Approve? (y/n) ");

        if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
            return $"Denied by user: '{Name}' was not executed.";

        return await base.InvokeCoreAsync(arguments, cancellationToken);
    }
}
```

**Updated `Program.cs`** — register the tools (destructive ones wrapped for approval):

```csharp
using Microsoft.Extensions.AI;
using CodingAgent.App.Tools;

var functions = new AIFunction[]
{
    AIFunctionFactory.Create(FileTools.FindFiles),
    AIFunctionFactory.Create(FileTools.ReadFile),
    AIFunctionFactory.Create(FileTools.ListDirectory),
    RequireApproval(AIFunctionFactory.Create(FileTools.CreateFile)),
    RequireApproval(AIFunctionFactory.Create(FileTools.EditFile)),
    RequireApproval(AIFunctionFactory.Create(FileTools.DeleteFile)),
};
```

### Exposing the tool loop (now the default)

`AIAgent.RunAsync` hides the **agentic loop**: internally a `FunctionInvokingChatClient` calls the model, invokes any tools it requests, feeds the results back, and calls the model again — repeating until the model replies with no more tool calls. To make that loop explicit, we drop to the raw `IChatClient` (via `AsIChatClient()`, which has **no** automatic function invocation) and drive the loop ourselves in `ManualToolLoop`. This is now the app's **default** run path — no flag required:

```csharp
// AsIChatClient() = raw chat client, NO automatic function invocation.
var chatClient = aoaiClient.GetResponsesClient().AsIChatClient();
var loop = new ManualToolLoop(chatClient, systemPrompt, deploymentName, functions, debug);

var result = await loop.RunTurnAsync(input);
Console.WriteLine(result.Text);
Console.WriteLine($"[tokens: {result.InputTokens}/{result.OutputTokens} | tool-loops: {result.Iterations}]");
```

The core of `ManualToolLoop.RunTurnAsync`:

```csharp
_history.Add(new ChatMessage(ChatRole.User, userInput));

while (true)
{
    // 1. Ask the model what to do next.
    var response = await _chatClient.GetResponseAsync(_history, _options, cancellationToken);
    _history.AddRange(response.Messages);

    // 2. Any tool calls?
    var calls = response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().ToList();

    // 3. None => final answer, loop ends.
    if (calls.Count == 0) return new ManualTurnResult(response.Text, /* ... */);

    // 4. Execute each tool and feed the result back as a Tool message, then loop.
    foreach (var call in calls)
    {
        var result = await _functions[call.Name].InvokeAsync(new AIFunctionArguments(call.Arguments), cancellationToken);
        _history.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, result)]));
    }
}
```

Because we now own the loop and keep the whole transcript client-side (`ChatOptions.RawRepresentationFactory => new CreateResponseOptions { StoredOutputEnabled = false }`), the app is inherently **stateless** — the separate `--stateless` flag from Lesson 1 is no longer needed. With `--debug` you'll see each `loop iteration N`, every tool call/result, and a final `tool-loops: N` count for the turn.

---

## Verify

```powershell
dotnet build CodingAgent.sln
dotnet run --project src/CodingAgent.App
```

Try these interactions:

```
> List the files in the src directory
> Find all markdown files with the glob **/*.md
> Read the file src/CodingAgent.App/Program.cs
> Create a file called hello.txt with the content "Hello, World!"   (approve with y)
> Delete hello.txt   (try denying with n)
```

The agent should call the appropriate tools and report results. Add `--debug` to watch the explicit tool loop iterate.

---

## What You Learned

- Function tools are just C# methods with `[Description]` metadata
- `AIFunctionFactory.Create` bridges C# methods into the tool-calling protocol
- The agent autonomously decides *when* to call tools based on the user's request
- Use `Microsoft.Extensions.FileSystemGlobbing.Matcher` for glob search — `Directory.GetFiles` can't handle `**` or path separators
- Destructive operations should require human approval — a `DelegatingAIFunction` wrapper adds it without touching the tool's schema
- `AIAgent.RunAsync` hides the agentic loop; using the raw `IChatClient` you can drive **call model → run tools → feed results → repeat** yourself and see every iteration
- Tool results become part of the conversation, informing the agent's next response

---

**Next:** [Lesson 3: Context Sub-Agent →](./03-context-agent.md)
