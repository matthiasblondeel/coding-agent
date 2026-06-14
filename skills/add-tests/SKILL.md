# Add Tests Skill

## Workflow

1. Use GatherContext to read the code that needs tests
2. Identify the public API surface (methods, properties, constructors)
3. For each method, identify:
   - Happy path scenarios
   - Edge cases (null, empty, boundary values)
   - Error conditions
4. Write tests using the project's test framework (xUnit with [Fact]/[Theory])
5. Use the Arrange-Act-Assert pattern
6. Create the test file using CreateFile or edit existing test files

## Test Structure

```csharp
public sealed class {ClassName}Tests
{
    [Fact]
    public void {MethodName}_{Scenario}_{ExpectedResult}()
    {
        // Arrange
        var sut = new ClassName();

        // Act
        var result = sut.MethodName(input);

        // Assert
        Assert.Equal(expected, result);
    }
}
```

## Naming Convention

Test methods: `MethodName_Scenario_ExpectedResult`

Examples:
- `BuildPrompt_EmptyGoal_UsesDefault`
- `ReadFile_FileNotFound_ReturnsError`
- `EditFile_MultipleMatches_ReturnsError`

## Principles

- Test behavior, not implementation details
- Each test should verify exactly one thing
- Tests should be independent — no shared mutable state
- Use `[Theory]` with `[InlineData]` for parameterized tests
- Don't mock what you don't own (prefer integration tests for I/O)
