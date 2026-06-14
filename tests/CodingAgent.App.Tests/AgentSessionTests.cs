using CodingAgent.App;
using Xunit;

namespace CodingAgent.App.Tests;

public sealed class AgentSessionTests
{
  [Fact]
  public void BuildPrompt_UsesDefaultWhenGoalEmpty()
  {
    var session = new AgentSession();

    var result = session.BuildPrompt(" ");

    Assert.Equal("Plan and execute steps for: a coding task", result);
  }

  [Fact]
  public void BuildPrompt_UsesProvidedGoal()
  {
    var session = new AgentSession();

    var result = session.BuildPrompt("implement auth");

    Assert.Equal("Plan and execute steps for: implement auth", result);
  }
}
