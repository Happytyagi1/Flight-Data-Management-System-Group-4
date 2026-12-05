/*
 * FILE          : Program.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-15
 * DESCRIPTION   :
 *    Test tool that sends hand-written packets (good and bad) to the ground
 *    terminal, exactly as written in a text file. Lines starting with '#'
 *    are comments and blank lines are skipped. Used for the off-nominal
 *    ground terminal tests (GTP-xx).
 *
 *    Usage: FDMS.PacketInjector --file <path> [--host <address>] [--port <n>]
 *                               [--delay <ms>] [--oversize <length>]
 */

using System.Net.Sockets;
using System.Text;

namespace FDMS.PacketInjector;

internal static class Program
{
    private const int ExitOk = 0;
    private const int ExitBadArguments = 1;
    private const int ExitFileNotFound = 2;
    private const int ExitCannotConnect = 3;

    private const string CommentPrefix = "#";
    private const char OversizeFill = 'X';

    private const string Usage =
        "Usage: FDMS.PacketInjector --file <path> [--host <address>] [--port <n>] [--delay <ms>] [--oversize <length>]";

    //
    // METHOD      : Main
    // DESCRIPTION : Reads the options, connects and sends each packet line.
    // PARAMETERS  : string[] args : command line arguments
    // RETURNS     : int : exit code
    //
    private static async Task<int> Main(string[] args)
    {
        string? file = null;
        string host = "127.0.0.1";
        int port = 5000;
        int delay = 200;
        int oversize = 0;

        for (int i = 0; i < args.Length; i += 2)
        {
            string value = i + 1 < args.Length ? args[i + 1] : string.Empty;
            bool ok = args[i].ToLowerInvariant() switch
            {
                "--file" => (file = value).Length > 0,
                "--host" => (host = value).Length > 0,
                "--port" => int.TryParse(value, out port) && port > 0 && port <= ushort.MaxValue,
                "--delay" => int.TryParse(value, out delay) && delay >= 0,
                "--oversize" => int.TryParse(value, out oversize) && oversize > 0,
                _ => false
            };

            if (!ok)
            {
                Console.WriteLine($"[ERROR] Bad option or value: {args[i]}");
                Console.WriteLine(Usage);
                return ExitBadArguments;
            }
        }

        if (file == null && oversize == 0)
        {
            Console.WriteLine(Usage);
            return ExitBadArguments;
        }

        var packets = new List<string>();
        if (oversize > 0)
        {
            packets.Add(new string(OversizeFill, oversize));
        }

        if (file != null)
        {
            if (!File.Exists(file))
            {
                Console.WriteLine($"[ERROR] Packet file not found: {Path.GetFullPath(file)}");
                return ExitFileNotFound;
            }

            packets.AddRange(File.ReadAllLines(file)
                .Where(line => line.Trim().Length > 0 && !line.StartsWith(CommentPrefix)));
        }

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port);
            using var writer = new StreamWriter(client.GetStream(), Encoding.ASCII) { NewLine = "\n", AutoFlush = true };

            foreach (string packet in packets)
            {
                await writer.WriteLineAsync(packet);
                Console.WriteLine($"[INJECTED] {(packet.Length > 80 ? packet[..80] + "..." : packet)}");
                await Task.Delay(delay);
            }
        }
        catch (SocketException ex)
        {
            Console.WriteLine($"[ERROR] Cannot reach the ground terminal at {host}:{port}. {ex.Message}");
            return ExitCannotConnect;
        }

        Console.WriteLine($"{packets.Count} packets injected.");
        return ExitOk;
    }
}
