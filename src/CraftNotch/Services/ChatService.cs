using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CraftNotch.Services;

/// <summary>
/// Reads a public Twitch channel's chat the way the reference's Chat tab does,
/// but without an account: the anonymous IRC gateway over a WebSocket. Stops
/// cleanly when the tab or the setting turns it off.
/// </summary>
public sealed class ChatService : IDisposable
{
    private const string Gateway = "wss://irc-ws.chat.twitch.tv:443";

    private ClientWebSocket? _socket;
    private CancellationTokenSource? _cts;
    private Task? _pump;

    public ObservableCollection<ChatLine> Lines { get; } = new();
    public bool IsOn { get; private set; }
    public string Channel { get; private set; } = string.Empty;
    public event Action? Changed;

    public void Start(string channel)
    {
        channel = (channel ?? string.Empty).Trim().TrimStart('#').ToLowerInvariant();
        if (channel.Length == 0) return;

        Stop();
        Channel = channel;
        _cts = new CancellationTokenSource();
        IsOn = true;
        Changed?.Invoke();
        _pump = Task.Run(() => RunAsync(channel, _cts.Token));
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        _cts?.Dispose();
        _cts = null;
        _socket = null;
        IsOn = false;
        Changed?.Invoke();
    }

    private async Task RunAsync(string channel, CancellationToken token)
    {
        try
        {
            _socket = new ClientWebSocket();
            await _socket.ConnectAsync(new Uri(Gateway), token);

            await SendAsync("PASS SCHMOOZE\r\n");
            await SendAsync($"NICK justinfan{Random.Shared.Next(10000, 99999)}\r\n");
            await SendAsync($"JOIN #{channel}\r\n");

            var buffer = new byte[8192];
            var pending = new StringBuilder();

            while (!token.IsCancellationRequested && _socket.State == WebSocketState.Open)
            {
                var result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                if (result.MessageType == WebSocketMessageType.Close) break;

                pending.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                int split;
                while ((split = pending.ToString().IndexOf("\r\n", StringComparison.Ordinal)) >= 0)
                {
                    var line = pending.ToString(0, split);
                    pending.Remove(0, split + 2);
                    Handle(line);
                }
            }
        }
        catch
        {
            // Offline, blocked, or cancelled — the tab simply shows "off".
        }
        finally
        {
            IsOn = false;
            Changed?.Invoke();
        }
    }

    private void Handle(string raw)
    {
        if (raw.StartsWith("PING", StringComparison.Ordinal))
        {
            _ = SendAsync("PONG :tmi.twitch.tv\r\n");
            return;
        }

        int text = raw.IndexOf(" PRIVMSG #", StringComparison.Ordinal);
        if (text < 0) return;

        int colon = raw.IndexOf(" :", text + 9, StringComparison.Ordinal);
        if (colon < 0) return;

        string prefix = raw[1..raw.IndexOf('!', 1)];
        string message = raw[(colon + 2)..];

        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            Lines.Add(new ChatLine(prefix, message, DateTime.Now));
            while (Lines.Count > 60) Lines.RemoveAt(0);
        });
    }

    private async Task SendAsync(string payload)
    {
        if (_socket is null) return;
        var bytes = Encoding.UTF8.GetBytes(payload);
        await _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    public void Dispose()
    {
        Stop();
        try { _socket?.Dispose(); } catch { }
        _pump?.Wait(150);
    }
}

public sealed record ChatLine(string User, string Text, DateTime At)
{
    public string Time => At.ToString("HH:mm");
}
