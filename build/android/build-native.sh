#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
ndk=$(realpath "${ANDROID_NDK_ROOT:?Set ANDROID_NDK_ROOT to Android NDK r29}")
work=${1:-"$root/build/android/obj"}
out="$root/src/Android/Native/arm64-v8a"
licenses="$root/src/Android/Assets/native-licenses"
mkdir -p "$work/addons" "$out" "$licenses"
work=$(realpath "$work")
dir="$root/build/android"

"$dir/build-git.sh" "$ndk" "$out" "$work/git"
"$dir/build-ssh.sh" "$ndk" "$out" "$work/ssh"

(
    cd "$work/addons"
    if [[ ! -s lfs.tar.gz ]]; then
        curl --fail --location --silent --show-error --retry 3 https://github.com/git-lfs/git-lfs/releases/download/v3.8.1/git-lfs-linux-arm64-v3.8.1.tar.gz -o lfs.tar.gz
    fi
    if [[ ! -s flow.tar.gz ]]; then
        curl --fail --location --silent --show-error --retry 3 https://github.com/gittower/git-flow-next/releases/download/v2.1.0/git-flow-next-v2.1.0-linux-arm64.tar.gz -o flow.tar.gz
    fi
    sha256sum -c <<'HASHES'
67895dd77b63329796bc5efdd47b57f218e1f7b98717ebaf936a8238dbcaec0f  lfs.tar.gz
aea866eb7f9287aedf65795251ef3f556b4c7b677d3aa201f2089ec8ee4166eb  flow.tar.gz
HASHES
    tar -xOzf lfs.tar.gz git-lfs-3.8.1/git-lfs > "$out/libsourcegit_lfs.so"
    tar -xOzf flow.tar.gz git-flow > "$out/libsourcegit_flow.so"
)
cc="$ndk/toolchains/llvm/prebuilt/linux-x86_64/bin/aarch64-linux-android28-clang"
"$cc" -O2 -Wall -Wextra -Werror -fPIE -pie -Wl,-z,max-page-size=16384 "$dir/git-bridge.c" -o "$out/libsourcegit_bridge.so"
chmod 755 "$out"/libsourcegit_*.so

cp "$work"/git/licenses/*.txt "$work"/ssh/licenses/*.txt "$licenses/"
curl --fail --location --silent --show-error --retry 3 https://raw.githubusercontent.com/git-lfs/git-lfs/v3.8.1/LICENSE.md -o "$licenses/git-lfs.txt"
curl --fail --location --silent --show-error --retry 3 https://raw.githubusercontent.com/gittower/git-flow-next/v2.1.0/LICENSE -o "$licenses/git-flow-next.txt"
cp "$root/LICENSE" "$licenses/sourcegit.txt"
cp "$root/THIRD-PARTY-LICENSES.md" "$licenses/sourcegit-third-party.md"
