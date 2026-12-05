/*
 * FILE          : TransmitterTests.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Happy Tyagi
 * FIRST VERSION : 2026-11-16
 * DESCRIPTION   :
 *    Unit tests for the Aircraft Transmitter: file reader (ATS-READ),
 *    command line options (ATS-OPT) and transmission controller (ATS-CTL).
 */

using FDMS.AircraftTransmitter;
using FDMS.Common;

namespace FDMS.Tests;

public class TelemetryFileReaderTests
{
    [Theory]
    [InlineData("C-CHEW.dat")]
    [InlineData("C-FGAX.dat")]
    [InlineData("C-GEFC.dat")]
    public void ATSREAD01_ProvidedFiles_ReadWithoutErrors(string fileName)
    {
        string path = TestHelpers.DataPath(fileName);
        var reader = new TelemetryFileReader(path);
        int invalid = 0;
        reader.InvalidLine += (_, _) => invalid++;

        int count = reader.ReadRecords().Count();
        int expected = File.ReadAllLines(path).Count(line => line.Trim().Length > 0);

        Assert.Equal(0, invalid);
        Assert.Equal(expected, count);
    }

    [Fact]
    public void ATSREAD02_MalformedFile_SkipsBadLinesAndKeepsGoodOnes()
    {
        var reader = new TelemetryFileReader(TestHelpers.DataPath("OffNominal/C-TMALF.dat"));
        var badLines = new List<int>();
        reader.InvalidLine += (line, _) => badLines.Add(line);

        int count = reader.ReadRecords().Count();

        Assert.Equal(3, count);
        Assert.Equal(new[] { 4, 5, 6, 7, 8, 9 }, badLines);
    }

    [Fact]
    public void ATSREAD03_EmptyFile_GivesNoRecords()
    {
        var reader = new TelemetryFileReader(TestHelpers.DataPath("OffNominal/C-TEMPTY.dat"));

        Assert.Empty(reader.ReadRecords());
    }

    [Fact]
    public void ATSREAD04_MissingFile_ThrowsFileNotFound()
    {
        var reader = new TelemetryFileReader(TestHelpers.DataPath("NoSuchFile.dat"));

        Assert.Throws<FileNotFoundException>(() => reader.ReadRecords().ToList());
    }
}

public class TransmitterOptionsTests
{
    [Theory]
    [InlineData(new string[0], "The --file option is required.")]
    [InlineData(new[] { "--file" }, "Missing value for option '--file'.")]
    [InlineData(new[] { "--file", "C-FGAX.dat", "--port", "70000" }, "--port must be a whole number from 1 to 65535.")]
    [InlineData(new[] { "--file", "C-FGAX.dat", "--interval", "0" }, "--interval must be a whole number of milliseconds greater than 0.")]
    [InlineData(new[] { "--file", "C-FGAX.dat", "--speed", "5" }, "Unknown option '--speed'.")]
    public void ATSOPT01_InvalidArguments_AreRejected(string[] args, string expectedError)
    {
        bool ok = TransmitterOptions.TryParse(args, out TransmitterOptions? options, out string error);

        Assert.False(ok);
        Assert.Null(options);
        Assert.Equal(expectedError, error);
    }

    [Fact]
    public void ATSOPT02_OnlyFile_UsesDefaultsAndFileNameAsTail()
    {
        bool ok = TransmitterOptions.TryParse(new[] { "--file", "TestData/c-fgax.dat" }, out TransmitterOptions? options, out _);

        Assert.True(ok);
        Assert.Equal("C-FGAX", options!.TailNumber);
        Assert.Equal(TransmitterOptions.DefaultHost, options.Host);
        Assert.Equal(TransmitterOptions.DefaultPort, options.Port);
        Assert.Equal(TransmitterOptions.DefaultIntervalMilliseconds, options.IntervalMilliseconds);
        Assert.Equal(0, options.CorruptEvery);
    }

