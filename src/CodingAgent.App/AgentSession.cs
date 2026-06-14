namespace CodingAgent.App;

public sealed class AgentSession
{
  public string BuildPrompt(string goal)
  {
    var normalized = string.IsNullOrWhiteSpace(goal)
      ? "a coding task"
      : goal.Trim();

    return $"Plan and execute steps for: {normalized}";
  }
}
