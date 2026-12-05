/*
 * FILE          : CommonTests.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Donald Attu
 * FIRST VERSION : 2026-11-16
 * DESCRIPTION   :
 *    Unit tests for the shared library: checksum (CHK), telemetry line
 *    parser (PAR) and packet serializer (PKT).
 */

using FDMS.Common;

namespace FDMS.Tests;

public class ChecksumTests
{
    [Theory]
    [InlineData(0.0, 0.0, 0.0, 0)]
    [InlineData(1643.844116, 0.022278, 0.033622, 547)]
    [InlineData(3.0, 3.0, 3.0, 3)]
    [InlineData(-300.0, -45.5, -60.25, -135)]
    [InlineData(-2.9, 0.0, 0.0, 0)]
    [InlineData(45000.75, 89.9, 179.9, 15090)]
    public void CHK01_ValidValues_ReturnTruncatedAverage(double altitude, double pitch, double bank, int expected)
    {
        Assert.Equal(expected, ChecksumCalculator.Calculate(altitude, pitch, bank));
    }

    [Theory]
    [InlineData(1E+10)]
    [InlineData(-1E+10)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void CHK02_ValueTooLarge_ThrowsOverflow(double altitude)
    {
        Assert.Throws<OverflowException>(() => ChecksumCalculator.Calculate(altitude, 0, 0));
    }

    [Fact]
    public void CHK03_RecordOverload_UsesAltitudePitchBank()
    {
        Assert.Equal(TestHelpers.ValidChecksum, new ChecksumCalculator().Calculate(TestHelpers.ValidRecord));
    }
}

public class TelemetryLineParserTests
{
    [Theory]
    [InlineData("2025-07-08, 19:34:03, -0.319754, -0.716176, 1.797150, 2154.670410, 1643.844116, 0.022278, 0.033622, ")]
    [InlineData("2025-07-08, 19:34:03, -0.319754, -0.716176, 1.797150, 2154.670410, 1643.844116, 0.022278, 0.033622")]
    [InlineData("2025-07-08,19:34:03,-0.319754,-0.716176,1.797150,2154.670410,1643.844116,0.022278,0.033622,\r")]
    [InlineData("2025-07-08, 19:34:3, -0.319754, -0.716176, 1.797150, 2154.670410, 1643.844116, 0.022278, 0.033622, ")]
    [InlineData("  2025-07-08 ,\t19:34:03 , -0.319754, -0.716176, 1.797150, 2154.670410, 1643.844116, 0.022278, 0.033622 ,  ")]
    public void PAR01_ValidLine_IsParsed(string line)
    {
        bool ok = TelemetryLineParser.TryParse(line, out TelemetryRecord? record, out string error);

        Assert.True(ok, error);
        Assert.Equal(TestHelpers.ValidRecord, record);
    }

    [Fact]
    public void PAR02_SingleDigitTime_IsParsed()
    {
        bool ok = TelemetryLineParser.TryParse("2025-07-08, 0:0:4, 0, 0, 0, 0, 0, 0, 0, ", out TelemetryRecord? record, out _);

        Assert.True(ok);
        Assert.Equal(new DateTime(2025, 7, 8, 0, 0, 4), record!.Timestamp);
    }

    [Theory]
    [InlineData("", "Expected 9 values")]
    [InlineData("this line is not telemetry", "Expected 9 values")]
    [InlineData("2025-07-08, 19:34:03, 1, 2, 3, 4, 5, 6, ", "Expected 9 values but found 8.")]
    [InlineData("2025-07-08, 19:34:03, 1, 2, 3, 4, 5, 6, 7, 8, ", "Expected 9 values but found 10.")]
    [InlineData("2025-13-08, 19:34:03, 1, 2, 3, 4, 5, 6, 7, ", "Invalid date or time")]
    [InlineData("2025-07-08, 25:34:03, 1, 2, 3, 4, 5, 6, 7, ", "Invalid date or time")]
    [InlineData("2025-07-08, 19:34:03, 1, abc, 3, 4, 5, 6, 7, ", "Invalid number 'abc'.")]
    [InlineData("2025-07-08, 19:34:03, 1, 2, NaN, 4, 5, 6, 7, ", "Invalid number 'NaN'.")]
    public void PAR03_InvalidLine_IsRejectedWithReason(string line, string expectedError)
    {
        bool ok = TelemetryLineParser.TryParse(line, out TelemetryRecord? record, out string error);

        Assert.False(ok);
        Assert.Null(record);
        Assert.Contains(expectedError, error);
    }
}

public class PacketSerializerTests
{
    [Fact]
    public void PKT01_Serialize_ProducesExpectedText()
    {
        var packet = new TelemetryPacket("C-FGAX", 1, TestHelpers.ValidRecord, TestHelpers.ValidChecksum);

        Assert.Equal(TestHelpers.ValidPacket(), PacketSerializer.Serialize(packet));
    }

    [Fact]
    public void PKT02_RoundTrip_GivesSamePacket()
    {
        var packet = new TelemetryPacket("C-GEFC", 42, TestHelpers.ValidRecord, TestHelpers.ValidChecksum);

        bool ok = PacketSerializer.TryDeserialize(PacketSerializer.Serialize(packet), out TelemetryPacket? copy, out _);

        Assert.True(ok);
        Assert.Equal(packet, copy);
    }

    [Theory]
    [InlineData("C-FGAX|7|" + TestHelpers.ValidBody, "Expected 4 fields but found 3.")]
    [InlineData("C-FGAX|8|" + TestHelpers.ValidBody + "|547|extra", "Expected 4 fields but found 5.")]
    [InlineData("C-FGAX|-1|" + TestHelpers.ValidBody + "|547", "Invalid sequence number.")]
    [InlineData("C-FGAX|4294967296|" + TestHelpers.ValidBody + "|547", "Invalid sequence number.")]
    [InlineData("C-FGAX|abc|" + TestHelpers.ValidBody + "|547", "Invalid sequence number.")]
    [InlineData("|9|" + TestHelpers.ValidBody + "|547", "Invalid tail number.")]
    [InlineData("c-fgax|10|" + TestHelpers.ValidBody + "|547", "Invalid tail number.")]
    [InlineData("C-FGAX|5|" + TestHelpers.ValidBody + "|547.5", "Invalid checksum.")]
    [InlineData("C-FGAX|12|2025-07-08,19:34:03,1,2,3,4,5,6|547", "Invalid body: Expected 9 values")]
    public void PKT03_MalformedPacket_IsRejectedWithReason(string raw, string expectedError)
    {
        bool ok = PacketSerializer.TryDeserialize(raw, out TelemetryPacket? packet, out string error);

        Assert.False(ok);
        Assert.Null(packet);
        Assert.StartsWith(expectedError, error);
    }

    [Fact]
    public void PKT04_OversizePacket_IsRejected()
    {
        string raw = new('X', PacketSerializer.MaxPacketLength + 1);

        bool ok = PacketSerializer.TryDeserialize(raw, out _, out string error);

        Assert.False(ok);
        Assert.Equal("Packet is longer than 1024 characters.", error);
    }
}
