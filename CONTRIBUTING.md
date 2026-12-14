# Contributing to Mosslight

Start with a [bug report](https://github.com/JasperSoosaar25/Mosslight/issues/new/choose) or a short description of the problem you want to solve. For changes to the Windows UI, attach a screenshot at 100% or 125% scaling with fictional instance names.

## Local checks

Use a Windows machine with a .NET 10 SDK. Run these from the repository root.

```powershell
dotnet test tests/Mosslight.Tests -c Release --filter "Category!=Integration"
./tools/Publish.ps1 -Platform x64 -VerifyUI
```

The UI harness creates a temporary Prism library, renders into a cloaked window and writes captures to `artifacts/verification`. It does not start Prism or Java. Run `dotnet test tests/Mosslight.Tests -c Release` to also query live Prism and Modrinth metadata and check the local library if Prism is present.

## What to check

- Use a disposable Prism data directory for manual import, launch and restore tests. Close the game before changing files.
- Keep process arguments separate. Never pass account tokens or invoke a shell to launch Minecraft.
- Download into a staging file, verify integrity, and keep pre-existing files on failure.
- Exercise the system theme, both explicit themes, reduced motion and a narrow window.
- Keep game files, logs, backups and local preferences out of commits. Use sample data instead of a real account.

The artwork source is in `tools/Artwork`. Run `dotnet run --project tools/Artwork` from the repository root after changing it. The checked-in PNGs keep normal builds independent of the drawing tool.
