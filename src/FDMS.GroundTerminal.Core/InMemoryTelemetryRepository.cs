/*
 * FILE          : InMemoryTelemetryRepository.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-10
 * DESCRIPTION   :
 *    Repository kept in memory. Used by the unit tests and as an offline
 *    demo mode when no database is available.
 */

using FDMS.Common;

namespace FDMS.GroundTerminal.Core;

//
// CLASS       : InMemoryTelemetryRepository
// DESCRIPTION : Thread-safe list based repository.
//
public sealed class InMemoryTelemetryRepository : ITelemetryRepository
{
    private readonly object sync = new();
    private readonly List<TelemetryRow> rows = new();
    private readonly List<string> errorPackets = new();

    public IReadOnlyList<string> ErrorPackets
    {
        get { lock (sync) { return errorPackets.ToList(); } }
    }

    public int TelemetryCount
    {
        get { lock (sync) { return rows.Count; } }
    }

    public Task SaveTelemetryAsync(TelemetryPacket packet, DateTime storedAt, CancellationToken token)
    {
        lock (sync)
        {
            rows.Add(TelemetryRow.FromPacket(packet, storedAt));
        }
        return Task.CompletedTask;
    }

    public Task SaveErrorPacketAsync(string rawPacket, string reason, string sourceEndpoint, DateTime storedAt,
        CancellationToken token)
    {
        lock (sync)
        {
            errorPackets.Add(rawPacket);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TelemetryRow>> SearchAsync(SearchCriteria criteria, CancellationToken token)
    {
        lock (sync)
        {
            IReadOnlyList<TelemetryRow> result = rows
                .Where(criteria.Matches)
                .OrderBy(row => row.TailNumber, StringComparer.Ordinal)
                .Take(criteria.MaxResults)
                .ToList();
            return Task.FromResult(result);
        }
    }

    public Task<IReadOnlyList<string>> GetTailNumbersAsync(CancellationToken token)
    {
        lock (sync)
        {
            IReadOnlyList<string> tails = rows.Select(row => row.TailNumber).Distinct().Order().ToList();
            return Task.FromResult(tails);
        }
    }
}
