/*
 * FILE          : TelemetryModels.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Donald Attu
 * FIRST VERSION : 2026-11-04
 * DESCRIPTION   :
 *    Data models shared by the Aircraft Transmission System and the Ground
 *    Terminal: one telemetry record (APPENDIX D) and one packet (APPENDIX B).
 */

namespace FDMS.Common;

//
// RECORD      : TelemetryRecord
// DESCRIPTION : One line of aircraft telemetry - timestamp, G-Force parameters
//               (Accel X/Y/Z, Weight) and Attitude parameters (Altitude, Pitch, Bank).
//
public sealed record TelemetryRecord(
    DateTime Timestamp,
    double AccelX,
    double AccelY,
    double AccelZ,
    double Weight,
    double Altitude,
    double Pitch,
    double Bank);

//
// RECORD      : TelemetryPacket
// DESCRIPTION : A telemetry record wrapped in the APPENDIX B header (tail number,
//               sequence number) and trailer (checksum).
//
public sealed record TelemetryPacket(
    string TailNumber,
    uint SequenceNumber,
    TelemetryRecord Record,
    int Checksum);
