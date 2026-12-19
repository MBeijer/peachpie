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

## Publishing

Create a Jenkins Multibranch Pipeline for this fork with the root `Jenkinsfile`.
The `master` agent label must provide Git, Bash, Docker and the Docker Pipeline
plugin. Configure a secret text credential named `EEVULNET_NUGET_TOKEN` for
the private NuGet feed. Restrict publish credentials to trusted jobs.

Only successful `dev` builds outside pull requests and tags publish. The version
uses the prefix from `Directory.Build.props`, the Git commit timestamp and the
first 12 digits of the commit hash. Rebuilding the same commit produces the
same version. Jenkins archives `package-version.txt`, packages and test results.
Run this job before publishing a WordPress SDK revision that pins this commit.

See [installing from the private feed](../README.md#install-this-fork) to use the packages.
The graphics library currently pulls in ImageSharp with NuGet audit warnings.
Review them before enabling graphics in a deployment.
