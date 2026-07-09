using System.ClientModel.Primitives;
using Azure;
using Azure.AI.OpenAI;
using Azure.Identity;
using CodingAgent.App;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Responses;

// ── Flags ────────────────────────────────────────────────────────────────────
// Debug prints the request/response JSON for every Responses API call plus a
// per-turn message summary; debug-raw additionally dumps the raw wire bytes.
// stateless flips the Responses API from server-side chaining to resending the
// full transcript each turn (like Chat Completions).
var debug = HasFlag("--debug", "CODING_AGENT_DEBUG");
var debugRaw = HasFlag("--debug-raw", "CODING_AGENT_DEBUG_RAW");
var stateless = HasFlag("--stateless", "CODING_AGENT_STATELESS");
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

// ── Build the agent (Responses API) ──────────────────────────────────────────
var responseClient = aoaiClient.GetResponsesClient();

AIAgent agent;
if (stateless)
{
    // Disable server-side storage: with no retrievable response to chain against,
    // the framework keeps the transcript client-side and resends it every turn.
    var chatOptions = new ChatOptions
    {
        Instructions = systemPrompt,
        RawRepresentationFactory = _ => new CreateResponseOptions { StoredOutputEnabled = false },
    };
    var agentOptions = new ChatClientAgentOptions { Name = "CodingAgent", ChatOptions = chatOptions };
    agent = responseClient.AsAIAgent(agentOptions, model: deploymentName);
}
else
{
    agent = responseClient.AsAIAgent(model: deploymentName, instructions: systemPrompt, name: "CodingAgent");
}

var session = await agent.CreateSessionAsync();

// ── REPL ─────────────────────────────────────────────────────────────────────
Console.WriteLine("Coding Agent (type 'exit' to quit)");
Console.WriteLine("─────────────────────────────────");
if (debug) Console.WriteLine($"[mode: {(stateless ? "stateless" : "stateful")} | debug{(debugRaw ? "-raw" : "")}]");

var totalMessages = 0;

while (true)
{
    Console.Write("> ");
    var input = Console.ReadLine();
    if (input is null || input is "exit" or "quit") break;
    if (string.IsNullOrWhiteSpace(input)) continue;

    var response = await agent.RunAsync(input, session);

    Console.WriteLine(response);
    Console.WriteLine();

    var turnMessages = response.Messages?.Count ?? 0;
    totalMessages += turnMessages;

    if (debug)
        PrintTurnSummary(input, response, turnMessages);

    var usage = response.Usage;
    var inTok = usage?.InputTokenCount ?? 0;
    var outTok = usage?.OutputTokenCount ?? 0;
    Console.WriteLine($"[tokens: {inTok}/{outTok} | messages: {totalMessages}]");
}

// ── Helpers ──────────────────────────────────────────────────────────────────
static bool HasFlag(string flag, string envVar) =>
    Environment.GetCommandLineArgs().Contains(flag, StringComparer.OrdinalIgnoreCase) ||
    Environment.GetEnvironmentVariable(envVar) is "1" or "true";

static void PrintTurnSummary(string input, AgentResponse response, int turnMessages)
{
    Console.WriteLine($"===== DEBUG: context added this turn ({turnMessages} message(s)) =====");
    Console.WriteLine($"[user] {input}");
    foreach (var message in response.Messages ?? [])
    {
        foreach (var content in message.Contents)
        {
            switch (content)
            {
                case FunctionCallContent call:
                    var args = call.Arguments is null
                        ? ""
                        : string.Join(", ", call.Arguments.Select(a => $"{a.Key}={a.Value}"));
                    Console.WriteLine($"[{message.Role.Value}] \u2192 tool call: {call.Name}({args})");
                    break;
                case FunctionResultContent result:
                    Console.WriteLine($"[{message.Role.Value}] \u2190 tool result: {result.Result}");
                    break;
                case TextContent text when !string.IsNullOrWhiteSpace(text.Text):
                    Console.WriteLine($"[{message.Role.Value}] {text.Text}");
                    break;
            }
        }
    }
    Console.WriteLine("=====================================================");
}
