#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
cd "$root"
sdk=${ANDROID_SDK_ROOT:?Set ANDROID_SDK_ROOT to your Android SDK}
jdk=${JAVA_HOME:?Set JAVA_HOME to JDK 21}

git submodule update --init --recursive
build/android/build-native.sh
dotnet build src/SourceGit.csproj -c Release -m:1 \
    -p:SourceGitAndroid=true -p:AndroidSdkDirectory="$sdk" -p:JavaSdkDirectory="$jdk"
