/*
 * FILE          : TelemetryFileReader.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Happy Tyagi
 * FIRST VERSION : 2026-11-07
 * DESCRIPTION   :
 *    Reads an aircraft telemetry file (APPENDIX D) one line at a time.
 *    Blank lines are skipped silently; malformed lines are reported and skipped.
 */

using FDMS.Common;

namespace FDMS.AircraftTransmitter;

//
// INTERFACE   : ITelemetrySource
// DESCRIPTION : Anything that can supply telemetry records to the transmitter.
//
public interface ITelemetrySource
{
    // Raised for each malformed line: (line number, reason)
    event Action<int, string>? InvalidLine;

    IEnumerable<TelemetryRecord> ReadRecords();
}

//
// CLASS       : TelemetryFileReader
// DESCRIPTION : Reads records from a telemetry file on demand (iterator).
//
public sealed class TelemetryFileReader : ITelemetrySource
{
    private readonly string filePath;

    public event Action<int, string>? InvalidLine;

    public TelemetryFileReader(string filePath)
    {
        this.filePath = filePath;
    }

    //
    // METHOD      : ReadRecords
    // DESCRIPTION : Returns each valid record in the file, in order.
    //               Throws FileNotFoundException if the file does not exist.
    // PARAMETERS  : none
    // RETURNS     : IEnumerable<TelemetryRecord> : the valid records
    //
    public IEnumerable<TelemetryRecord> ReadRecords()
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Telemetry file not found.", filePath);
        }

        int lineNumber = 0;
        foreach (string line in File.ReadLines(filePath))
        {
            lineNumber++;

            // The supplied files end with a line holding one space
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (TelemetryLineParser.TryParse(line, out TelemetryRecord? record, out string error))
            {
                yield return record;
            }
            else
            {
                InvalidLine?.Invoke(lineNumber, error);
            }
        }
    }
}
