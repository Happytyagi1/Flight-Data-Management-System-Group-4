/*
 * FILE          : TelemetryRow.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-09
 * DESCRIPTION   :
 *    One stored telemetry record as shown on screen and in search results,
 *    plus the outcome of processing a received packet.
 */

using FDMS.Common;

namespace FDMS.GroundTerminal.Core;

//
// RECORD      : TelemetryRow
// DESCRIPTION : A stored record: packet values plus the local time it was stored.
//
public sealed record TelemetryRow(
    string TailNumber,
    long SequenceNumber,
    DateTime PacketTimestamp,
    double AccelX,
    double AccelY,
    double AccelZ,
    double Weight,
    double Altitude,
    double Pitch,
    double Bank,
    DateTime StoredAt)
{
    //
    // METHOD      : FromPacket
    // DESCRIPTION : Builds a row from a valid packet.
    // PARAMETERS  : TelemetryPacket packet : the accepted packet
    //               DateTime storedAt      : local time of storage
    // RETURNS     : TelemetryRow : the row
    //
    public static TelemetryRow FromPacket(TelemetryPacket packet, DateTime storedAt)
    {
        TelemetryRecord r = packet.Record;
        return new TelemetryRow(packet.TailNumber, packet.SequenceNumber, r.Timestamp, r.AccelX, r.AccelY,
            r.AccelZ, r.Weight, r.Altitude, r.Pitch, r.Bank, storedAt);
    }
}

//
// ENUM        : PacketOutcome
// DESCRIPTION : What happened to a received packet.
//
public enum PacketOutcome
{
    Accepted,
    RejectedChecksum,
    RejectedMalformed,
    StorageFailed
}

//
// RECORD      : PacketProcessingResult
// DESCRIPTION : Outcome of one packet, the reason and (if accepted) the stored row.
//
public sealed record PacketProcessingResult(PacketOutcome Outcome, string Reason, TelemetryRow? Row);
