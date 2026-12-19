<h1 align="center">
  <br>
  <img src="docs/logos/round-orange-196x196.png" width="120" alt="PeachPie"/>
  <br>
  PeachPie Compiler
  <br>
</h1>

<h3 align="center">The open-source PHP compiler to .NET</h3>

<p align="center">
  <a href="https://github.com/MBeijer/peachpie/actions/workflows/dotnet.yml"><img src="https://github.com/MBeijer/peachpie/actions/workflows/dotnet.yml/badge.svg" alt="GitHub Actions build status"></a>
  <a href="https://discord.com/invite/SAs8VP2XqP"><img src="https://img.shields.io/badge/chat-discord-purple.svg" alt="Discord"></a>
  <a href="https://docs.peachpie.io"><img src="https://img.shields.io/badge/docs-peachpie.io-green.svg" alt="Documentation"></a>
  <a href="https://www.peachpie.io"><img src="https://img.shields.io/badge/www-peachpie.io-orange.svg" alt="peachpie.io"></a>
  <a href="https://x.com/pchpcompiler"><img src="https://img.shields.io/badge/x-%40pchpcompiler-blue.svg" alt="@pchpcompiler on X"></a>
  <a href="https://www.patreon.com/pchpcompiler"><img src="https://img.shields.io/badge/sponsor-become_a_patron-ff69b4.svg" alt="Become a Patron"></a>
  <a href="LICENSE.txt"><img src="https://img.shields.io/badge/license-Apache%202.0-blue.svg" alt="Apache License 2.0"></a>
</p>

