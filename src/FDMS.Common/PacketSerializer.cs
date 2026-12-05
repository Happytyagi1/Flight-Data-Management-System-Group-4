/*
 * FILE          : PacketSerializer.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Donald Attu
 * FIRST VERSION : 2026-11-06
 * DESCRIPTION   :
 *    Converts packets to and from the wire format (APPENDIX B):
 *        TAIL|SEQUENCE|DATE,TIME,ACCELX,ACCELY,ACCELZ,WEIGHT,ALTITUDE,PITCH,BANK|CHECKSUM
 *    Each packet is sent as one ASCII line ending in a line feed.
 */

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FDMS.Common;

//
// CLASS       : PacketSerializer
// DESCRIPTION : Builds packet text and checks the structure of received packets.
//               It does not validate the checksum - that is the ground terminal's job.
//
public static class PacketSerializer
{
    public const int MaxPacketLength = 1024;
    public const char FieldSeparator = '|';

    private const int FieldCount = 4;
    private const int TailField = 0;
    private const int SequenceField = 1;
    private const int BodyField = 2;
    private const int ChecksumField = 3;
    private const string DateFormat = "yyyy-MM-dd";
    private const string TimeFormat = "HH:mm:ss";
    private const string NumberFormat = "F6";

    private static readonly Regex TailPattern = new(@"^[A-Z0-9-]{1,10}$");

    //
    // METHOD      : IsValidTailNumber
    // DESCRIPTION : Checks a tail number is 1-10 characters of A-Z, 0-9 or '-'.
    // PARAMETERS  : string tailNumber : the tail number to check
    // RETURNS     : bool : true if it is valid
    //
    public static bool IsValidTailNumber(string tailNumber)
    {
        return TailPattern.IsMatch(tailNumber);
    }

    //
    // METHOD      : FormatBody
    // DESCRIPTION : Builds the packet body: the 9 values separated by commas.
    // PARAMETERS  : TelemetryRecord record : the record to format
    // RETURNS     : string : the body text
    //
    public static string FormatBody(TelemetryRecord record)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;

        return string.Join(",",
            record.Timestamp.ToString(DateFormat, culture),
            record.Timestamp.ToString(TimeFormat, culture),
            record.AccelX.ToString(NumberFormat, culture),
            record.AccelY.ToString(NumberFormat, culture),
            record.AccelZ.ToString(NumberFormat, culture),
            record.Weight.ToString(NumberFormat, culture),
            record.Altitude.ToString(NumberFormat, culture),
            record.Pitch.ToString(NumberFormat, culture),
            record.Bank.ToString(NumberFormat, culture));
    }

    //
    // METHOD      : Serialize
    // DESCRIPTION : Builds the full packet text (without the line feed).
    // PARAMETERS  : TelemetryPacket packet : the packet to send
    // RETURNS     : string : the packet text
    //
    public static string Serialize(TelemetryPacket packet)
    {
        return string.Join(FieldSeparator,
            packet.TailNumber,
            packet.SequenceNumber.ToString(CultureInfo.InvariantCulture),
            FormatBody(packet.Record),
            packet.Checksum.ToString(CultureInfo.InvariantCulture));
    }

    //
    // METHOD      : TryDeserialize
    // DESCRIPTION : Checks the structure of a received packet and rebuilds it.
    // PARAMETERS  : string raw               : the packet text as received
    //               TelemetryPacket? packet  : the packet (null on failure)
    //               string error             : why the packet is malformed (empty on success)
    // RETURNS     : bool : true if the packet is well formed
    //
    public static bool TryDeserialize(string raw, [NotNullWhen(true)] out TelemetryPacket? packet, out string error)
    {
        packet = null;

        if (raw.Length > MaxPacketLength)
        {
            error = $"Packet is longer than {MaxPacketLength} characters.";
            return false;
        }

        string[] fields = raw.Split(FieldSeparator);
        if (fields.Length != FieldCount)
        {
            error = $"Expected {FieldCount} fields but found {fields.Length}.";
            return false;
        }

        if (!IsValidTailNumber(fields[TailField]))
        {
            error = "Invalid tail number.";
            return false;
        }

        if (!uint.TryParse(fields[SequenceField], NumberStyles.None, CultureInfo.InvariantCulture, out uint sequence))
        {
            error = "Invalid sequence number.";
            return false;
        }

        if (!TelemetryLineParser.TryParse(fields[BodyField], out TelemetryRecord? record, out string bodyError))
        {
            error = $"Invalid body: {bodyError}";
            return false;
        }

        if (!int.TryParse(fields[ChecksumField], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int checksum))
        {
            error = "Invalid checksum.";
            return false;
        }

        packet = new TelemetryPacket(fields[TailField], sequence, record, checksum);
        error = string.Empty;
        return true;
    }
}
