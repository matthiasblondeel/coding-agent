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

namespace CodingAgent.App.Tools;

public static class FileTools
{
    [Description("Search for files matching a glob pattern in the working directory.")]
    public static string FindFiles(
        [Description("Glob pattern like '*.cs' or '**/*.json'")] string globPattern,
        [Description("Directory to search in (defaults to current directory)")] string? directory = null)
    {
        var dir = directory ?? Directory.GetCurrentDirectory();
        var files = Directory.GetFiles(dir, globPattern, SearchOption.AllDirectories);
        return files.Length == 0
            ? "No files found."
            : string.Join("\n", files.Select(f => Path.GetRelativePath(dir, f)));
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

**Updated `Program.cs`** (tool registration section):

```csharp
using Microsoft.Extensions.AI;
using CodingAgent.App.Tools;

// Create tools
var tools = new[]
{
    AIFunctionFactory.Create(FileTools.FindFiles),
    AIFunctionFactory.Create(FileTools.ReadFile),
    AIFunctionFactory.Create(FileTools.ListDirectory),
    AIFunctionFactory.Create(FileTools.CreateFile),
    AIFunctionFactory.Create(FileTools.EditFile),
    AIFunctionFactory.Create(FileTools.DeleteFile),
};

// Create agent with tools (Responses API)
var responseClient = aoaiClient.GetResponsesClient();
AIAgent agent = responseClient.AsAIAgent(
    model: deploymentName,
    instructions: systemPrompt,
    name: "CodingAgent",
    tools: tools);
```

---

## Verify

```powershell
dotnet build CodingAgent.sln
dotnet run --project src/CodingAgent.App
```

Try these interactions:

```
> List the files in the src directory
> Read the file src/CodingAgent.App/Program.cs
> Create a file called hello.txt with the content "Hello, World!"
> Delete hello.txt
```

The agent should call the appropriate tools and report results.

---

## What You Learned

- Function tools are just C# methods with `[Description]` metadata
- `AIFunctionFactory.Create` bridges C# methods into the tool-calling protocol
- The agent autonomously decides *when* to call tools based on the user's request
- Destructive operations should require human approval
- Tool results become part of the conversation, informing the agent's next response

---

**Next:** [Lesson 3: Context Sub-Agent →](./03-context-agent.md)
