/*
 * FILE          : PacketProcessor.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Donald Attu
 * FIRST VERSION : 2026-11-11
 * DESCRIPTION   :
 *    Validates each received packet (REQ-FN-010). Bad packets are dropped and
 *    stored as-is (REQ-FN-020); good packets are stored with the local time
 *    and announced to the GUI (REQ-FN-030). Also keeps the packet counters.
 */

using System.Collections.Concurrent;
using FDMS.Common;

namespace FDMS.GroundTerminal.Core;

//
// CLASS       : PacketProcessor
// DESCRIPTION : Decides the outcome of every packet. Safe to call from several
//               aircraft connections at once.
//
public sealed class PacketProcessor
{
    private readonly ITelemetryRepository repository;
    private readonly IChecksumCalculator checksumCalculator;
    private readonly Func<DateTime> clock;
    private readonly ConcurrentDictionary<string, uint> lastSequence = new();

    private long receivedCount;
    private long acceptedCount;
    private long rejectedCount;
    private long missingCount;

    // Raised after a valid packet is stored (Observer - the processor does not know the GUI)
    public event Action<TelemetryRow>? TelemetryAccepted;

    // Raised for rejected packets and storage failures
    public event Action<PacketProcessingResult>? PacketRejected;

    public PacketProcessor(ITelemetryRepository repository, IChecksumCalculator checksumCalculator,
        Func<DateTime>? clock = null)
    {
        this.repository = repository;
        this.checksumCalculator = checksumCalculator;
        this.clock = clock ?? (() => DateTime.Now);
    }

    public long ReceivedCount => Interlocked.Read(ref receivedCount);
    public long AcceptedCount => Interlocked.Read(ref acceptedCount);
    public long RejectedCount => Interlocked.Read(ref rejectedCount);
    public long MissingCount => Interlocked.Read(ref missingCount);

    //
    // METHOD      : ProcessAsync
    // DESCRIPTION : Validates, stores and reports one received packet.
    // PARAMETERS  : string raw             : the packet text as received
    //               string sourceEndpoint  : sender address (IP:port)
    //               CancellationToken token: cancels storage
    // RETURNS     : Task<PacketProcessingResult> : what happened to the packet
    //
    public async Task<PacketProcessingResult> ProcessAsync(string raw, string sourceEndpoint, CancellationToken token)
    {
        Interlocked.Increment(ref receivedCount);
        DateTime storedAt = clock();

        if (!PacketSerializer.TryDeserialize(raw, out TelemetryPacket? packet, out string error))
        {
            return await RejectAsync(raw, sourceEndpoint, PacketOutcome.RejectedMalformed, error, storedAt, token);
        }

        int calculated;
        try
        {
            calculated = checksumCalculator.Calculate(packet.Record);
        }
        catch (OverflowException ex)
        {
            return await RejectAsync(raw, sourceEndpoint, PacketOutcome.RejectedMalformed, ex.Message, storedAt, token);
        }

        if (calculated != packet.Checksum)
        {
            string reason = $"Checksum mismatch: packet {packet.Checksum}, calculated {calculated}.";
            return await RejectAsync(raw, sourceEndpoint, PacketOutcome.RejectedChecksum, reason, storedAt, token);
        }

        TrackSequence(packet);

        try
        {
            await repository.SaveTelemetryAsync(packet, storedAt, token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var failed = new PacketProcessingResult(PacketOutcome.StorageFailed, $"Database error: {ex.Message}", null);
            PacketRejected?.Invoke(failed);
            return failed;
        }

        Interlocked.Increment(ref acceptedCount);
        TelemetryRow row = TelemetryRow.FromPacket(packet, storedAt);
        TelemetryAccepted?.Invoke(row);
        return new PacketProcessingResult(PacketOutcome.Accepted, string.Empty, row);
    }

    //
    // METHOD      : RejectAsync
    // DESCRIPTION : Counts a rejected packet and stores its raw text (no parsing).
    // PARAMETERS  : string raw, string source, PacketOutcome outcome, string reason,
    //               DateTime storedAt, CancellationToken token
    // RETURNS     : Task<PacketProcessingResult> : the rejection result
    //
    private async Task<PacketProcessingResult> RejectAsync(string raw, string source, PacketOutcome outcome,
        string reason, DateTime storedAt, CancellationToken token)
    {
        Interlocked.Increment(ref rejectedCount);

        try
        {
            await repository.SaveErrorPacketAsync(raw, reason, source, storedAt, token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            reason += $" (raw packet not stored: {ex.Message})";
        }

        var result = new PacketProcessingResult(outcome, reason, null);
        PacketRejected?.Invoke(result);
        return result;
    }

    //
    // METHOD      : TrackSequence
    // DESCRIPTION : Counts packets missing between two sequence numbers of the
    //               same aircraft. A lower number means the aircraft restarted,
    //               which is not a gap. long maths avoids uint wrap-around.
    // PARAMETERS  : TelemetryPacket packet : the valid packet
    // RETURNS     : void
    //
    private void TrackSequence(TelemetryPacket packet)
    {
        if (lastSequence.TryGetValue(packet.TailNumber, out uint last) && packet.SequenceNumber > last)
        {
            long gap = (long)packet.SequenceNumber - last - 1;
            if (gap > 0)
            {
                Interlocked.Add(ref missingCount, gap);
            }
        }

        lastSequence[packet.TailNumber] = packet.SequenceNumber;
    }
}
