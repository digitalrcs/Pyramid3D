# Building and signing Pyramid 3D for Windows

Version 2.17.16 uses a dedicated Windows build of the Unity project. Run these commands in PowerShell 7 from the repository root. Use a checkout of the intended commit. The build exports the committed Unity project into a new folder under `Builds/Packaging`, then compiles it there. Unsaved editor changes and uncommitted gameplay changes stay out of the build.

The installer export skips the optional tribute picture and music while permission is pending. The treasury keeps its standard relief, chest and save keys. The current source tree also omits both files. If the assets are cleared for distribution, restore the picture and music together with their Unity metadata and update the export exclusions in `Installer/build-installer.ps1`.

## Build tools

Install Unity 6000.6.0f1 with Windows x64 build support, Git, Inno Setup 6.7.3, FFmpeg including ffprobe and, for publication, the GitHub CLI. Use the same three-part version in `VERSION`, the Unity player settings, the guides, the release notes and all download links. Review any changes to `Installer/windows-files.txt` individually. Setup installs only the listed Unity output files, the player guide and named licences.

The wizard also embeds seven display copies of game art. Three decorate the wizard and four appear with field notes as files are copied. The gallery uses Setup's temporary folder and needs no network access. The standard Windows layout is available with `/NOSTYLE`. Use `/SILENT` for visible progress, or `/VERYSILENT` to skip the gallery entirely.

For signing, follow Microsoft's [Azure Artifact Signing setup](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart) and [SignTool integration instructions](https://learn.microsoft.com/en-us/azure/artifact-signing/how-to-signing-integrations). Use the approved Public Trust profile, the signing client, the x64 Windows SDK SignTool and an Azure CLI session with access to the profile.

On a new signing machine only, copy `Installer/signing.example.json` to `Installer/signing.json` and enter the endpoint, account and certificate profile. Keep this file local. Never place it, credentials or diagnostic logs in the installer or repository. If necessary, set `PYRAMID_SIGNTOOL` and `PYRAMID_SIGNING_DLIB` to the x64 tool and DLL paths. Check the configuration locally.

```powershell
az login
. ./Installer/signing.ps1
Test-CodeSigning
```

The signed Windows release uses **Daniel Roberts Jr.** as its verified publisher and **DigitalRCS** as the application publisher in Setup. The updater and build checks also require a valid timestamp. Review both checks before changing signing identities.

## Test the exact candidate

Run the [QA suite](../README.md#building-and-testing) in a development checkout first. Commit the reviewed changes. Use a new version or archive an earlier candidate before starting another build. The scripts leave existing candidates, recordings and the live `Builds/Windows` folder alone.

```powershell
$version = (Get-Content VERSION -Raw).Trim()
$dir = "Builds/Candidates/$version"
./Installer/build-installer.ps1 -GameOnly
$player = "$dir/Unsigned/Windows/Pyramid3D.exe"
./Tools/test-player.ps1 -Player $player -Suite Campaign
./Tools/test-player.ps1 -Player $player -Suite Intro
./Tools/test-player.ps1 -Player $player -Suite Bench
./Installer/build-installer.ps1 -SkipGame -NoSign
```

Review the campaign results, shot timings, benchmark logs and unsigned installer contents. The unsigned files and their SHA-256 manifest stay in `Unsigned`. A new commit or a changed player file requires a new candidate.

## Sign after approval

```powershell
./Installer/build-installer.ps1 -SkipGame
$player = "$dir/Windows/Pyramid3D.exe"
$setup = "$dir/Pyramid3D-Setup-$version.exe"
. ./Installer/signing.ps1
Assert-GameSignature $player
Assert-GameSignature $setup
```

With signing configured, the script verifies the original manifest, copies the candidate and signs only `Pyramid3D.exe` and `lib_burst_generated.dll`. It checks the existing third-party native signatures. Inno Setup signs the installer and the uninstaller it embeds. If signing is unconfigured the script produces only an unsigned rehearsal. Publishing requires a verified signed build.

Test the signed player. Verify a per-user install or upgrade, the installed files and uninstaller signature, the shortcuts, saved profiles and the included guide. Use `/NOLAUNCH` to keep Setup from starting a second copy. Preserve an existing installation and back up saves before upgrade testing.

After installing, use the packaging checkout to compare the installed files with the signed candidate. Supply the actual installation directory if you selected a custom path or an all-users install. For a visible install with `/LOG="path"`, add `-SetupLog "path"` to verify all four paintings appeared in order. Keep installer logs private.

```powershell
./Installer/Test-Installation.ps1 -InstallDir "$env:LOCALAPPDATA/Programs/DigitalRCS/Pyramid 3D"
```

## Capture and publish

Use `-Preview` for a quick timing pass in a separate output folder. For the full release use the signed player and a new directory. Verify the 63-second movie including the title, captions and stereo sound.

```powershell
$output = "Builds/Trailer/$version"
./Tools/record-intro.ps1 -Player $player -Renderer d3d12 -Preset ultra -Output $output
$movie = "$output/pyramid-intro-$version.mp4"
$notes = "docs/Release-$version.md"
./Installer/Publish-Release.ps1 -Version $version -Commit (git rev-parse HEAD) -Setup $setup -Trailer $movie -Notes $notes -CheckOnly
```

Check `SHA256SUMS.txt` against the final files. Once publication is approved, push the tested commit to `digitalrcs/Pyramid3D` on `main`. Verify GitHub CLI access to the repository. The following command creates the public release after checking the uploaded draft.

```powershell
./Installer/build-installer.ps1 -SkipGame -Release -Trailer $movie -Notes $notes
```

The draft contains Setup, the film, the printable player guide and the checksums. The publication step compares GitHub's asset digests to the local files, marks the verified release as latest and checks it again. If an upload or check fails, inspect the draft before retrying. Verify the published tag and download the public assets to a fresh folder for a final hash comparison. Keep the candidate manifests and logs locally.
