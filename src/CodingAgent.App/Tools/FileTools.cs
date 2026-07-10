using System.ComponentModel;
using Microsoft.Extensions.FileSystemGlobbing;
using Microsoft.Extensions.FileSystemGlobbing.Abstractions;

namespace CodingAgent.App.Tools;

/// <summary>
/// File-system tools exposed to the agent as function tools. Each method is a plain
/// C# method decorated with <see cref="DescriptionAttribute"/> metadata so the model
/// knows when and how to call it.
/// </summary>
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

    [Description("Search file contents for a pattern. Returns matching lines in 'file:line: text' format.")]
    public static string GrepSearch(
        [Description("Text pattern to search for (case-insensitive)")] string pattern,
        [Description("File glob to limit the search (e.g., '*.cs'). Null searches all files.")] string? fileGlob = null)
    {
        var dir = Directory.GetCurrentDirectory();
        var files = fileGlob is not null
            ? Directory.GetFiles(dir, fileGlob, SearchOption.AllDirectories)
            : Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories);

        var results = new List<string>();
        foreach (var file in files)
        {
            // Skip build output and VCS noise.
            var rel = Path.GetRelativePath(dir, file).Replace('\\', '/');
            if (rel.Contains("/bin/") || rel.Contains("/obj/") || rel.StartsWith(".git/"))
                continue;

            string[] lines;
            try { lines = File.ReadAllLines(file); }
            catch { continue; } // unreadable / binary file

            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    results.Add($"{rel}:{i + 1}: {lines[i].TrimStart()}");
            }

            if (results.Count > 50) break; // cap the result set
        }

        return results.Count == 0
            ? "No matches found."
            : string.Join("\n", results);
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
