/*
 * FILE          : TransmitterOptions.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Happy Tyagi
 * FIRST VERSION : 2026-11-07
 * DESCRIPTION   :
 *    Reads and validates the Aircraft Transmitter command line:
 *    --file, --host, --port, --interval, --tail and --corrupt-every.
 */

using System.Diagnostics.CodeAnalysis;
using FDMS.Common;

namespace FDMS.AircraftTransmitter;

//
// CLASS       : TransmitterOptions
// DESCRIPTION : Settings for one transmission run.
//
public sealed class TransmitterOptions
{
    public const string DefaultHost = "127.0.0.1";
    public const int DefaultPort = 5000;
    public const int DefaultIntervalMilliseconds = 1000;
    public const string Usage =
        "Usage: FDMS.AircraftTransmitter --file <path> [--host <address>] [--port <1-65535>] " +
        "[--interval <ms>] [--tail <tail number>] [--corrupt-every <N>]";

    private const int MinPort = 1;
    private const int MaxPort = 65535;
    private const int MinInterval = 1;

    public string FilePath { get; private set; } = string.Empty;
    public string TailNumber { get; private set; } = string.Empty;
    public string Host { get; private set; } = DefaultHost;
    public int Port { get; private set; } = DefaultPort;
    public int IntervalMilliseconds { get; private set; } = DefaultIntervalMilliseconds;

    // Test hook: add 1 to the checksum of every Nth packet (0 = never)
    public int CorruptEvery { get; private set; }

    //
    // METHOD      : TryParse
    // DESCRIPTION : Parses the command line arguments.
    // PARAMETERS  : string[] args                : command line arguments
    //               TransmitterOptions? options  : the parsed options (null on failure)
    //               string error                 : the problem found (empty on success)
    // RETURNS     : bool : true if the arguments are valid
    //
    public static bool TryParse(string[] args, [NotNullWhen(true)] out TransmitterOptions? options, out string error)
    {
        options = null;
        var result = new TransmitterOptions();
        string? tail = null;

        for (int i = 0; i < args.Length; i += 2)
        {
            string name = args[i].ToLowerInvariant();
            if (i + 1 >= args.Length)
            {
                error = $"Missing value for option '{args[i]}'.";
                return false;
            }

            string value = args[i + 1];
            switch (name)
            {
                case "--file":
                    result.FilePath = value;
                    break;

                case "--host":
                    result.Host = value;
                    break;

                case "--tail":
                    tail = value;
                    break;

                case "--port":
                    if (!int.TryParse(value, out int port) || port < MinPort || port > MaxPort)
                    {
                        error = $"--port must be a whole number from {MinPort} to {MaxPort}.";
                        return false;
                    }
                    result.Port = port;
                    break;

                case "--interval":
                    if (!int.TryParse(value, out int interval) || interval < MinInterval)
                    {
                        error = "--interval must be a whole number of milliseconds greater than 0.";
                        return false;
                    }
                    result.IntervalMilliseconds = interval;
                    break;

                case "--corrupt-every":
                    if (!int.TryParse(value, out int every) || every < 0)
                    {
                        error = "--corrupt-every must be a whole number of 0 or more.";
                        return false;
                    }
                    result.CorruptEvery = every;
                    break;

                default:
                    error = $"Unknown option '{args[i]}'.";
                    return false;
            }
        }

        if (string.IsNullOrWhiteSpace(result.FilePath))
        {
            error = "The --file option is required.";
            return false;
        }

        // The tail number comes from the file name (C-FGAX.dat) unless --tail is given
        result.TailNumber = (tail ?? Path.GetFileNameWithoutExtension(result.FilePath)).Trim().ToUpperInvariant();
        if (!PacketSerializer.IsValidTailNumber(result.TailNumber))
        {
            error = "The tail number must be 1 to 10 characters of A-Z, 0-9 or '-'.";
            return false;
        }

        options = result;
        error = string.Empty;
        return true;
    }
}
