#!/usr/bin/env bash
set -euo pipefail

ndk=$1
output=$2
work=$3
jobs=${JOBS:-6}
api=28
mkdir -p "$output" "$work" "$work/licenses"
output=$(realpath "$output")
work=$(realpath "$work")
cd "$work"
tool="$ndk/toolchains/llvm/prebuilt/linux-x86_64/bin"
export CC="$tool/aarch64-linux-android${api}-clang" AR="$tool/llvm-ar" RANLIB="$tool/llvm-ranlib" STRIP="$tool/llvm-strip"

fetch() {
    local uri=$1 file=${1##*/}
    if [[ ! -s "$file" ]]; then
        curl --fail --location --silent --show-error --retry 3 "$uri" -o "$file"
    fi
}
fetch https://github.com/Mbed-TLS/mbedtls/releases/download/mbedtls-3.6.7/mbedtls-3.6.7.tar.bz2
fetch https://curl.se/download/curl-8.23.0.tar.xz
fetch https://www.kernel.org/pub/software/scm/git/git-2.53.0.tar.xz
sha256sum -c <<'HASHES'
5818bd7d80b061bbbdfec8a433d609dc8818a05991f731ffc4a561e2ca18c653  git-2.53.0.tar.xz
8dadd7d2536a314f982ad05a651b713f426bf7d02cc2c76cffb9796f2218e6c5  curl-8.23.0.tar.xz
a7e8bcbec0e6f761b4af24f25677626b35f762f68eef79c08677a363212d11f6  mbedtls-3.6.7.tar.bz2
HASHES
for archive in mbedtls-3.6.7.tar.bz2 curl-8.23.0.tar.xz git-2.53.0.tar.xz; do
    tar -xf "$archive"
done

cmake -S mbedtls-3.6.7 -B mbed -G Ninja \
    -DCMAKE_TOOLCHAIN_FILE="$ndk/build/cmake/android.toolchain.cmake" \
    -DANDROID_ABI=arm64-v8a -DANDROID_PLATFORM="android-$api" \
    -DCMAKE_INSTALL_PREFIX="$work/sys" -DCMAKE_BUILD_TYPE=Release \
    -DCMAKE_POSITION_INDEPENDENT_CODE=ON -DENABLE_TESTING=OFF -DENABLE_PROGRAMS=OFF
cmake --build mbed -j "$jobs"
cmake --install mbed

(
    cd curl-8.23.0
    LDFLAGS="-L$work/sys/lib" CPPFLAGS="-I$work/sys/include" \
    ./configure --host=aarch64-linux-android --prefix="$work/sys" \
        --with-mbedtls="$work/sys" --without-ca-bundle --without-ca-path \
        --without-libpsl --without-libidn2 --without-zstd --without-brotli \
        --without-nghttp2 --without-nghttp3 --without-quiche --without-libssh2 \
        --disable-shared --enable-static --disable-ldap --disable-ldaps \
        --disable-ftp --disable-dict --disable-telnet --disable-tftp --disable-rtsp \
        --disable-pop3 --disable-imap --disable-smtp --disable-gopher --disable-smb \
        --disable-mqtt --disable-ipfs --disable-manual --with-zlib
    make -C lib -j "$jobs" install
    make -C include install
    cp COPYING "$work/licenses/curl.txt"
)
(
    cd git-2.53.0
    sed -i '/^SHELL_PATH_CQ =/s/$(SHELL_PATH)/$(TARGET_SHELL_PATH)/' Makefile
    python3 - <<'PYTHON'
from pathlib import Path
path = Path("run-command.c")
lines = path.read_text().splitlines(keepends=True)
for start in reversed([i for i, line in enumerate(lines) if "CHECK_BUG(pthread_setcancelstate" in line]):
    end = start + 1
    while not lines[end - 1].rstrip().endswith(";"):
        end += 1
    lines[start:end] = ["#ifndef __ANDROID__\n", *lines[start:end], "#endif\n"]
path.write_text("".join(lines))
PYTHON
    cat > config.mak <<CFG
CC = $CC
AR = $AR
SHELL_PATH = /bin/sh
TARGET_SHELL_PATH = /system/bin/sh
CFLAGS = -O2 -fPIE
LDFLAGS = -pie -Wl,-z,max-page-size=16384
NO_OPENSSL = YesPlease
NO_GETTEXT = YesPlease
NO_TCLTK = YesPlease
NO_PERL = YesPlease
NO_PYTHON = YesPlease
NO_EXPAT = YesPlease
NO_SYS_POLL_H = YesPlease
NO_STRLCPY = YesPlease
NEEDS_LIBRT =
NEEDS_LIBICONV =
HAVE_DEV_TTY = YesPlease
NO_GECOS_IN_PWENT = YesPlease
PTHREAD_LIBS =
CURL_LDFLAGS = -L$work/sys/lib -lcurl -lmbedtls -lmbedx509 -lmbedcrypto -lz
CFG
    make -j "$jobs" CURL_CFLAGS="-I$work/sys/include" git git-remote-http git-shell
    cp git "$output/libsourcegit_git.so"
    cp git-remote-http "$output/libsourcegit_http.so"
    cp git-shell "$output/libsourcegit_gitshell.so"
    cp COPYING "$work/licenses/git.txt"
)
cp mbedtls-3.6.7/LICENSE "$work/licenses/mbedtls.txt"
"$STRIP" "$output"/libsourcegit_{git,http,gitshell}.so
