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
export CC="aarch64-linux-android${api}-clang" AR=llvm-ar RANLIB=llvm-ranlib
export PATH="$tool:$PATH" ANDROID_NDK_ROOT="$ndk"

fetch() {
    local uri=$1 file=${1##*/}
    if [[ ! -s "$file" ]]; then
        curl --fail --location --silent --show-error --retry 3 "$uri" -o "$file"
    fi
}
fetch https://github.com/openssl/openssl/releases/download/openssl-3.5.10/openssl-3.5.10.tar.gz
fetch https://cdn.openbsd.org/pub/OpenBSD/OpenSSH/portable/openssh-10.6p2.tar.gz
sha256sum -c <<'HASHES'
809c73022dfbda5dc7c6c6908cb838d59cbbace61c02f4e6b5cbf0b3c456ca03  openssl-3.5.10.tar.gz
9ae44872090cf2f06b3cf9ff147e7f16f309671340763ed2f99248398ae29d5b  openssh-10.6p2.tar.gz
HASHES
for archive in openssl-3.5.10.tar.gz openssh-10.6p2.tar.gz; do
    tar -xf "$archive"
done
(
    cd openssl-3.5.10
    ./Configure android-arm64 -D__ANDROID_API__=$api --prefix="$work/sys" --libdir=lib \
        no-shared no-tests no-docs no-apps no-module
    make -j "$jobs" build_libs
    make install_dev
    cp LICENSE.txt "$work/licenses/openssl.txt"
)
(
    cd openssh-10.6p2
    export CFLAGS="-O2 -fPIE" LDFLAGS="-pie -Wl,-z,max-page-size=16384"
    ./configure --host=aarch64-linux-android --with-ssl-dir="$work/sys" \
        --without-pam --without-selinux --without-kerberos5 --without-libedit \
        --without-ldns --without-libfido2 --with-privsep-user=nobody
    sed -i 's|^/\* #undef HAVE_ATTRIBUTE__SENTINEL__ \*/$|#define HAVE_ATTRIBUTE__SENTINEL__ 1|; s|^/\* #undef HAVE_BZERO \*/$|#define HAVE_BZERO 1|' config.h
    python3 - <<'PYTHON'
from pathlib import Path
path = Path("openbsd-compat/explicit_bzero.c")
text = path.read_text()
path.write_text(text.replace("static void (* volatile ssh_bzero)(void *, size_t) = bzero;", """static void
ssh_bzero_impl(void *p, size_t n)
{
    memset(p, 0, n);
}

static void (* volatile ssh_bzero)(void *, size_t) = ssh_bzero_impl;"""))
path = Path("openbsd-compat/getrrsetbyname.c")
text = path.read_text()
path.write_text(text.replace("#if !defined (HAVE_GETRRSETBYNAME) && !defined (HAVE_LDNS)", """#if defined(__ANDROID__)
#include "getrrsetbyname.h"
int getrrsetbyname(const char *host, unsigned int cls, unsigned int type,
    unsigned int flags, struct rrsetinfo **result)
{
    *result = NULL;
    return ERRSET_FAIL;
}
void freerrset(struct rrsetinfo *result) { }
#elif !defined (HAVE_GETRRSETBYNAME) && !defined (HAVE_LDNS)""", 1))
PYTHON
    make -j "$jobs" ssh ssh-keygen
    cp ssh "$output/libsourcegit_ssh.so"
    cp ssh-keygen "$output/libsourcegit_sshkeygen.so"
    cp LICENCE "$work/licenses/openssh.txt"
)
llvm-strip "$output"/libsourcegit_{ssh,sshkeygen}.so
