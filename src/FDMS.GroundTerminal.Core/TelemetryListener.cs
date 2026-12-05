/*
 * FILE          : TelemetryListener.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Donald Attu
 * FIRST VERSION : 2026-11-11
 * DESCRIPTION   :
 *    The ground terminal telemetry socket (REQ-FN-001). Accepts any number of
 *    aircraft at once, reads one packet per line and passes it to the
 *    PacketProcessor. Lines are capped so a huge packet cannot use up memory.
 */

using System.Net;
using System.Net.Sockets;
using System.Text;
using FDMS.Common;

namespace FDMS.GroundTerminal.Core;

//
// CLASS       : TelemetryListener
// DESCRIPTION : TCP listener; each aircraft connection runs on its own task.
//
public sealed class TelemetryListener
{
    private const int ReadBufferSize = 4096;

    private readonly TcpListener listener;
    private readonly PacketProcessor processor;
    private int connectionCount;

    // Raised when an aircraft connects or disconnects, with the new count
    public event Action<int>? ConnectionCountChanged;

    // Raised for socket errors
    public event Action<string>? ListenerError;

    public TelemetryListener(int port, PacketProcessor processor)
    {
        listener = new TcpListener(IPAddress.Any, port);
        this.processor = processor;
    }

    // The port actually in use (useful when 0 was given)
    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    //
    // METHOD      : StartAsync
    // DESCRIPTION : Opens the socket (throws SocketException at once if the port
    //               is in use) and accepts aircraft until cancelled.
    // PARAMETERS  : CancellationToken token : stops the listener
    // RETURNS     : Task : completes when the listener stops
    //
    public Task StartAsync(CancellationToken token)
    {
        listener.Start();
        return AcceptLoopAsync(token);
    }

    public void Stop()
    {
        listener.Stop();
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(token);
                _ = HandleClientAsync(client, token);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
        catch (ObjectDisposedException)
        {
            // Listener stopped
        }
        catch (SocketException ex)
        {
            ListenerError?.Invoke($"ListenerError: {ex.Message}");
        }
    }

    //
    // METHOD      : HandleClientAsync
    // DESCRIPTION : Reads lines from one aircraft. Each packet is processed before
    //               the next is read, so the aircraft's packets are stored in order.
    // PARAMETERS  : TcpClient client        : the aircraft connection
    //               CancellationToken token : stops reading
    // RETURNS     : Task
    //
    private async Task HandleClientAsync(TcpClient client, CancellationToken token)
    {
        string source = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
        ConnectionCountChanged?.Invoke(Interlocked.Increment(ref connectionCount));

        try
        {
            using (client)
            using (var reader = new StreamReader(client.GetStream(), Encoding.ASCII))
            {
                var buffer = new char[ReadBufferSize];
                var line = new StringBuilder();
                int count;

                while ((count = await reader.ReadAsync(buffer.AsMemory(), token)) > 0)
                {
                    for (int i = 0; i < count; i++)
                    {
                        char c = buffer[i];
                        if (c == '\n')
                        {
                            await DeliverAsync(line, source, token);
                        }
                        else if (c != '\r' && line.Length <= PacketSerializer.MaxPacketLength)
                        {
                            // Keep one character past the limit so the packet is rejected as too long
                            line.Append(c);
                        }
                    }
                }

                await DeliverAsync(line, source, token);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is SocketException
                                   || ex is OperationCanceledException || ex is ObjectDisposedException)
        {
            // Aircraft disconnected or the terminal is closing
        }
        finally
        {
            ConnectionCountChanged?.Invoke(Interlocked.Decrement(ref connectionCount));
        }
    }

    private async Task DeliverAsync(StringBuilder line, string source, CancellationToken token)
    {
        if (line.Length == 0)
        {
            return;
        }

        string raw = line.ToString();
        line.Clear();
        await processor.ProcessAsync(raw, source, token);
    }
}
