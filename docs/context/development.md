# Development and synchronization

## A new laptop

Use the existing repository; there is no need to recreate a project or install
MonoGame project templates to build it. Install a .NET SDK accepted by
`global.json`, restore packages, and use a desktop with working graphics/OpenGL
for the game. Visual Studio is optional. Codex needs access to the local checkout;
installing ChatGPT alone does not supply repository or conversation context.

`global.json` requests SDK 10.0.300 with `latestMajor` roll-forward and prereleases
allowed. Projects target `net10.0`; the original machine also builds with SDK
11.0.101 and .NET runtime 10.0.16. Do not retarget the project just because another
SDK is installed. `Directory.Build.props` enables nullable references, implicit
usings, latest analysis, and warnings as errors.

From the repository root in PowerShell:

```powershell
git status --short
dotnet --info
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
dotnet restore Newt.sln
dotnet build src/Newt.Game/Newt.Game.csproj -c Release -p:UseSharedCompilation=false
dotnet test tests/Newt.Simulation.Tests/Newt.Simulation.Tests.csproj -p:UseSharedCompilation=false
dotnet run --project src/Newt.Game/Newt.Game.csproj -c Release
```

After successful restore, `--no-restore` is useful for repeated checks. The
shared-compilation switch addresses stalls observed on the original machine; it
is not a gameplay requirement. If a running game/debugger locks build outputs,
stop it or build into an ignored temporary output:

```powershell
dotnet build src/Newt.Game/Newt.Game.csproj -c Release --no-restore -p:UseSharedCompilation=false -p:OutDir="$PWD/.tmp/game-check/" -m:1 -nr:false
git diff --check
```

Avoid simultaneous builds that write the same intermediate/output directories.
The test project links selected pure Game helper files, so tests cover more than
only the Simulation assembly without creating a graphics device. They do not
verify actual UI rendering, GPU state, or camera feel.

## Moving work between computers

The remote is `https://github.com/mattboombox/Newt.git`, branch `main` at handoff.
Use Git to synchronize source, assets, and context. A practical handoff is:

1. On the machine with changes, review `git status` and diffs. Commit intended
   changes and push when the owner chooses to publish them to the remote.
2. On the other machine, check for local work before pulling. Commit or otherwise
   preserve it first; never discard it to force a pull.
3. Pull the updated branch, restore if dependencies changed, and build/test.
4. Start the new session with: “Read AGENTS.md and docs/context/status.md, inspect
   the checkout, and continue with [the current task].”

Avoid editing the same files independently on both machines without synchronizing.
Do not copy `.git`, `bin`, `obj`, `.vs`, credentials, or SDK caches between machines.
Review new sprite files explicitly because untracked art does not travel in a pull.
Do not assume cached `origin/main` is fresh without fetching.

## Assets and publishing

Critter/building/item PNGs and sound WAVs are copied by the game project. Keep
filenames and case consistent with loaders. Source sprites are usually 16×16;
scale previews with nearest-neighbor sampling. Shader/content changes can involve
MonoGame's content pipeline and deserve a real game launch.

All shipped sound WAVs are original procedural effects, regenerated with
`tools/GenerateOriginalSoundEffects.ps1`. This replaced the previously supplied
third-party game clips; do not restore those recordings in future builds.

For a portable Windows x64 folder build, use an explicit output and ship the
entire resulting folder:

```powershell
dotnet publish src/Newt.Game/Newt.Game.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -o dist/Newt
```

The executable is `Newt.exe`. Do not mix an old publish directory's binaries with
new output. The checked-in Visual Studio `FolderProfile.pubxml` publishes into
the repository's ignored `dist/Newt` directory on every machine. Older
README commands use a framework-dependent publish, which requires a compatible
runtime on the player's machine. Do not confuse that with a self-contained build.

Screenshots use a `Screenshots` directory beside the executable, with a local
application-data fallback when that location cannot be written. Failure must be
handled without crashing. Save/load of game state is not implemented.

## Performance checks

Use Release builds, the same seed, population, settings, and measured phase for
before/after comparisons. Record elapsed time and allocation/GC evidence where
relevant. Check whether the bottleneck is simulation, rendering, or both. Do not
use an FPS change alone as proof of a simulation optimization.

Existing benchmark sources include `tools/VillageBenchmark.cs`,
`tools/ApePathBenchmark.cs`, `tools/PlagueBenchmark.cs`, and `tools/Perf.cs`.
Inspect their arguments before running; some are standalone diagnostic programs,
not projects in the solution. Historical measurements in
[performance.md](../performance.md) are scenario-specific. Ignored `.tmp/` harnesses
on the original machine are not part of the portable development environment.

Do not require Steam credentials or a Steam upload to test ordinary local changes.
Steam publishing and release work is a separate authorized task.

## Repository hygiene

Keep source, runtime artwork/data, build configuration, maintained tests, useful
development tools and project documentation in Git. Generated builds, temporary
scripts, test reports, previews, profiling captures and personal IDE settings are
ignored. Runtime Python is not required; `tools/build_planetary_relief.py` is a
maintained offline asset-rebuilding tool, not a game dependency. Generated output
directories may be deleted when their builds/tests are not running. Do not remove
source assets just because they are binary files.
