---
name: publish
description: Publish a Release build of SuperTransp to the SuperTransp folder on the Desktop, replacing the previous one, ready to copy to IIS. Runs scripts/publish.sh (macOS) or scripts/publish.ps1 (Windows).
disable-model-invocation: true
allowed-tools: Bash(git status:*), Bash(git log:*), Bash(git branch --show-current), Bash(git rev-parse:*), Bash(bash scripts/publish.sh:*), Bash(powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1:*), Bash(pwsh -NoProfile -File scripts/publish.ps1:*), Bash(ls:*), Bash(du -sh:*)
---

Publish SuperTransp now, without asking for confirmation: the user typing /publish is the confirmation.
Report to the user in Spanish.

1. Go to the repository root (`git rev-parse --show-toplevel`) and note what is being published:
   - `git branch --show-current` and `git log --oneline -1`
   - `git status --short`
   Do not stop for uncommitted changes or for a branch other than `develop`: the script publishes the
   working folder as it is. Just mention them in the report.

2. Run the publish script from the repository root, with a timeout of 10 minutes:
   - macOS / Linux: `bash scripts/publish.sh`
   - Windows: `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1`
     (use `pwsh -NoProfile -File scripts/publish.ps1` if `powershell` is not available)
   The scripts take no arguments: the output is always the `SuperTransp` folder on the Desktop. The
   script itself deletes an existing one with that name, only after the build succeeds. Do not delete
   anything by hand.
   It also raises `<Version>` in `SuperTransp/SuperTransp.csproj` by one (1.0.9 is followed by 1.1.0), only if
   the publish succeeds. That change stays uncommitted. Do not edit the version by hand.

3. If the script fails, show the compiler errors it printed and stop. Do not change code, retry with
   other options or publish by hand.

4. If it succeeds, check the folder it printed (`ls` it: `SuperTransp.dll` and `web.config` must be
   there, `appsettings.json` must not) and report briefly:
   - the published version (the script prints it), shown to the users in Home/Index
   - the full path of the folder, its size (`du -sh`), and the branch and commit published
   - uncommitted changes that went into the build, if any
   - that it has no `appsettings.json`, so the server keeps its own; if a configuration key was added
     since the last publish, it must be copied by hand to production's `appsettings.json`

Never commit, push, or copy the folder to the server: this skill only builds the folder.