PeachPie compiles PHP into .NET assemblies and runs them on the .NET runtime. It is a member project of the [.NET Foundation](https://dotnetfoundation.org/).

## Install this fork

1. Install the .NET 11 SDK. Copy [NuGet.Config.example](docs/NuGet.Config.example) to your application's root as `NuGet.Config`, or merge its sources and mappings into your configuration. It routes the fork's packages to PreagonalNET and keeps upstream-only dependencies on nuget.org. If access requires authentication, configure read credentials in your user NuGet settings.
2. Use the numeric version in the successful Jenkins **tag** build's `package-version.txt`. The first release is `1.2.0`. After fetching tags, `bash ci/version.sh release` prints the release for the checked-out commit. An empty result means that commit has no release tag.
3. Replace `FORK_VERSION` in your application's `global.json` below. Use this same version for any explicit fork package references, such as `Peachpie.App` in a C# host. Remove old inline SDK versions from project files that use this central pin.

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "Peachpie.NET.Sdk": "FORK_VERSION" }
}
```

Run `dotnet restore` and `dotnet build` from the directory containing the project. Verify that the compiler banner matches the selected build. To publish the first version, follow [Building PeachPie](docs/Building-Peachpie.md).

### Minimal project

`hello.msbuildproj`:

```xml
<Project Sdk="Peachpie.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <StartupObject>program.php</StartupObject>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="**/*.php" />
  </ItemGroup>
</Project>
```

`program.php`:

```php
<?php

echo "Hello from PeachPie\n";
exit(0);
```

```shell
dotnet run
```

The program prints `Hello from PeachPie` and exits with status 0.

## What is PeachPie?

PeachPie is a modern PHP compiler based on the Microsoft Roslyn compiler platform. It allows PHP to be compiled and executed under the .NET runtime, thereby opening the door for PHP developers into the world of .NET – and vice versa.

## Project goals

- **Both-way interoperability**: the project allows for hybrid applications, where parts are written in C# and others in PHP. The parts will be entirely compatible and can communicate seamlessly, all within the .NET framework.

- **Full .NET compatibility**: compiled programs run on the reimplemented PeachPie runtime, fully compatible with the PHP runtime.

- **Security**: since programs run within the standardized and manageable .NET or .NET Core environment, the code is fully verifiable without any unsafe constructs. In addition, PHP applications can be distributed source-lessly for added security benefits.

- **Cross-platform development**: the project compiles legacy PHP code into portable class libraries, enabling developers to build cross-platform apps and libraries for Microsoft platforms.

- **Increased performance**: PeachPie's extensive type analysis and the influence of Microsoft Roslyn should provide improved performance of PHP applications and components.

## PHP versions and frameworks

### Language level

`LangVersion` in this repository accepts `5.4`, `5.5`, `5.6`, `7.0` through `7.4`, and `8.0` through `8.5`. The default is `8.4`. `latest` selects `8.5`. Release 1.1.13 added language level 8.5, including the pipe operator (`|>`).

`LangVersion` selects syntax and semantics for that PHP level. Function and extension coverage is tracked on the [compatibility overview](https://docs.peachpie.io/php/compatibility/) and the [function-level status](https://docs.peachpie.io/compatibility-status/). The status page is labeled "PeachPie 1.0.6 vs. PHP 8.0.0", so it is older than release 1.1.13. The [roadmap](https://docs.peachpie.io/roadmap/) milestones stop around the 1.1 line.

### ASP.NET Core

This fork publishes `Peachpie.AspNetCore.Web` and `Peachpie.AspNetCore.Mvc` for .NET 11. The web package hosts compiled PHP in the ASP.NET Core pipeline.

### WordPress

The [WordPress SDK fork](https://github.com/MBeijer/wpdotnet-sdk/tree/dev) publishes `PeachPied.WordPress.AspNetCore` separately. Its submodule pins the PeachPie version used by each build.

Laravel and other full frameworks are not documented targets of this repository. An older MediaWiki sample lives at [iolevel/peachpie-mediawiki](https://github.com/iolevel/peachpie-mediawiki). The project's [2023 write-up](https://www.peachpie.io/blog/2023/05/14/what-you-can-build-with-peachpie/) says that sample had not been tested in a while.

## IDEs

The [PeachPie Visual Studio extension](https://marketplace.visualstudio.com/items?itemName=iolevel.peachpie-vs) (version 1.0.11, last updated December 2021) adds PHP (PeachPie) project templates in Visual Studio.

Visual Studio Code and Rider build and debug a PeachPie project as a normal .NET project. The [project file reference](https://docs.peachpie.io/php/msbuild/) still recommends Visual Studio 15.6, which is older than the current SDK.

## Releases and support

Public releases, including 1.1.13, are on [NuGet](https://www.nuget.org/packages/Peachpie.NET.Sdk/) and the [GitHub releases page](https://github.com/peachpiecompiler/peachpie/releases).

Patreon subscribers also get nightly and preview builds from the [PeachPie NuGet feed](https://feed.peachpie.io/). [Become a Patron](https://www.patreon.com/pchpcompiler) to get that feed and to be listed as a sponsor. PeachPie is maintained in our spare time.

## Documentation, samples, and feedback

- Documentation: [docs.peachpie.io](https://docs.peachpie.io)
- Samples: [iolevel/peachpie-samples](https://github.com/iolevel/peachpie-samples). Some samples expect the Patreon NuGet feed described above.
- Questions and bugs: [Discord](https://discord.com/invite/SAs8VP2XqP) or a [GitHub issue](https://github.com/peachpiecompiler/peachpie/issues). We try to respond as quickly as possible.
- News: [@pchpcompiler](https://x.com/pchpcompiler) and [peachpie.io](https://www.peachpie.io)

## Build from source

See [Building PeachPie](docs/Building-Peachpie.md) for the .NET 11 build, tests and Jenkins setup.

## Contributing

If you can help, pull requests and issues are welcome. Please read the [contribution guidelines](CONTRIBUTING.md) first, and follow the [code of conduct](CODE_OF_CONDUCT.md) when you post or talk to other people.

## License

PeachPie is licensed under the [Apache License 2.0](LICENSE.txt).

## .NET Foundation

<a href="https://dotnetfoundation.org"><img src="docs/logos/dotnet-foundation-logo.png" width="150" alt=".NET Foundation"></a>

This project is supported by the [.NET Foundation](https://dotnetfoundation.org/).
