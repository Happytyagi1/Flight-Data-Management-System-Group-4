/*
 * FILE          : ChecksumCalculator.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Donald Attu
 * FIRST VERSION : 2026-11-04
 * DESCRIPTION   :
 *    Calculates the packet checksum from APPENDIX C:
 *        Checksum = (Altitude + Pitch + Bank) / 3, truncated toward zero.
 *    Both applications use this one class, so they always agree.
 */

namespace FDMS.Common;

//
// INTERFACE   : IChecksumCalculator
// DESCRIPTION : Strategy for calculating a packet checksum.
//
public interface IChecksumCalculator
{
    int Calculate(TelemetryRecord record);
}

//
// CLASS       : ChecksumCalculator
// DESCRIPTION : The APPENDIX C checksum, truncated toward zero (374.70992 -> 374,
//               -135.25 -> -135).
//
public sealed class ChecksumCalculator : IChecksumCalculator
{
    private const double AttitudeValueCount = 3.0;

    //
    // METHOD      : Calculate
    // DESCRIPTION : Calculates the checksum of a telemetry record.
    // PARAMETERS  : TelemetryRecord record : record to calculate the checksum for
    // RETURNS     : int : the checksum
    //
    public int Calculate(TelemetryRecord record)
    {
        return Calculate(record.Altitude, record.Pitch, record.Bank);
    }

    //
    // METHOD      : Calculate
    // DESCRIPTION : Calculates the checksum from the three attitude values.
    //               Throws OverflowException if the result does not fit in an int.
    // PARAMETERS  : double altitude : aircraft altitude
    //               double pitch    : aircraft pitch
    //               double bank     : aircraft bank
    // RETURNS     : int : the average truncated toward zero
    //
    public static int Calculate(double altitude, double pitch, double bank)
    {
        double truncated = Math.Truncate((altitude + pitch + bank) / AttitudeValueCount);

        if (!double.IsFinite(truncated) || truncated > int.MaxValue || truncated < int.MinValue)
        {
            throw new OverflowException("Checksum does not fit in a 32-bit integer.");
        }

        return (int)truncated;
    }
}
