/*
 * FILE          : TelemetryExporter.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Nathanael Agnintedem Tsayem
 * FIRST VERSION : 2026-11-12
 * DESCRIPTION   :
 *    Writes search results to an ASCII text file (GOL-FN-060): one header
 *    line, then one comma separated line per record.
 */

using System.Globalization;
using System.Text;

namespace FDMS.GroundTerminal.Core;

//
// CLASS       : TelemetryExporter
// DESCRIPTION : Exports telemetry rows to a plain ASCII file.
//
public static class TelemetryExporter
{
    public const string Header =
        "# TailNumber, SequenceNumber, Date, Time, AccelX, AccelY, AccelZ, Weight, Altitude, Pitch, Bank, StoredAt";

    private const string NumberFormat = "F6";

    //
    // METHOD      : Export
    // DESCRIPTION : Writes the rows to the file, replacing it if it exists.
    // PARAMETERS  : IEnumerable<TelemetryRow> rows : rows to export
    //               string path                    : output file
    // RETURNS     : int : number of records written
    //
    public static int Export(IEnumerable<TelemetryRow> rows, string path)
    {
        var lines = new List<string> { Header };
        lines.AddRange(rows.Select(FormatRow));

        File.WriteAllLines(path, lines, Encoding.ASCII);
        return lines.Count - 1;
    }

    private static string FormatRow(TelemetryRow row)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;

        return string.Join(", ",
            row.TailNumber,
            row.SequenceNumber.ToString(culture),
            row.PacketTimestamp.ToString("yyyy-MM-dd", culture),
            row.PacketTimestamp.ToString("HH:mm:ss", culture),
            row.AccelX.ToString(NumberFormat, culture),
            row.AccelY.ToString(NumberFormat, culture),
            row.AccelZ.ToString(NumberFormat, culture),
            row.Weight.ToString(NumberFormat, culture),
            row.Altitude.ToString(NumberFormat, culture),
            row.Pitch.ToString(NumberFormat, culture),
            row.Bank.ToString(NumberFormat, culture),
            row.StoredAt.ToString("yyyy-MM-dd HH:mm:ss.fff", culture));
    }
}
