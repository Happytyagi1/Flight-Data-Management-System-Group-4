/*
 * FILE          : ITelemetryRepository.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-09
 * DESCRIPTION   :
 *    Repository interface for all ground terminal storage, so the rest of
 *    the program does not depend on SQL Server.
 */

using FDMS.Common;

namespace FDMS.GroundTerminal.Core;

//
// INTERFACE   : ITelemetryRepository
// DESCRIPTION : Stores telemetry and rejected packets, and searches stored telemetry.
//
public interface ITelemetryRepository
{
    // Stores one valid packet in the G-Force and Attitude tables
    Task SaveTelemetryAsync(TelemetryPacket packet, DateTime storedAt, CancellationToken token);

    // Stores a rejected packet exactly as received (REQ-FN-020)
    Task SaveErrorPacketAsync(string rawPacket, string reason, string sourceEndpoint, DateTime storedAt,
        CancellationToken token);

    Task<IReadOnlyList<TelemetryRow>> SearchAsync(SearchCriteria criteria, CancellationToken token);

    Task<IReadOnlyList<string>> GetTailNumbersAsync(CancellationToken token);
}
