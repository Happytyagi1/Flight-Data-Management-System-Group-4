/*
 * FILE          : Program.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Happy Tyagi
 * FIRST VERSION : 2026-11-08
 * DESCRIPTION   :
 *    Entry point of the Aircraft Transmission System. Builds the objects,
 *    prints each packet sent and returns an exit code:
 *        0 = success, 1 = bad arguments, 2 = file not found, 3 = link failed.
 */

using FDMS.Common;

namespace FDMS.AircraftTransmitter;

internal static class Program
{
    private const int ExitSuccess = 0;
    private const int ExitBadArguments = 1;
    private const int ExitFileNotFound = 2;
    private const int ExitLinkFailed = 3;

    private static async Task<int> Main(string[] args)
    {
        if (!TransmitterOptions.TryParse(args, out TransmitterOptions? options, out string error))
        {
            Console.WriteLine(error);
            Console.WriteLine(TransmitterOptions.Usage);
            return ExitBadArguments;
        }

        if (!File.Exists(options.FilePath))
        {
            Console.WriteLine($"[ERROR] Telemetry file not found: {Path.GetFullPath(options.FilePath)}");
            return ExitFileNotFound;
        }

        using var cancel = new CancellationTokenSource();
        Console.CancelKeyPress += (sender, e) =>
        {
            e.Cancel = true;
            cancel.Cancel();
        };

        var reader = new TelemetryFileReader(options.FilePath);
        reader.InvalidLine += (line, reason) => Console.WriteLine($"[WARN] Line {line} skipped: {reason}");

        using var transport = new TcpTelemetryTransport(options.Host, options.Port, Console.WriteLine);
        var controller = new TransmissionController(reader, transport, new ChecksumCalculator(), options);
        controller.PacketSent += text => Console.WriteLine($"[SENT] {text}");
        controller.RecordSkipped += reason => Console.WriteLine($"[WARN] Record skipped: {reason}");

        Console.WriteLine($"Sending {options.FilePath} as {options.TailNumber} to {options.Host}:{options.Port} " +
                          $"every {options.IntervalMilliseconds} ms.");
        try
        {
            uint sent = await controller.RunAsync(cancel.Token);
            Console.WriteLine($"Transmission complete. {sent} packets sent.");
            return ExitSuccess;
        }
        catch (IOException ex)
        {
            Console.WriteLine($"[ERROR] {ex.Message}");
            return ExitLinkFailed;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Transmission stopped by the user.");
            return ExitSuccess;
        }
    }
}
