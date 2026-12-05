/*
 * FILE          : TestHelpers.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Nathanael Agnintedem Tsayem
 * FIRST VERSION : 2026-11-16
 * DESCRIPTION   :
 *    Shared helpers for the unit tests: finding the TestData folder and
 *    building known-good telemetry.
 */

using FDMS.Common;

namespace FDMS.Tests;

internal static class TestHelpers
{
    private const string TestDataFolder = "TestData";

    // First record of C-FGAX.dat; its checksum is 547
    public const string ValidBody =
        "2025-07-08,19:34:03,-0.319754,-0.716176,1.797150,2154.670410,1643.844116,0.022278,0.033622";
    public const int ValidChecksum = 547;

    public static readonly TelemetryRecord ValidRecord = new(
        new DateTime(2025, 7, 8, 19, 34, 3), -0.319754, -0.716176, 1.797150, 2154.670410, 1643.844116,
        0.022278, 0.033622);

    //
    // METHOD      : DataPath
    // DESCRIPTION : Walks up from the test output folder to find TestData.
    // PARAMETERS  : string relativePath : file path inside TestData
    // RETURNS     : string : full path to the file
    //
    public static string DataPath(string relativePath)
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, TestDataFolder)))
        {
            folder = folder.Parent;
        }

        if (folder == null)
        {
            throw new DirectoryNotFoundException("TestData folder not found.");
        }

        return Path.Combine(folder.FullName, TestDataFolder, relativePath);
    }

    public static string ValidPacket(string tail = "C-FGAX", uint sequence = 1)
    {
        return $"{tail}|{sequence}|{ValidBody}|{ValidChecksum}";
    }
}
