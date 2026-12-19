#!/usr/bin/env bash
# The SDK submodule and the PeachPie job must compute the same version, even in shallow checkouts.
set -euo pipefail
cd -P "$(dirname "$0")/.."
prefix=$(sed -nE 's|.*<Version [^>]+>([0-9]+\.[0-9]+\.[0-9]+)-dev</Version>.*|\1|p' Directory.Build.props)
[[ $prefix =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]
printf '%s-dev.%s.g%.12s\n' "$prefix" "$(git log -1 --format=%ct)" "$(git rev-parse HEAD)"
