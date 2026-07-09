# Lesson 4: Skills

## Concept

Skills are **modular, reusable capabilities** that extend the agent's expertise on demand. Instead of stuffing everything into the system prompt (expensive, noisy), skills use **progressive disclosure**:

| Level | When Loaded | Token Cost | Content |
|-------|-------------|------------|---------|
| **Metadata** | Always (at startup) | ~50 tokens/skill | Name + description in system prompt |
| **Instructions** | When triggered | ~500-2000 tokens | Full SKILL.md with workflows and guidance |
| **Resources** | As needed | Varies | Referenced files, templates, scripts |

This pattern is inspired by [Anthropic's Agent Skills architecture](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/overview). The key insight: **the agent always knows what skills exist** (metadata), but only loads the full instructions **when it decides the skill is relevant**.

### How It Works

1. On startup, all skill metadata (name + description) is injected into the system prompt
2. The agent sees a task that matches a skill's description
3. The agent calls the `LoadSkill` tool to read the full instructions
4. The instructions guide the agent's approach to the task

This is token-efficient: 10 skills cost ~500 tokens in metadata, but you'd need 10,000+ tokens to load all their instructions upfront.

---

## Skills Folder Structure

```
skills/
├── refactor/
│   └── SKILL.md            ← YAML frontmatter (always loaded) + instructions (on demand)
├── fix-bug/
│   └── SKILL.md
└── add-feature/
    └── SKILL.md
```

Each skill is a directory containing a single **`SKILL.md`** file. Following the
[Agent Skills spec](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/overview),
the file has two parts:

1. **YAML frontmatter** (between `---` fences) with `name` and `description` — always loaded into the system prompt.
2. **Markdown body** — the full instructions, loaded only when the skill is triggered.

**`SKILL.md`** example:
```markdown
---
name: refactor
description: >
  Restructure existing code to improve readability, reduce duplication,
  or improve performance. Use when the user asks to refactor, clean up,
  simplify, or reorganize code.
---

# Refactor Skill

## Workflow

1. Read the target code using the context agent
2. Identify the refactoring pattern (extract method, rename, simplify conditional, etc.)
3. Explain the proposed change to the user
4. Apply the edit using the EditFile tool
5. Verify the change doesn't break anything by reading surrounding code

## Principles

- Preserve behavior: refactoring must not change what the code does
- Small steps: make one change at a time
- Name things well: clarity over brevity

## Common Patterns

- **Extract method**: Pull repeated logic into a named method
- **Inline temp**: Remove unnecessary variables
- **Simplify conditional**: Replace nested if/else with guard clauses
```

---

## Copilot Prompt

> **Prompt:**
>
> Add a skills system to the coding agent. Create the following:
>
> 1. **`src/CodingAgent.App/Skills/SkillLoader.cs`** — a class that:
>    - On construction, scans a `skills/` folder for subdirectories
>    - Each subdirectory must contain a single `SKILL.md` file with YAML frontmatter (`name` and `description` fields between `---` fences) followed by the instruction body
>    - Exposes `GetSkillMetadataSummary()` → returns a formatted string of all skill names + descriptions (for injection into the system prompt)
>    - Exposes `LoadSkill(string skillName)` → reads and returns the full contents of that skill's `SKILL.md`. Returns an error if skill not found.
>
> 2. **`skills/refactor/SKILL.md`** — a sample refactoring skill.
>
> 3. **`skills/fix-bug/SKILL.md`** — a sample bug-fixing skill.
>
> 4. **Update `Program.cs`** to:
>    - Instantiate `SkillLoader` pointing at the `skills/` directory (relative to the current working directory, since skills belong to the codebase being worked on)
>    - Append `skillLoader.GetSkillMetadataSummary()` to the system prompt (so the agent always knows what skills are available)
>    - Register `skillLoader.LoadSkill` as a function tool via `AIFunctionFactory.Create`
>    - The agent will call `LoadSkill("refactor")` when it determines the refactor skill is relevant
>
> Parse the YAML frontmatter with simple string splitting (no external YAML library needed — read the block between the leading `---` fences and pull out the `name:` and `description:` lines).

---

## Expected Outcome

**`src/CodingAgent.App/Skills/SkillLoader.cs`**:

```csharp
using System.ComponentModel;

namespace CodingAgent.App.Skills;

public sealed class SkillLoader
{
    private readonly string _skillsDirectory;
    private readonly Dictionary<string, SkillMetadata> _skills = new();

    public SkillLoader(string skillsDirectory)
    {
        _skillsDirectory = skillsDirectory;
        LoadAllMetadata();
    }

    private void LoadAllMetadata()
    {
        if (!Directory.Exists(_skillsDirectory)) return;

        foreach (var dir in Directory.GetDirectories(_skillsDirectory))
        {
            var skillPath = Path.Combine(dir, "SKILL.md");
            if (!File.Exists(skillPath)) continue;

            var metadata = ParseFrontmatter(File.ReadAllText(skillPath));
            if (string.IsNullOrEmpty(metadata.Name)) continue;

            metadata.Directory = dir;
            _skills[metadata.Name] = metadata;
        }
    }

    public string GetSkillMetadataSummary()
    {
        if (_skills.Count == 0) return "";

        var lines = new List<string> { "\n## Available Skills\n" };
        foreach (var skill in _skills.Values)
        {
            lines.Add($"- **{skill.Name}**: {skill.Description}");
        }
        lines.Add("\nTo use a skill, call the LoadSkill tool with the skill name.");
        return string.Join("\n", lines);
    }

    [Description("Load detailed instructions for a skill. Call this when a user's request matches a skill description.")]
    public string LoadSkill(
        [Description("Name of the skill to load")] string skillName)
    {
        if (!_skills.TryGetValue(skillName, out var metadata))
            return $"Error: Skill '{skillName}' not found. Available: {string.Join(", ", _skills.Keys)}";

        var skillPath = Path.Combine(metadata.Directory, "SKILL.md");
        if (!File.Exists(skillPath))
            return $"Error: SKILL.md not found for skill '{skillName}'.";

        return File.ReadAllText(skillPath);
    }

    // Reads the YAML frontmatter block between the leading `---` fences of a
    // SKILL.md file and extracts the `name` and `description` fields. Supports
    // folded values (`>`) that continue on indented following lines.
    private static SkillMetadata ParseFrontmatter(string content)
    {
        var normalized = content.Replace("\r\n", "\n");
        if (!normalized.StartsWith("---\n"))
            return new SkillMetadata();

        var end = normalized.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (end < 0) return new SkillMetadata();

        var frontmatter = normalized[4..end];

        var name = "";
        var description = "";
        var readingDescription = false;

        foreach (var line in frontmatter.Split('\n'))
        {
            if (line.StartsWith("name:"))
            {
                name = line["name:".Length..].Trim();
                readingDescription = false;
            }
            else if (line.StartsWith("description:"))
            {
                description = line["description:".Length..].Trim().TrimStart('>').Trim();
                readingDescription = true;
            }
            else if (readingDescription && (line.StartsWith(" ") || line.StartsWith("\t")))
            {
                description += " " + line.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(line))
            {
                readingDescription = false;
            }
        }

        return new SkillMetadata { Name = name, Description = description.Trim() };
    }
}

public sealed class SkillMetadata
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Directory { get; set; } = "";
}
```

**Updated system prompt injection in `Program.cs`**:

```csharp
using CodingAgent.App.Skills;

// Skills live in the working directory (the codebase being worked on)
var skillLoader = new SkillLoader("skills");
systemPrompt += skillLoader.GetSkillMetadataSummary();

// Add LoadSkill to the tools list
var mainTools = new[]
{
    // ... existing tools ...
    AIFunctionFactory.Create(skillLoader.LoadSkill),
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
> Refactor the FileTools class to separate read-only and write tools into different files
```

The agent should:
1. Recognize this matches the "refactor" skill
2. Call `LoadSkill("refactor")` to get detailed refactoring instructions
3. Follow those instructions (read code → propose change → apply edit)

---

## What You Learned

- **Progressive disclosure** keeps token costs low — metadata is cheap, full instructions are loaded on demand
- Skills are a **composition pattern**: each skill bundles expertise that would otherwise need to be in the main prompt
- The agent **decides** when a skill is relevant based on metadata descriptions
- Skills are file-based and easy to add/edit without changing code
- This pattern scales: you can have dozens of skills with minimal base cost

---

## Final Architecture

```
┌──────────────────────────────────────────────────────────────┐
│  System Prompt                                                │
│  ├── .agent/system-prompt.md (base identity)                 │
│  ├── .github/copilot-instructions.md (project context)       │
│  └── Skill Metadata (always loaded, ~50 tokens each)         │
│       ├── refactor: "Restructure existing code..."           │
│       ├── fix-bug: "Diagnose and fix bugs..."                │
│       └── add-feature: "Implement new functionality..."     │
├──────────────────────────────────────────────────────────────┤
│  Main Agent                                                   │
│  Tools: Find, Read, List, Create, Edit, Delete,              │
│         GatherContext, LoadSkill                              │
│                      │                                        │
│            ┌─────────┴─────────┐                             │
│            ▼                   ▼                              │
│  ┌──────────────────┐  ┌──────────────┐                     │
│  │  Context Agent   │  │  Skills      │                      │
│  │  (Find relevant  │  │  (JIT loaded │                      │
│  │   codebase ctx)  │  │   expertise) │                      │
│  └──────────────────┘  └──────────────┘                     │
└──────────────────────────────────────────────────────────────┘
```

---

## Workshop Complete! 🎉

You've built a coding agent with:
1. ✅ Interactive chat loop with Azure OpenAI
2. ✅ File system tools (read/write/search)
3. ✅ Context sub-agent for intelligent code discovery
4. ✅ Skills system with progressive disclosure

### Next Steps (on your own)

- Add streaming responses (`RunStreamingAsync`) for better UX
- Implement tool approval for destructive operations
- Add a `plan` skill that creates a multi-step plan before executing
- Connect to MCP servers for additional tool integrations
- Add middleware for logging, rate limiting, or cost tracking
