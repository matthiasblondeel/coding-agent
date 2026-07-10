using System.ClientModel.Primitives;
using System.ComponentModel;
using Azure;
using Azure.AI.OpenAI;
using Azure.Identity;
using CodingAgent.App;
using CodingAgent.App.Agents;
using CodingAgent.App.Tools;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

// ── Flags ────────────────────────────────────────────────────────────────────
// Debug prints the request/response JSON for every Responses API call plus a
// per-turn tool-loop summary; debug-raw additionally dumps the raw wire bytes.
var debug = HasFlag("--debug", "CODING_AGENT_DEBUG");
var debugRaw = HasFlag("--debug-raw", "CODING_AGENT_DEBUG_RAW");
if (debugRaw) debug = true;

// ── Resolve the agent's home directory ───────────────────────────────────────
// The agent's own identity (.agent/system-prompt.md) and credentials
// (appsettings.json) travel with the agent, so they resolve relative to the
// binary location — not the current working directory. That lets you cd into any
// codebase and run the agent against it while it keeps its own settings.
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

// ── Configuration (from the agent home) ──────────────────────────────────────
var config = new ConfigurationBuilder()
    .SetBasePath(agentHome)
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var endpoint = config["AzureOpenAI:Endpoint"]
    ?? throw new InvalidOperationException("Missing config 'AzureOpenAI:Endpoint'.");
var deploymentName = config["AzureOpenAI:DeploymentName"]
    ?? throw new InvalidOperationException("Missing config 'AzureOpenAI:DeploymentName'.");
var apiKey = config["AzureOpenAI:ApiKey"];

// ── Azure OpenAI client ──────────────────────────────────────────────────────
var clientOptions = new AzureOpenAIClientOptions();
if (debug)
    clientOptions.AddPolicy(new RawJsonLoggingPolicy(debugRaw), PipelinePosition.PerCall);

var aoaiClient = string.IsNullOrEmpty(apiKey)
    ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential(), clientOptions)
    : new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(apiKey), clientOptions);

// ── System prompt ────────────────────────────────────────────────────────────
// Identity comes from the agent home; project instructions come from the cwd.
var systemPrompt = File.ReadAllText(Path.Combine(agentHome, ".agent", "system-prompt.md"));
var projectInstructions = Path.Combine(Directory.GetCurrentDirectory(), ".github", "copilot-instructions.md");
if (File.Exists(projectInstructions))
    systemPrompt += "\n\n" + File.ReadAllText(projectInstructions);

// ── Build the tool set ───────────────────────────────────────────────────────
// Read-only tools run freely; destructive ones are wrapped so they require
// human approval before executing.
static AIFunction RequireApproval(AIFunction inner) => new ApprovalAIFunction(inner);

// The Responses client is shared by the main tool loop and the context sub-agent.
var responseClient = aoaiClient.GetResponsesClient();

// ── Context sub-agent ────────────────────────────────────────────────────────
// A read-only helper agent that searches the codebase and returns only the
// relevant snippets. The main agent delegates to it via the GatherContext tool,
// keeping the main window free of raw search noise.
var contextAgent = ContextAgentFactory.CreateContextAgent(responseClient, deploymentName);

[Description("Find relevant codebase context for a task. Delegates to a reader sub-agent and returns relevant file snippets.")]
async Task<string> GatherContext(
    [Description("Description of the task to find context for")] string taskDescription)
{
    var result = await contextAgent.RunAsync($"Find relevant code for this task: {taskDescription}");
    var text = result.Text;
    return string.IsNullOrWhiteSpace(text) ? "No relevant context found." : text;
}

var functions = new AIFunction[]
{
    AIFunctionFactory.Create(FileTools.FindFiles),
    AIFunctionFactory.Create(FileTools.ReadFile),
    AIFunctionFactory.Create(FileTools.ListDirectory),
    AIFunctionFactory.Create(GatherContext),
    RequireApproval(AIFunctionFactory.Create(FileTools.CreateFile)),
    RequireApproval(AIFunctionFactory.Create(FileTools.EditFile)),
    RequireApproval(AIFunctionFactory.Create(FileTools.DeleteFile)),
};

// ── Build the manual tool loop (Responses API, raw IChatClient) ──────────────
// AsIChatClient() = raw chat client, NO automatic function invocation. We drive
// the call model → run tools → feed results → repeat loop ourselves, keeping the
// whole transcript client-side (inherently stateless).
var chatClient = responseClient.AsIChatClient();
var loop = new ManualToolLoop(chatClient, systemPrompt, deploymentName, functions, debug);

// ── REPL ─────────────────────────────────────────────────────────────────────
Console.WriteLine("Coding Agent (type 'exit' to quit)");
Console.WriteLine("─────────────────────────────────");
if (debug) Console.WriteLine($"[mode: stateless | debug{(debugRaw ? "-raw" : "")}]");

while (true)
{
    Console.Write("> ");
    var input = Console.ReadLine();
    if (input is null || input is "exit" or "quit") break;
    if (string.IsNullOrWhiteSpace(input)) continue;

    var result = await loop.RunTurnAsync(input);

    Console.WriteLine(result.Text);
    Console.WriteLine();
    Console.WriteLine($"[tokens: {result.InputTokens}/{result.OutputTokens} | tool-loops: {result.Iterations}]");
}

// ── Helpers ──────────────────────────────────────────────────────────────────
static bool HasFlag(string flag, string envVar) =>
    Environment.GetCommandLineArgs().Contains(flag, StringComparer.OrdinalIgnoreCase) ||
    Environment.GetEnvironmentVariable(envVar) is "1" or "true";
