using CodingAgent.App.Tools;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI.Responses;

namespace CodingAgent.App.Agents;

/// <summary>
/// Builds the <b>context sub-agent</b>: a read-only helper whose sole job is to explore the
/// codebase and return the files/snippets relevant to a task. The main coding agent delegates
/// to it via a <c>GatherContext</c> tool so only the relevant context — not the whole codebase —
/// enters the main agent's window.
/// </summary>
public static class ContextAgentFactory
{
    private const string Instructions = """
        You are a codebase reader. Your job is to find files relevant to a given task.
        Use the search and read tools to explore the codebase, then return a summary
        of the relevant files and their key contents. Be selective — only return code
        that is directly relevant to the task. Include file paths and relevant snippets.
        """;

    /// <summary>
    /// Creates a context agent from the shared Responses client, wired with read-only search
    /// tools (find / read / list / grep) and its own reader-focused instructions. The returned
    /// <see cref="AIAgent"/> performs automatic function invocation, so a single
    /// <c>RunAsync</c> call drives its own tool loop internally.
    /// </summary>
    public static AIAgent CreateContextAgent(ResponsesClient responseClient, string model)
    {
        AITool[] tools =
        [
            AIFunctionFactory.Create(FileTools.FindFiles),
            AIFunctionFactory.Create(FileTools.ReadFile),
            AIFunctionFactory.Create(FileTools.ListDirectory),
            AIFunctionFactory.Create(FileTools.GrepSearch),
        ];

        return responseClient.AsAIAgent(
            model: model,
            instructions: Instructions,
            name: "ContextAgent",
            tools: tools);
    }
}
