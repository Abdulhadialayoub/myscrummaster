# Contributing

Thank you for helping. Set the project up with the [quick start](../README.md#quick-start), then read the guide for the part you are changing: [backend](../docs/backend.md) or [frontend](../MSM.WEB/README.md).

## Clean Code Rules

1. **Search before you write.** Look for an existing function, service, or component first. Both guides list the shared ones under "Reuse Before You Write".
2. **Write each rule once.** If the same logic is needed in a second place, move it to a shared helper and use it in both. This matters most for access checks: two copies will drift apart.
3. **Do not share too early.** Two pieces of code that only look alike today can stay separate. No layers or options "for later".
4. **One job per function.** If you need "and" to describe it, split it.
5. **Keep the layers.** Controllers validate and call a service, services hold the rules, and repositories hold the queries.
6. **Use clear names.** Comments explain *why*, not *what*.
7. **Delete unused code.** Git keeps the history.
8. **Keep changes small.** One purpose per pull request, with no unrelated reformatting.
9. **Test what can break.** New backend logic needs a test in `MSM.Tests`, and new frontend logic needs one next to its file (`*.test.ts`); a bug fix needs a test that fails without it.

The detailed conventions (naming, folders, error handling, English only) are in [AGENTS.md](../AGENTS.md).

## Using AI

AI assistants are welcome. The person who opens the pull request is responsible for the code.

- Point your tool at [AGENTS.md](../AGENTS.md); most tools read it automatically.
- Ask it to search for existing code before it adds a function. Creating duplicates is the most common AI mistake.
- Read and understand every line before you submit it.
- Run the checks yourself. Do not rely on the assistant saying they passed.
- Never paste passwords, tokens, or connection strings into a prompt.

## Before You Open a Pull Request

```powershell
dotnet build MyScrumMaster.slnx -c Release --no-restore --disable-build-servers -m:1
dotnet test MSM.Tests/MSM.Tests.csproj -c Release --no-build --disable-build-servers
Set-Location MSM.WEB; npm.cmd run build; npm.cmd test
```

- [ ] 0 warnings, 0 errors, and all tests pass.
- [ ] I searched for existing code, and nothing is duplicated.
- [ ] New logic has a test.
- [ ] UI changes were tried in the browser, including at mobile width.
- [ ] The docs are updated if behavior or setup changed.
- [ ] Changes that users see are listed in `MSM.WEB/src/lib/updates.ts`.
- [ ] No secrets or `.env` files are included.

Report security problems privately, as described in [SECURITY.md](SECURITY.md).
