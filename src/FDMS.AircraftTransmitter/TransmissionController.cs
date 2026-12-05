/*
 * FILE          : TransmissionController.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Happy Tyagi
 * FIRST VERSION : 2026-11-08
 * DESCRIPTION   :
 *    Main loop of the aircraft: read a record, packetize it, calculate the
 *    checksum and send it - one packet per tick (REQ-FN-080, REQ-FN-090).
 *    A PeriodicTimer is used so the send time does not add drift.
 */

using FDMS.Common;

namespace FDMS.AircraftTransmitter;

//
// CLASS       : TransmissionController
// DESCRIPTION : Sends every record from the source to the ground terminal.
//
public sealed class TransmissionController
{
    private const int ChecksumCorruption = 1;

    private readonly ITelemetrySource source;
    private readonly ITelemetryTransport transport;
    private readonly IChecksumCalculator checksumCalculator;
    private readonly TransmitterOptions options;

    // Raised after each packet is sent, with the packet text
    public event Action<string>? PacketSent;

    // Raised when a record cannot be sent, with the reason
    public event Action<string>? RecordSkipped;

    public TransmissionController(ITelemetrySource source, ITelemetryTransport transport,
        IChecksumCalculator checksumCalculator, TransmitterOptions options)
    {
        this.source = source;
        this.transport = transport;
        this.checksumCalculator = checksumCalculator;
        this.options = options;
    }

    //
    // METHOD      : BuildPacket
    // DESCRIPTION : Wraps a record in a packet with its checksum. If --corrupt-every
    //               is set, every Nth packet gets a wrong checksum (test hook).
    //               Throws OverflowException if the checksum does not fit in an int.
    // PARAMETERS  : TelemetryRecord record : the telemetry to send
    //               uint sequenceNumber    : the packet sequence number
    // RETURNS     : TelemetryPacket : the packet
    //
    public TelemetryPacket BuildPacket(TelemetryRecord record, uint sequenceNumber)
    {
        int checksum = checksumCalculator.Calculate(record);

        if (options.CorruptEvery > 0 && sequenceNumber % options.CorruptEvery == 0)
        {
            checksum += ChecksumCorruption;
        }

        return new TelemetryPacket(options.TailNumber, sequenceNumber, record, checksum);
    }

    //
    // METHOD      : RunAsync
    // DESCRIPTION : Connects and sends all records, one per interval.
    // PARAMETERS  : CancellationToken token : stops the transmission
    // RETURNS     : Task<uint> : number of packets sent
    //
    public async Task<uint> RunAsync(CancellationToken token)
    {
        await transport.ConnectAsync(token);

        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(options.IntervalMilliseconds));
        uint sent = 0;

        foreach (TelemetryRecord record in source.ReadRecords())
        {
            TelemetryPacket packet;
            try
            {
                packet = BuildPacket(record, sent + 1);
            }
            catch (OverflowException ex)
            {
                RecordSkipped?.Invoke($"{record.Timestamp:yyyy-MM-dd HH:mm:ss} - {ex.Message}");
                continue;
            }

            // The first packet goes out at once, then one per tick
            if (sent > 0)
            {
                await timer.WaitForNextTickAsync(token);
            }

            string text = PacketSerializer.Serialize(packet);
            await transport.SendAsync(text, token);
            sent++;
            PacketSent?.Invoke(text);
        }

        return sent;
    }
}
