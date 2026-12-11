# SyMenuCli

Command-line utility built on **.NET 10** (`net10.0`).

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/) (to build from source)
- Windows (required by the bundled native extraction tools in `Lib/`)

## Build

Clone the repository and build the solution using the .NET CLI:

To publish a release build:
```bash
dotnet publish -c Release -o ./publish
```

## Usage

```bash
SyMenuCLI --install <id> --destination <folder>
```

* `<id>` is the program id: the program name with the spaces replaced by underscores (ex. `Autoruns`).
* The SPS definition of the program is taken from the SyMenu web API. **The web API is coming soon**: for now `--install <id>` stops with a "not available yet" error.
* The result is a JSON document written to the standard output.
* When the script after install defines environment variables (`AddVar`, `DelVar`) or a working directory different from the program folder (`WorkingDir`), a `.bat` launcher is generated in the root of the destination folder for each executable (ex. `opencode-cli.exe.bat`). The launcher sets the environment, changes the working directory, runs the executable with its parameters and forwards the command line arguments (`%*`). In that case the `Executables` of the result point to the launchers, so they must be run instead of the executables.

```bash
SyMenuCLI --uninstall --destination <folder>
```

* `--uninstall` needs only the destination folder: it does not use the SPS definition.
* Every install writes the spy file `.sps-install.json` in the destination folder, completely overwriting the previous one. It is an indented UTF-8 JSON document with camelCase properties: `schemaVersion`, `programName`, `version`, `platform`, `executables` (an array of `name`, `relativePath` and `parameters`, where the path is relative to the destination folder and points to the generated `.bat` launcher when there is one), `releaseDate` (`yyyy-MM-dd`), `category`, `description`, `programPublisherWebSite`, `hasCommandLine`, `stealth`, `dependency` and `note`. `--uninstall` deletes the folder only if it contains this spy file, otherwise it refuses and exits with an error. If the folder does not exist the uninstall is skipped and succeeds.

### Debug and test only

```bash
SyMenuCLI --install --sps-file <path-to-file.sps> --destination <folder>
```

`--sps-file` reads the SPS definition from a local file instead of the web API. It is meant only to debug the install flow and to run the tests: it is not a feature for the users and it may be removed.


## Third-Party Components

This repository bundles external command-line tools under `Lib/`:

* **7-Zip** (`7z.exe`, `7z.dll`, `7z.sfx`) — Copyright (C) Igor Pavlov, distributed under the GNU LGPL (with BSD 2-clause / 3-clause components and the unRAR license restriction; this project does not implement RAR compression). See [`Licenses/7-Zip-LICENSE.txt`](https://www.google.com/search?q=Licenses/7-Zip-LICENSE.txt).
* **innounp** (`innounp.exe`) — Obtained via [jrathlev/InnoUnpacker-Windows-GUI](https://github.com/jrathlev/InnoUnpacker-Windows-GUI). See [`Licenses/innounp-NOTICE.txt`](https://www.google.com/search?q=Licenses/innounp-NOTICE.txt).

## License

This project is licensed under the **Apache License 2.0** — see the [LICENSE](LICENSE) file for details.
