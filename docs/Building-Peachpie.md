# Building the .NET 11 fork

Use the `dev` branch, Git, Bash and the .NET 11 SDK selected by `global.json`.
From the repository root, run the same build and runtime tests as Jenkins.

```sh
bash ci/packages.sh "$(bash ci/version.sh)"
```

Start with an empty `artifacts/packages` directory or pass an empty output
directory as the second argument. Test results are written alongside it in
`tests/`. These commands leave packages on disk. For local builds with edits,
use a distinct version such as `1.2.0-local.1` to avoid reusing a cached package.

Debug builds keep portable symbols. By default, the two frequently executed
assemblies `Peachpie.Runtime` and `Peachpie.Library` use optimized code. For
precise stepping and local variable inspection inside these assemblies, build
with `-p:PeachpieOptimizeRuntime=false`. The host, compiler and PHP projects
keep their own optimization settings.

The compiler and runtime
omit `Debug.Assert` and `Debug.Fail` calls by default so an assertion cannot
terminate a hosted request. To run unoptimized runtime tests with those checks enabled,
use

```sh
dotnet test src/Tests/Peachpie.Runtime.Tests -c Debug -p:PeachpieEnableAssertions=true
```

Set `PEACHPIE_TEST_MYSQL` to a test connection string to exercise MySQL
queries and session reset between pooled connections.

## Docker and Jenkins

Create a Multibranch Pipeline with the root `Jenkinsfile`. Enable branch and
tag discovery and configure the build strategy to run new numeric tags. The
`master` agent needs Git, Bash and curl. The `amd64` agent needs Git and Docker
with BuildKit. Install Docker Pipeline, Pipeline Utility Steps, xUnit, Email
Extension and Discord Notifier. Use the same Jenkins script approvals as
Eevul.Common for stopping older builds.

Configure `MBEIJER_GITHUB_TOKEN` and `EEVULNET_NUGET_TOKEN` as Jenkins secret
text credentials. Supply `GS2EMU_WEBHOOK` through Jenkins. Keep credentials
available only to trusted jobs. The GitHub token needs permission to create
tags on this repository.

The Dockerfile builds the .NET 11 packages and test binaries. Jenkins runs
the runtime tests against an isolated MariaDB container from the `test-db`
stage. No database port is published. For a local image build, run

```sh
docker build --platform linux/amd64 --build-arg VER=/p:Version=1.2.0-local.1 -t peachpie-local .
```

Successful `dev` builds create GitHub tags starting at `1.2.0`, then increment
the patch. A `main` release increments the minor version and resets the patch.
Only a successful numeric tag job pushes packages to PreagonalNET. Branch
and pull request builds archive their packages without publishing. Wait for
the tag job to finish before building an SDK release pinned to this commit.

Enable Renovate on `dev`. It reads both Dockerfile stages and tracks image
digests alongside NuGet updates.

See [installing from the private feed](../README.md#install-this-fork) to use the packages.
The graphics library uses [Magick.NET Q8](https://github.com/dlemstra/Magick.NET) for GD and EXIF.
Its NuGet package includes the native libraries for supported platforms. No license key is required.
GD uses [IBM Plex Mono](https://github.com/google/fonts/tree/main/ofl/ibmplexmono) for built-in text. The fonts and their SIL Open Font License ship in the package.
