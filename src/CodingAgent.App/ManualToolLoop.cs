using Microsoft.Extensions.AI;
using OpenAI.Responses;

namespace CodingAgent.App;

/// <summary>Result of a single user turn driven by <see cref="ManualToolLoop"/>.</summary>
internal sealed record ManualTurnResult(string Text, int InputTokens, int OutputTokens, int Iterations);

/// <summary>
/// Drives the agentic loop explicitly on top of a raw <see cref="IChatClient"/> (which does
/// <b>no</b> automatic function invocation): ask the model → run any tool calls → feed the
/// results back → repeat until the model answers with no more tool calls.
/// <para>
/// The full transcript is kept client-side and server-side storage is disabled
/// (<c>StoredOutputEnabled = false</c>), so the loop is inherently stateless.
/// </para>
/// </summary>
internal sealed class ManualToolLoop
{
    private readonly IChatClient _chatClient;
    private readonly ChatOptions _options;
    private readonly IReadOnlyDictionary<string, AIFunction> _functions;
    private readonly bool _debug;
    private readonly List<ChatMessage> _history = [];

    public ManualToolLoop(
        IChatClient chatClient,
        string systemPrompt,
        string deploymentName,
        IReadOnlyList<AIFunction> functions,
        bool debug)
    {
        _chatClient = chatClient;
        _debug = debug;
        _functions = functions.ToDictionary(f => f.Name);
        _options = new ChatOptions
        {
            ModelId = deploymentName,
            Instructions = systemPrompt,
            Tools = [.. functions],
            // Keep the transcript client-side (no server-side response chaining).
            RawRepresentationFactory = _ => new CreateResponseOptions { StoredOutputEnabled = false },
        };
    }

    public async Task<ManualTurnResult> RunTurnAsync(string userInput, CancellationToken cancellationToken = default)
    {
        _history.Add(new ChatMessage(ChatRole.User, userInput));

        var inputTokens = 0;
        var outputTokens = 0;
        var iterations = 0;

        while (true)
        {
            iterations++;
            if (_debug) Console.WriteLine($"----- loop iteration {iterations} -----");

            // 1. Ask the model what to do next.
            var response = await _chatClient.GetResponseAsync(_history, _options, cancellationToken);
            _history.AddRange(response.Messages);

            inputTokens += (int)(response.Usage?.InputTokenCount ?? 0);
            outputTokens += (int)(response.Usage?.OutputTokenCount ?? 0);

            // 2. Any tool calls?
            var calls = response.Messages
                .SelectMany(m => m.Contents)
                .OfType<FunctionCallContent>()
                .ToList();

            // 3. None => final answer, loop ends.
            if (calls.Count == 0)
                return new ManualTurnResult(response.Text, inputTokens, outputTokens, iterations);

            // 4. Execute each tool and feed the result back as a Tool message, then loop.
            foreach (var call in calls)
            {
                if (_debug)
                {
                    var args = call.Arguments is null
                        ? ""
                        : string.Join(", ", call.Arguments.Select(a => $"{a.Key}={a.Value}"));
                    Console.WriteLine($"  \u2192 tool call: {call.Name}({args})");
                }

                object? result;
                if (_functions.TryGetValue(call.Name, out var function))
                {
                    result = await function.InvokeAsync(new AIFunctionArguments(call.Arguments), cancellationToken);
                }
                else
                {
                    result = $"Error: unknown tool '{call.Name}'.";
                }

                if (_debug) Console.WriteLine($"  \u2190 tool result: {result}");

                _history.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, result)]));
            }
        }
    }
}
