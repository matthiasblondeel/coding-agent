using Microsoft.Extensions.AI;

namespace CodingAgent.App;

/// <summary>
/// Wraps an <see cref="AIFunction"/> so a destructive tool requires human confirmation
/// before it runs. Because it derives from <see cref="DelegatingAIFunction"/>, the tool's
/// name, description, and JSON schema are preserved — only the invocation is gated. When
/// denied, it returns a message (instead of throwing) so the model can react gracefully.
/// </summary>
internal sealed class ApprovalAIFunction(AIFunction inner) : DelegatingAIFunction(inner)
{
    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        Console.WriteLine($"\u26a0 Tool requires approval: {Name}");
        foreach (var arg in arguments)
            Console.WriteLine($"    {arg.Key} = {arg.Value}");
        Console.Write("Approve? (y/n) ");

        if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
            return $"Denied by user: '{Name}' was not executed.";

        return await base.InvokeCoreAsync(arguments, cancellationToken);
    }
}
