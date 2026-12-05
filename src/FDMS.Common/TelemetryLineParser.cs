/*
 * FILE          : TelemetryLineParser.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Happy Tyagi
 * FIRST VERSION : 2026-11-05
 * DESCRIPTION   :
 *    Turns one comma separated telemetry line (APPENDIX D) into a
 *    TelemetryRecord. Used for the file lines on the aircraft and for the
 *    packet body on the ground, so both sides read values the same way.
 */

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace FDMS.Common;

//
// CLASS       : TelemetryLineParser
// DESCRIPTION : Parses "date, time, AccelX, AccelY, AccelZ, Weight, Altitude, Pitch, Bank".
//               Handles the trailing comma in the supplied files and one-digit
//               hours, minutes and seconds (9:41:6).
//
public static class TelemetryLineParser
{
    public const int ValueCount = 9;

    private const char ValueSeparator = ',';
    private const string DateTimeFormat = "yyyy-MM-dd H:m:s";
    private const int DateIndex = 0;
    private const int TimeIndex = 1;
    private const int FirstNumberIndex = 2;

    //
    // METHOD      : TryParse
    // DESCRIPTION : Parses one telemetry line.
    // PARAMETERS  : string line              : the text to parse
    //               TelemetryRecord? record  : the parsed record (null on failure)
    //               string error             : why the line is invalid (empty on success)
    // RETURNS     : bool : true if the line is a valid record
    //
    public static bool TryParse(string line, [NotNullWhen(true)] out TelemetryRecord? record, out string error)
    {
        record = null;

        List<string> values = line.Split(ValueSeparator).Select(value => value.Trim()).ToList();

        // The supplied files end every line with a comma, which leaves one empty value
        if (values.Count > 0 && values[^1].Length == 0)
        {
            values.RemoveAt(values.Count - 1);
        }

        if (values.Count != ValueCount)
        {
            error = $"Expected {ValueCount} values but found {values.Count}.";
            return false;
        }

        string dateTimeText = $"{values[DateIndex]} {values[TimeIndex]}";
        if (!DateTime.TryParseExact(dateTimeText, DateTimeFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime timestamp))
        {
            error = $"Invalid date or time '{dateTimeText}'.";
            return false;
        }

        double[] numbers = new double[ValueCount - FirstNumberIndex];
        for (int i = 0; i < numbers.Length; i++)
        {
            string text = values[FirstNumberIndex + i];
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i])
                || !double.IsFinite(numbers[i]))
            {
                error = $"Invalid number '{text}'.";
                return false;
            }
        }

        record = new TelemetryRecord(timestamp, numbers[0], numbers[1], numbers[2], numbers[3],
            numbers[4], numbers[5], numbers[6]);
        error = string.Empty;
        return true;
    }
}
