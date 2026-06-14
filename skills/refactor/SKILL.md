# Refactor Skill

## Workflow

1. Use GatherContext to read the target code and its surrounding context
2. Identify the refactoring pattern (extract method, rename, simplify conditional, inline, etc.)
3. Explain the proposed change to the user before making it
4. Apply the edit using the EditFile tool — one small change at a time
5. Verify the change by reading the file again to confirm correctness

## Principles

- **Preserve behavior**: refactoring must not change what the code does
- **Small steps**: make one change at a time, verify, then continue
- **Name things well**: clarity over brevity
- **Explain your reasoning**: tell the user why this refactoring improves the code

## Common Patterns

| Pattern | When to Use |
|---------|-------------|
| Extract method | Repeated logic or a block doing one distinct thing |
| Inline temp | Unnecessary variable that's used only once |
| Simplify conditional | Nested if/else → guard clauses or pattern matching |
| Rename | Name doesn't reflect purpose |
| Extract class | A class has too many responsibilities |
| Replace magic number | Literal values that should be named constants |

## Anti-patterns to Avoid

- Don't refactor and add features in the same step
- Don't rename across a codebase without checking all references
- Don't break public API contracts without explicit user approval
