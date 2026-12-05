/*
 * FILE          : SearchCriteria.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-09
 * DESCRIPTION   :
 *    Search filter used by the GUI and the repositories (REQ-FN-050):
 *    tail number and an inclusive From / To range on the aircraft time.
 */

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace FDMS.GroundTerminal.Core;

//
// RECORD      : SearchCriteria
// DESCRIPTION : Validated search filter. Null values mean "no filter".
//
public sealed record SearchCriteria(string? TailNumber, DateTime? From, DateTime? To,
    int MaxResults = SearchCriteria.DefaultMaxResults)
{
    public const int DefaultMaxResults = 5000;
    public const string DateFormatError = "Dates must be in the form yyyy-MM-dd or yyyy-MM-dd HH:mm:ss.";
    public const string DateOrderError = "The 'From' date must be before the 'To' date.";

    private const string DateOnlyFormat = "yyyy-MM-dd";
    private static readonly string[] DateFormats = { DateOnlyFormat, "yyyy-MM-dd HH:mm:ss" };

    //
    // METHOD      : Matches
    // DESCRIPTION : Checks if a row passes the filter (used by the in-memory repository).
    // PARAMETERS  : TelemetryRow row : the row to check
    // RETURNS     : bool : true if the row matches
    //
    public bool Matches(TelemetryRow row)
    {
        return (TailNumber == null || string.Equals(row.TailNumber, TailNumber, StringComparison.OrdinalIgnoreCase))
            && (From == null || row.PacketTimestamp >= From)
            && (To == null || row.PacketTimestamp <= To);
    }

    //
    // METHOD      : TryCreate
    // DESCRIPTION : Builds criteria from the text typed by the user. A date without
    //               a time in the To box means the end of that day.
    // PARAMETERS  : string? tailText          : tail number (any case)
    //               string? fromText          : From date text
    //               string? toText            : To date text
    //               SearchCriteria? criteria  : the criteria (null on failure)
    //               string error              : message for the user (empty on success)
    // RETURNS     : bool : true if the input is valid
    //
    public static bool TryCreate(string? tailText, string? fromText, string? toText,
        [NotNullWhen(true)] out SearchCriteria? criteria, out string error)
    {
        criteria = null;

        if (!TryParseDate(fromText, false, out DateTime? from) || !TryParseDate(toText, true, out DateTime? to))
        {
            error = DateFormatError;
            return false;
        }

        if (from.HasValue && to.HasValue && from > to)
        {
            error = DateOrderError;
            return false;
        }

        string? tail = string.IsNullOrWhiteSpace(tailText) ? null : tailText.Trim().ToUpperInvariant();
        criteria = new SearchCriteria(tail, from, to);
        error = string.Empty;
        return true;
    }

    private static bool TryParseDate(string? text, bool endOfDay, out DateTime? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        string trimmed = text.Trim();
        if (!DateTime.TryParseExact(trimmed, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateTime parsed))
        {
            return false;
        }

        bool dateOnly = trimmed.Length == DateOnlyFormat.Length;
        value = endOfDay && dateOnly ? parsed.AddDays(1).AddSeconds(-1) : parsed;
        return true;
    }
}
