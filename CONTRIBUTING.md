# Contributing to Space Fleet RTS

[Русский](CONTRIBUTING.ru.md) · [Model guide for artists](docs/MODELS.en.md)

[main](https://github.com/frogorata/space-fleet-rts/tree/main) holds the stable source. [test](https://github.com/frogorata/space-fleet-rts/tree/test) is where we try changes. Windows builds are in [Releases](https://github.com/frogorata/space-fleet-rts/releases). Updating a branch does not publish a release.

## Try the test branch

1. Select `test` and use **Code → Download ZIP**. Extract the source into a separate directory.
2. Install Godot 4.7.2 **.NET** and .NET SDK 8. Open `project.godot` in Godot, wait for the import, then run `dotnet build` in the project root.
3. Press F5 in the editor. Verify the menu version. For multiplayer testing, use the same commit on both computers.

Windows builds share settings and blueprints under `%APPDATA%\Godot\app_userdata\Space Fleet RTS Alpha 0.4`. For an isolated test profile, open a fresh PowerShell session in the project root and substitute your Godot path.

```powershell
$env:APPDATA = Join-Path $PWD 'TestResults\playtest'
.\Tools\Run.cmd 'C:\Godot\Godot_mono_console.exe'
```

## Propose a change

Read [section 6 of the Community License](LICENSE.md#6-contributions-to-the-official-project). You keep ownership of your work. Confirm in the pull request that you have the necessary rights and agree to the use of accepted contributions in future commercial versions. Maintainers should record that consent from each rights holder before merging.

- Open an [issue](https://github.com/frogorata/space-fleet-rts/issues) for a suggestion or bug. Include the version, map, steps, expected result and actual result. Add a screenshot for visual issues.
- [Fork the repository](https://github.com/frogorata/space-fleet-rts/fork) and uncheck **Copy the main branch only** to include `test`. In your fork, create a branch such as `art/new-cockpit` from `test`.
- Commit your changes and push to your fork. Go to [Pull requests](https://github.com/frogorata/space-fleet-rts/pulls) and select **New pull request → compare across forks**. Choose `frogorata/space-fleet-rts` and **base: test** on the left. Choose your fork and **compare: art/new-cockpit** on the right. Check the file list.
- Explain the change and how you tested it. Provide Russian and English UI text. Submit only material you own or have permission to use. Keep personal settings, keys, logs and builds out of the request.

You can also share a visual mod directly as a folder without editing the game source.

## Maintainer workflow

1. Confirm that the request targets `test`. Inspect **Files changed**, test the change and request revisions if needed.
2. Merge accepted work into `test`. This leaves `main` unchanged.
3. Once the whole test version passes review, [compare test against main](https://github.com/frogorata/space-fleet-rts/compare/main...test) and open a separate request targeting `main`. Prepare the [release](docs/DEVELOPMENT.md) separately after merging.

[Creating a fork](https://docs.github.com/en/get-started/exploring-projects-on-github/contributing-to-open-source) · [Sending a request from a fork](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/proposing-changes-to-your-work-with-pull-requests/creating-a-pull-request-from-a-fork)