    [Fact]
    public void ATSOPT03_AllOptions_AreRead()
    {
        string[] args = { "--file", "a.dat", "--host", "10.0.0.5", "--port", "6000", "--interval", "250",
            "--tail", "c-test", "--corrupt-every", "3" };

        bool ok = TransmitterOptions.TryParse(args, out TransmitterOptions? options, out _);

        Assert.True(ok);
        Assert.Equal("C-TEST", options!.TailNumber);
        Assert.Equal("10.0.0.5", options.Host);
        Assert.Equal(6000, options.Port);
        Assert.Equal(250, options.IntervalMilliseconds);
        Assert.Equal(3, options.CorruptEvery);
    }
}

public class TransmissionControllerTests
{
    // Fake transport that keeps the packets instead of using a socket
    private sealed class FakeTransport : ITelemetryTransport
    {
        public List<string> Sent { get; } = new();
        public Task ConnectAsync(CancellationToken token) => Task.CompletedTask;

        public Task SendAsync(string packetText, CancellationToken token)
        {
            Sent.Add(packetText);
            return Task.CompletedTask;
        }
    }

    private static (TransmissionController, FakeTransport) Create(string file, params string[] extraArgs)
    {
        string path = TestHelpers.DataPath(file);
        string[] args = new[] { "--file", path, "--tail", "C-TEST", "--interval", "1" }.Concat(extraArgs).ToArray();
        TransmitterOptions.TryParse(args, out TransmitterOptions? options, out _);

        var transport = new FakeTransport();
        var controller = new TransmissionController(new TelemetryFileReader(path), transport,
            new ChecksumCalculator(), options!);
        return (controller, transport);
    }

    [Fact]
    public async Task ATSCTL01_SendsEveryRecordWithSequenceFromOne()
    {
        (TransmissionController controller, FakeTransport transport) = Create("OffNominal/C-TSHORT.dat");

        uint sent = await controller.RunAsync(CancellationToken.None);

        Assert.Equal(5u, sent);
        for (int i = 0; i < transport.Sent.Count; i++)
        {
            Assert.StartsWith($"C-TEST|{i + 1}|", transport.Sent[i]);
        }
    }

    [Fact]
    public async Task ATSCTL02_SentPackets_HaveValidChecksums()
    {
        (TransmissionController controller, FakeTransport transport) = Create("OffNominal/C-TSHORT.dat");

        await controller.RunAsync(CancellationToken.None);

        foreach (string text in transport.Sent)
        {
            Assert.True(PacketSerializer.TryDeserialize(text, out TelemetryPacket? packet, out _));
            Assert.Equal(ChecksumCalculator.Calculate(packet.Record.Altitude, packet.Record.Pitch, packet.Record.Bank),
                packet.Checksum);
        }
    }

    [Fact]
    public async Task ATSCTL03_CorruptEvery_ChangesOnlyEveryNthChecksum()
    {
        (TransmissionController controller, FakeTransport transport) = Create("OffNominal/C-TSHORT.dat",
            "--corrupt-every", "2");
        var calculator = new ChecksumCalculator();

        await controller.RunAsync(CancellationToken.None);

        bool[] corrupted = transport.Sent.Select(text =>
        {
            PacketSerializer.TryDeserialize(text, out TelemetryPacket? packet, out _);
            return calculator.Calculate(packet!.Record) != packet.Checksum;
        }).ToArray();
        Assert.Equal(new[] { false, true, false, true, false }, corrupted);
    }

    [Fact]
    public async Task ATSCTL04_ChecksumOverflow_SkipsRecordAndContinues()
    {
        (TransmissionController controller, FakeTransport transport) = Create("OffNominal/C-TEXTRM.dat");
        var skipped = new List<string>();
        controller.RecordSkipped += skipped.Add;

        uint sent = await controller.RunAsync(CancellationToken.None);

        Assert.Equal(4u, sent);
        Assert.Single(skipped);
        Assert.Equal(4, transport.Sent.Count);
    }
}
