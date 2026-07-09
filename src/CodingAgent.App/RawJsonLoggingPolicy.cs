using System.ClientModel.Primitives;
using System.Text;

namespace CodingAgent.App;

/// <summary>
/// A <see cref="PipelinePolicy"/> that taps the raw wire JSON of every Responses API
/// call and prints it. Added to <c>AzureOpenAIClientOptions</c> only when a debug flag
/// is set, so the agent code itself stays untouched.
/// </summary>
internal sealed class RawJsonLoggingPolicy : PipelinePolicy
{
    private readonly bool _raw;

    public RawJsonLoggingPolicy(bool raw) => _raw = raw;

    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        LogRequest(message);
        ProcessNext(message, pipeline, currentIndex);
        LogResponse(message);
    }

    public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        LogRequest(message);
        await ProcessNextAsync(message, pipeline, currentIndex).ConfigureAwait(false);
        LogResponse(message);
    }

    private void LogRequest(PipelineMessage message)
    {
        var request = message.Request;
        Console.WriteLine();
        Console.WriteLine($"{request.Method} {request.Uri}");

        var body = ReadRequestBody(request);
        if (string.IsNullOrEmpty(body))
            return;

        if (_raw)
            Console.WriteLine(body);
        Console.WriteLine(JsonConsole.Format(body));
    }

    private void LogResponse(PipelineMessage message)
    {
        var response = message.Response;
        if (response is null)
            return;

        var body = response.Content?.ToString();
        if (string.IsNullOrEmpty(body))
            return;

        Console.WriteLine();
        Console.WriteLine($"<-- {response.Status}");
        if (_raw)
            Console.WriteLine(body);
        Console.WriteLine(JsonConsole.Format(body));
    }

    private static string? ReadRequestBody(PipelineRequest request)
    {
        var content = request.Content;
        if (content is null)
            return null;

        using var stream = new MemoryStream();
        content.WriteTo(stream);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
