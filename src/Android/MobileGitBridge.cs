using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace SourceGit.Native;

internal static class MobileGitBridge
{
    private static Socket _listener;

    public static void Start()
    {
        if (_listener != null)
            return;

        var path = AndroidBackend.SocketPath;
        File.Delete(path);
        var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(8);
        _listener = listener;
        _ = AcceptAsync(listener);
    }

    private static async Task AcceptAsync(Socket listener)
    {
        while (true)
        {
            var client = await listener.AcceptAsync().ConfigureAwait(false);
            _ = HandleAsync(client);
        }
    }

    private static async Task HandleAsync(Socket client)
    {
        using var stream = new NetworkStream(client, ownsSocket: true);
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        try
        {
            var action = await reader.ReadLineAsync().ConfigureAwait(false);
            var input = await reader.ReadToEndAsync().ConfigureAwait(false);
            var result = action switch
            {
                "ask" => await Dispatcher.UIThread.InvokeAsync(() => App.Mobile.Prompt(input)),
                "--core-editor" => await Dispatcher.UIThread.InvokeAsync(() => EditAsync(input)),
                "--rebase-todo-editor" => App.TryLaunchAsRebaseTodoEditor([action, input], out var todo) && todo == 0 ? "" : null,
                "--rebase-message-editor" => App.TryLaunchAsRebaseMessageEditor([action, input], out var msg) && msg == 0 ? "" : null,
                _ => null
            };
            await stream.WriteAsync(Encoding.UTF8.GetBytes(result == null ? "1" : "0" + result)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            OS.LogException(ex);
        }
    }

    private static async Task<string> EditAsync(string file)
    {
        var path = Path.GetFullPath(file);
        if (!File.Exists(path))
            return null;

        var saved = false;
        var editor = new Views.CommitMessageEditor();
        editor.AsBuiltin(string.Empty, await File.ReadAllTextAsync(path), message =>
        {
            File.WriteAllText(path, message);
            saved = true;
        });
        await editor.ShowDialog();
        return saved ? "" : null;
    }
}
