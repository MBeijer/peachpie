#!/usr/bin/env bash
set -euo pipefail
cd -P "$(dirname "$0")/.."
version=${1:?Supply the NuGet version}
output=${2:-"$PWD/artifacts/packages"}
mkdir -p "$output"
output=$(cd "$output" && pwd)
if compgen -G "$output/*.nupkg" >/dev/null; then
    echo "Use an empty package directory to prevent publishing stale artifacts." >&2
    exit 1
fi

# Pack each distribution project explicitly, including the standalone tokenizer.
args=(-c Release -m:1 "-p:Version=$version" "-p:PackageOutputPath=$output")
for project in src/Peachpie.Runtime src/Peachpie.CodeAnalysis src/Peachpie.Library*/*.csproj src/PDO/*/*.csproj src/Peachpie.AspNetCore.*/*.csproj src/Peachpie.App src/Peachpie.NET.Sdk; do
    dotnet build "$project" "${args[@]}" -p:GeneratePackageOnBuild=true
done
for id in Peachpie.NET.Sdk Peachpie.CodeAnalysis Peachpie.App Peachpie.Library.Tokenizer Peachpie.AspNetCore.Mvc Peachpie.Runtime; do
    test -s "$output/$id.$version.nupkg" || { echo "Missing package $id $version" >&2; exit 1; }
done
dotnet build src/Tests/Peachpie.Runtime.Tests -c Release -m:1 "-p:Version=$version" -p:GeneratePackageOnBuild=false
if [[ ${BUILD_ONLY:-0} != 1 ]]; then
    dotnet test src/Tests/Peachpie.Runtime.Tests -c Release --no-build --logger trx --results-directory "$output/../tests"
fi
