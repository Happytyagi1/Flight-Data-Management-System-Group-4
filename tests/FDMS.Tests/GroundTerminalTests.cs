/*
 * FILE          : GroundTerminalTests.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-17
 * DESCRIPTION   :
 *    Unit tests for the ground terminal logic (GTP), search (SRCH) and
 *    export (EXP), plus one socket integration test (IT-COM-01).
 */

using FDMS.AircraftTransmitter;
using FDMS.Common;
using FDMS.GroundTerminal.Core;

namespace FDMS.Tests;

public class PacketProcessorTests
{
    private static readonly DateTime StoredAt = new(2026, 11, 17, 10, 0, 0);

    private readonly InMemoryTelemetryRepository repository = new();
    private readonly PacketProcessor processor;

    public PacketProcessorTests()
    {
        processor = new PacketProcessor(repository, new ChecksumCalculator(), () => StoredAt);
    }

    private Task<PacketProcessingResult> Process(string raw) =>
        processor.ProcessAsync(raw, "127.0.0.1:50000", CancellationToken.None);

    private static IEnumerable<string> PacketLines(string file) =>
        File.ReadAllLines(TestHelpers.DataPath(file)).Where(line => line.Trim().Length > 0 && !line.StartsWith('#'));

    [Fact]
    public async Task GTP01_ValidPacket_IsStoredAndAnnounced()
    {
        TelemetryRow? announced = null;
        processor.TelemetryAccepted += row => announced = row;

        PacketProcessingResult result = await Process(TestHelpers.ValidPacket());

        Assert.Equal(PacketOutcome.Accepted, result.Outcome);
        Assert.Equal(1, repository.TelemetryCount);
        Assert.Equal("C-FGAX", announced!.TailNumber);
        Assert.Equal(StoredAt, announced.StoredAt);
        Assert.Equal(1, processor.AcceptedCount);
    }

    [Theory]
    [InlineData(548)]
    [InlineData(546)]
    [InlineData(0)]
    public async Task GTP02_WrongChecksum_IsRejectedAndRawStored(int checksum)
    {
        string raw = $"C-FGAX|2|{TestHelpers.ValidBody}|{checksum}";

        PacketProcessingResult result = await Process(raw);

        Assert.Equal(PacketOutcome.RejectedChecksum, result.Outcome);
        Assert.Equal($"Checksum mismatch: packet {checksum}, calculated 547.", result.Reason);
        Assert.Equal(0, repository.TelemetryCount);
        Assert.Equal(raw, Assert.Single(repository.ErrorPackets));
    }

    [Theory]
    [InlineData("hello ground terminal")]
    [InlineData("C-X';DROP TABLE Aircraft;--|11|" + TestHelpers.ValidBody + "|547")]
    public async Task GTP03_MalformedPacket_IsRejectedAndStoredUnchanged(string raw)
    {
        PacketProcessingResult result = await Process(raw);

        Assert.Equal(PacketOutcome.RejectedMalformed, result.Outcome);
        Assert.Equal(raw, Assert.Single(repository.ErrorPackets));
        Assert.Equal(1, processor.RejectedCount);
    }

    [Fact]
    public async Task GTP04_OffNominalPacketSet_GivesExpectedCounts()
    {
        foreach (string raw in PacketLines("Packets/OffNominalPackets.txt"))
        {
            await Process(raw);
        }

        Assert.Equal(18, processor.ReceivedCount);
        Assert.Equal(2, processor.AcceptedCount);
        Assert.Equal(16, processor.RejectedCount);
        Assert.Equal(16, repository.ErrorPackets.Count);
    }

    [Fact]
    public async Task GTP05_SequenceGap_CountsMissingPackets()
    {
        foreach (string raw in PacketLines("Packets/SequenceGap.txt"))
        {
            await Process(raw);
        }

        Assert.Equal(4, processor.AcceptedCount);
        Assert.Equal(2, processor.MissingCount);
    }
}

public class SearchAndExportTests
{
    private static async Task<InMemoryTelemetryRepository> CreateRepository()
    {
        var repository = new InMemoryTelemetryRepository();
        var storedAt = new DateTime(2026, 11, 17, 10, 0, 0);
        TelemetryRecord second = TestHelpers.ValidRecord with { Timestamp = new DateTime(2025, 7, 9, 8, 0, 0) };

        await repository.SaveTelemetryAsync(new TelemetryPacket("C-GEFC", 1, TestHelpers.ValidRecord, 547), storedAt, default);
        await repository.SaveTelemetryAsync(new TelemetryPacket("C-FGAX", 1, TestHelpers.ValidRecord, 547), storedAt, default);
        await repository.SaveTelemetryAsync(new TelemetryPacket("C-FGAX", 2, second, 547), storedAt, default);
        return repository;
    }

