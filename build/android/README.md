# SourceGit for Android

SourceGit runs directly on ARM64 Android 11 and newer. It includes Git, HTTPS, OpenSSH, Git LFS, and git-flow-next. Termux is only used to build, sign, or test the APK when convenient.

## Using the app

Open or clone a repository from the repository list. The default clone folder is inside the app. To work with an existing checkout in shared storage, open the SourceGit menu, enable **Shared storage access**, then use **Open or init repository** to select its directory.

The repository toolbar scrolls horizontally. Use the branch icon in the repository sidebar to switch to branches, remotes, tags, submodules, and worktrees. Open **Working Copy** to stage files. **Review and commit** opens the selected diff and commit tools. The repository's Open With menu includes an in-app Git console and file browser.

The Git client accepts HTTPS credentials through its authentication dialog. For hosts that require tokens, enter the token in the password field. The SSH Key Helper creates keys in the app's private storage. SSH validates host keys with its own known-hosts file.

This port reuses the upstream repository engine, commit graph, command views, and preference screens. Desktop editor, terminal, and merge-tool integrations depend on external executables. OpenPGP signing needs an Android-compatible signing tool. Some secondary views retain wide layouts and can be scrolled horizontally.

## Build from source

On x86-64 Linux, use .NET SDK 10 with the Android workload, JDK 21, Android SDK Platform 36 and Build Tools 36.0.0, and Android NDK r29. The native build also needs Python 3, CMake, Ninja, GNU Make, Perl, curl, and standard archive tools.

```sh
dotnet workload install android
export JAVA_HOME=/path/to/jdk-21
export ANDROID_SDK_ROOT=/path/to/android-sdk
export ANDROID_NDK_ROOT=/path/to/android-ndk-r29
build/android/build.sh
```

The build produces an APK in `src/bin/Release/net10.0-android36.0/`. To distribute it, sign the APK with a release key using Android Build Tools' `apksigner`. Reuse the same signing key and increment `ApplicationVersion` for updates. The build downloads and checks the pinned native inputs. Their license notices also accompany the APK.

The Android branch retains SourceGit's upstream Git history and MIT license. The separate native executables retain their own licenses. Corresponding Git, curl, Mbed TLS, OpenSSH, and OpenSSL sources can be downloaded alongside the APK, and the Android build scripts contain the changes used to build those inputs.
