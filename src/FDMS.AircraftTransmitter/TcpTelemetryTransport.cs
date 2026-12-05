/*
 * FILE          : TcpTelemetryTransport.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Happy Tyagi
 * FIRST VERSION : 2026-11-08
 * DESCRIPTION   :
 *    Sends packets to the ground terminal over a TCP socket. Retries the
 *    connection 5 times, 2 seconds apart, and reconnects if the link drops.
 */

using System.Net.Sockets;
using System.Text;

namespace FDMS.AircraftTransmitter;

//
// INTERFACE   : ITelemetryTransport
// DESCRIPTION : Strategy for sending packet text to the ground terminal.
//
public interface ITelemetryTransport
{
    Task ConnectAsync(CancellationToken token);

    Task SendAsync(string packetText, CancellationToken token);
}

//
// CLASS       : TcpTelemetryTransport
// DESCRIPTION : TCP implementation - one ASCII line per packet.
//
public sealed class TcpTelemetryTransport : ITelemetryTransport, IDisposable
{
    private const int MaxConnectAttempts = 5;
    private const int RetryDelayMilliseconds = 2000;
    private const string LineEnd = "\n";

    private readonly string host;
    private readonly int port;
    private readonly Action<string> log;
    private TcpClient? client;
    private NetworkStream? stream;

    public TcpTelemetryTransport(string host, int port, Action<string> log)
    {
        this.host = host;
        this.port = port;
        this.log = log;
    }

    //
    // METHOD      : ConnectAsync
    // DESCRIPTION : Connects to the ground terminal, retrying a few times.
    //               Throws IOException if every attempt fails.
    // PARAMETERS  : CancellationToken token : stops the attempts
    // RETURNS     : Task
    //
    public async Task ConnectAsync(CancellationToken token)
    {
        for (int attempt = 1; attempt <= MaxConnectAttempts; attempt++)
        {
            try
            {
                Close();
                client = new TcpClient();
                await client.ConnectAsync(host, port, token);
                stream = client.GetStream();
                return;
            }
            catch (SocketException)
            {
                string retry = attempt < MaxConnectAttempts ? " Retrying..." : string.Empty;
                log($"Connection attempt {attempt} of {MaxConnectAttempts} to {host}:{port} failed.{retry}");

                if (attempt < MaxConnectAttempts)
                {
                    await Task.Delay(RetryDelayMilliseconds, token);
                }
            }
        }

        throw new IOException($"Cannot reach the ground terminal at {host}:{port}.");
    }

    //
    // METHOD      : SendAsync
    // DESCRIPTION : Sends one packet. If the link is lost it reconnects and
    //               sends the packet again once.
    // PARAMETERS  : string packetText        : the packet without a line feed
    //               CancellationToken token  : cancels the send
    // RETURNS     : Task
    //
    public async Task SendAsync(string packetText, CancellationToken token)
    {
        byte[] data = Encoding.ASCII.GetBytes(packetText + LineEnd);

        try
        {
            if (stream == null)
            {
                throw new IOException("Not connected.");
            }
            await stream.WriteAsync(data, token);
        }
        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
        {
            log("Connection lost. Reconnecting...");
            await ConnectAsync(token);
            await stream!.WriteAsync(data, token);
        }
    }

    public void Dispose()
    {
        Close();
    }

    private void Close()
    {
        stream?.Dispose();
        client?.Dispose();
        stream = null;
        client = null;
    }
}