    [Fact]
    public async Task SRCH01_TailFilter_IsCaseInsensitive()
    {
        InMemoryTelemetryRepository repository = await CreateRepository();
        SearchCriteria.TryCreate("c-fgax", "", "", out SearchCriteria? criteria, out _);

        IReadOnlyList<TelemetryRow> rows = await repository.SearchAsync(criteria!, default);

        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.Equal("C-FGAX", row.TailNumber));
    }

    [Fact]
    public async Task SRCH02_DateOnlyTo_IncludesWholeDay()
    {
        InMemoryTelemetryRepository repository = await CreateRepository();
        SearchCriteria.TryCreate("", "2025-07-08", "2025-07-08", out SearchCriteria? criteria, out _);

        IReadOnlyList<TelemetryRow> rows = await repository.SearchAsync(criteria!, default);

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "C-FGAX", "C-GEFC" }, rows.Select(row => row.TailNumber));
    }

    [Fact]
    public void SRCH03_BadInput_GivesClearError()
    {
        Assert.False(SearchCriteria.TryCreate("", "08/07/2025", "", out _, out string formatError));
        Assert.Equal(SearchCriteria.DateFormatError, formatError);

        Assert.False(SearchCriteria.TryCreate("", "2025-07-09", "2025-07-08", out _, out string orderError));
        Assert.Equal(SearchCriteria.DateOrderError, orderError);
    }

    [Fact]
    public async Task EXP01_Export_WritesHeaderAndOneLinePerRecord()
    {
        InMemoryTelemetryRepository repository = await CreateRepository();
        SearchCriteria.TryCreate("C-FGAX", "", "", out SearchCriteria? criteria, out _);
        IReadOnlyList<TelemetryRow> rows = await repository.SearchAsync(criteria!, default);
        string path = Path.Combine(Path.GetTempPath(), $"FDMS_EXP01_{Guid.NewGuid():N}.txt");

        try
        {
            int count = TelemetryExporter.Export(rows, path);
            string[] lines = File.ReadAllLines(path);

            Assert.Equal(2, count);
            Assert.Equal(3, lines.Length);
            Assert.Equal(TelemetryExporter.Header, lines[0]);
            Assert.StartsWith("C-FGAX, 1, 2025-07-08, 19:34:03, -0.319754, -0.716176, 1.797150, 2154.670410, " +
                              "1643.844116, 0.022278, 0.033622, 2026-11-17 10:00:00", lines[1]);
            Assert.All(File.ReadAllBytes(path), b => Assert.True(b < 128));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

public class IntegrationTests
{
    private const int TimeoutMilliseconds = 10000;
    private const int PollMilliseconds = 50;

    [Fact]
    public async Task ITCOM01_TransmitterToGroundTerminal_OverRealSocket()
    {
        var repository = new InMemoryTelemetryRepository();
        var processor = new PacketProcessor(repository, new ChecksumCalculator());
        var listener = new TelemetryListener(0, processor);
        using var cancel = new CancellationTokenSource();
        Task listening = listener.StartAsync(cancel.Token);

        string file = TestHelpers.DataPath("OffNominal/C-TSHORT.dat");
        TransmitterOptions.TryParse(new[] { "--file", file, "--port", listener.Port.ToString(), "--interval", "10" },
            out TransmitterOptions? options, out _);

        using (var transport = new TcpTelemetryTransport(options!.Host, options.Port, _ => { }))
        {
            var controller = new TransmissionController(new TelemetryFileReader(file), transport,
                new ChecksumCalculator(), options);
            Assert.Equal(5u, await controller.RunAsync(CancellationToken.None));
        }

        var waited = 0;
        while (repository.TelemetryCount < 5 && waited < TimeoutMilliseconds)
        {
            await Task.Delay(PollMilliseconds);
            waited += PollMilliseconds;
        }

        cancel.Cancel();
        listener.Stop();
        await listening;

        Assert.Equal(5, repository.TelemetryCount);
        Assert.Equal(0, processor.RejectedCount);
        Assert.Equal(0, processor.MissingCount);
    }
}
