using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Android.Content;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SourceGit.Native;

internal sealed partial class AndroidBackend : OS.IBackend
{
    private static MainActivity _activity;

    public static string Home { get; private set; }
    public static string Repositories { get; private set; }
    public static string Bin { get; private set; }
    public static string SocketPath { get; private set; }
    public static string Bridge => Path.Combine(Bin, "sourcegit-bridge");

    public static void Attach(MainActivity activity) => _activity = activity;

    public OS.Directories GetOrCreateDirectories()
    {
        var ctx = global::Android.App.Application.Context;
        Home = Directory.CreateDirectory(ctx.FilesDir!.AbsolutePath).FullName;
        Repositories = Directory.CreateDirectory(Path.Combine(Home, "Repositories")).FullName;
        Bin = Directory.CreateDirectory(Path.Combine(Home, "bin")).FullName;
        SocketPath = Path.Combine(ctx.CacheDir!.AbsolutePath, "git.sock");
        var templates = Directory.CreateDirectory(Path.Combine(Home, "templates")).FullName;
        var gitconfig = Path.Combine(Home, ".gitconfig");
        if (!File.Exists(gitconfig))
            File.WriteAllText(gitconfig, """
                [filter "lfs"]
                    process = git-lfs filter-process
                    required = true
                    clean = git-lfs clean -- %f
                    smudge = git-lfs smudge -- %f
                """ + "\n");
        var lib = ctx.ApplicationInfo!.NativeLibraryDir!;

        Link(lib, "git", "git");
        Link(lib, "git", "git-upload-pack");
        Link(lib, "git", "git-receive-pack");
        Link(lib, "git", "git-upload-archive");
        Link(lib, "http", "git-remote-http");
        Link(lib, "http", "git-remote-https");
        Link(lib, "gitshell", "git-shell");
        Link(lib, "bridge", "sourcegit-bridge");
        Link(lib, "lfs", "git-lfs");
        Link(lib, "flow", "git-flow");
        Link(lib, "ssh", "ssh");
        Link(lib, "sshkeygen", "ssh-keygen");

        var sshDir = Directory.CreateDirectory(Path.Combine(Home, ".ssh")).FullName;
        File.SetUnixFileMode(sshDir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var config = Path.Combine(sshDir, "config");
        if (!File.Exists(config))
            File.WriteAllText(config, string.Empty);
        var certs = "/apex/com.android.conscrypt/cacerts";
        if (!Directory.Exists(certs))
            certs = "/system/etc/security/cacerts";

        Environment.SetEnvironmentVariable("HOME", Home);
        Environment.SetEnvironmentVariable("TMPDIR", ctx.CacheDir!.AbsolutePath);
        Environment.SetEnvironmentVariable("PATH", Bin + ":/system/bin");
        Environment.SetEnvironmentVariable("GIT_EXEC_PATH", Bin);
        Environment.SetEnvironmentVariable("GIT_SSL_CAPATH", certs);
        Environment.SetEnvironmentVariable("SSL_CERT_DIR", certs);
        Environment.SetEnvironmentVariable("GIT_CONFIG_NOSYSTEM", "1");
        Environment.SetEnvironmentVariable("GIT_TEMPLATE_DIR", templates);
        Environment.SetEnvironmentVariable("GIT_TERMINAL_PROMPT", "0");
        Environment.SetEnvironmentVariable("GIT_ASKPASS", Bridge);
        Environment.SetEnvironmentVariable("SSH_ASKPASS", Bridge);
        Environment.SetEnvironmentVariable("SSH_ASKPASS_REQUIRE", "force");
        Environment.SetEnvironmentVariable("SOURCEGIT_SOCKET", SocketPath);
        Environment.SetEnvironmentVariable("GIT_SSH_COMMAND", SshCommand(null));
        OS.CredentialHelper = string.Empty;

        return new OS.Directories
        {
            ConfigDir = Directory.CreateDirectory(Path.Combine(Home, "config")).FullName,
            CacheDir = ctx.CacheDir!.AbsolutePath
        };
    }

    private static void Link(string lib, string native, string name)
    {
        var source = Path.Combine(lib, $"libsourcegit_{native}.so");
        var target = Path.Combine(Bin, name);
        var file = new FileInfo(target);
        if (!File.Exists(source))
        {
            if (file.LinkTarget != null)
                file.Delete();
            return;
        }

        if (file.LinkTarget == source)
            return;
        file.Delete();
        File.CreateSymbolicLink(target, source);
    }

    public static string QuoteShell(string value) => "'" + value.Replace("'", "'\"'\"'", StringComparison.Ordinal) + "'";

    public static string SshCommand(string key)
    {
        var ssh = Path.Combine(Home, ".ssh");
        var identity = string.IsNullOrEmpty(key)
            ? " -i " + QuoteShell(Path.Combine(ssh, "id_ed25519")) + " -i " + QuoteShell(Path.Combine(ssh, "id_rsa"))
            : " -i " + QuoteShell(key) + " -o IdentitiesOnly=yes";
        return "ssh -F " + QuoteShell(Path.Combine(ssh, "config")) +
            " -o UserKnownHostsFile=" + QuoteShell(Path.Combine(ssh, "known_hosts")) + identity;
    }

    public static void SetGitEnvironment(ProcessStartInfo start, string key)
    {
        if (!string.IsNullOrEmpty(key))
            start.Environment["GIT_SSH_COMMAND"] = SshCommand(key);
    }

    public void SetupApp(AppBuilder builder) { }
    public void SetupWindow(Window window) { }
    public string FindGitExecutable() => Path.Combine(Bin, "git");
    public string FindTerminal(Models.ShellOrTerminal shell) => string.Empty;
    public List<Models.ExternalTool> FindExternalTools() => [];
    public bool SupportSetSid() => false;
    public string GetSetSidExecutable() => string.Empty;
    public void TerminateProcess(Process proc) => proc.Kill();

    public void OpenTerminal(string workdir, string args) => App.Mobile?.OpenTerminal(workdir);
    public void OpenInFileManager(string path) => App.Mobile?.OpenFiles(path, false);
    public void OpenWithDefaultEditor(string file) => App.Mobile?.OpenFiles(file, true);

    public void OpenBrowser(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var link) || (link.Scheme != "https" && link.Scheme != "http"))
            return;

