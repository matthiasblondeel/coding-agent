using CodingAgent.App;

var goal = args.Length == 0 ? "create a new feature" : string.Join(' ', args);
var session = new AgentSession();

Console.WriteLine("Coding Agent (minimal)");
Console.WriteLine(session.BuildPrompt(goal));