        try
        {
            _activity.StartActivity(new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(url)));
        }
        catch (ActivityNotFoundException)
        {
            Models.Notification.Send(null, "No browser is available for this link.", true);
        }
    }

    public static void RequestStorage()
    {
        if (global::Android.OS.Environment.IsExternalStorageManager)
        {
            Models.Notification.Send(null, "Shared storage access is already enabled.", false);
            return;
        }

        var uri = global::Android.Net.Uri.Parse("package:" + _activity.PackageName);
        try
        {
            _activity.StartActivity(new Intent(global::Android.Provider.Settings.ActionManageAppAllFilesAccessPermission, uri));
        }
        catch (ActivityNotFoundException)
        {
            _activity.StartActivity(new Intent(global::Android.Provider.Settings.ActionManageAllFilesAccessPermission));
        }
    }

    public static string GetLocalPath(IStorageItem item)
    {
        var path = item?.TryGetLocalPath();
        if (!string.IsNullOrEmpty(path) || item?.Path is not { Scheme: "content" } uri)
            return path;

        if (uri.Host == "com.android.externalstorage.documents")
        {
            var id = Uri.UnescapeDataString(uri.AbsolutePath.Split('/')[^1]);
            var parts = id.Split(':', 2);
            if (parts.Length == 2 && parts[0].Equals("primary", StringComparison.OrdinalIgnoreCase))
                return Path.Combine("/storage/emulated/0", parts[1]);
        }
        return null;
    }

    public static void Finish() => _activity?.Finish();
}
