/*
 * FILE          : SqlTelemetryRepository.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-10
 * DESCRIPTION   :
 *    Microsoft SQL Server (Azure SQL) repository. Every value is passed as a
 *    SqlParameter (no string concatenation) and each packet is written to the
 *    G-Force and Attitude tables in one transaction.
 */

using System.Data;
using FDMS.Common;
using Microsoft.Data.SqlClient;

namespace FDMS.GroundTerminal.Core;

//
// CLASS       : SqlTelemetryRepository
// DESCRIPTION : Stores and searches telemetry in the FDMS database.
//
public sealed class SqlTelemetryRepository : ITelemetryRepository
{
    private const int TailLength = 10;
    private const int ReasonLength = 200;
    private const int EndpointLength = 64;

    private const string InsertTelemetrySql = @"
IF NOT EXISTS (SELECT 1 FROM dbo.Aircraft WITH (UPDLOCK, HOLDLOCK) WHERE TailNumber = @tail)
    INSERT INTO dbo.Aircraft (TailNumber, FirstSeenAt) VALUES (@tail, @storedAt);

INSERT INTO dbo.GForceParameters
    (RecordId, TailNumber, SequenceNumber, PacketTimestamp, AccelX, AccelY, AccelZ, Weight, StoredAt)
VALUES (@recordId, @tail, @sequence, @timestamp, @accelX, @accelY, @accelZ, @weight, @storedAt);

INSERT INTO dbo.AttitudeParameters
    (RecordId, TailNumber, SequenceNumber, PacketTimestamp, Altitude, Pitch, Bank, StoredAt)
VALUES (@recordId, @tail, @sequence, @timestamp, @altitude, @pitch, @bank, @storedAt);";

    private const string InsertErrorSql = @"
INSERT INTO dbo.ErrorPackets (RawPacket, Reason, SourceEndpoint, StoredAt)
VALUES (@raw, @reason, @source, @storedAt);";

    private const string SearchSql = @"
SELECT TOP (@max) g.TailNumber, g.SequenceNumber, g.PacketTimestamp, g.AccelX, g.AccelY, g.AccelZ, g.Weight,
       a.Altitude, a.Pitch, a.Bank, g.StoredAt
FROM dbo.GForceParameters g
JOIN dbo.AttitudeParameters a ON a.RecordId = g.RecordId
WHERE (@tail IS NULL OR g.TailNumber = @tail)
  AND (@from IS NULL OR g.PacketTimestamp >= @from)
  AND (@to IS NULL OR g.PacketTimestamp <= @to)
ORDER BY g.TailNumber, g.GForceId;";

    private const string TailNumbersSql = "SELECT TailNumber FROM dbo.Aircraft ORDER BY TailNumber;";

    private readonly string connectionString;

    public SqlTelemetryRepository(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public async Task SaveTelemetryAsync(TelemetryPacket packet, DateTime storedAt, CancellationToken token)
    {
        TelemetryRecord r = packet.Record;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(token);

        await using var command = new SqlCommand(InsertTelemetrySql, connection, transaction);
        AddParameter(command, "@recordId", SqlDbType.UniqueIdentifier, Guid.NewGuid());
        AddParameter(command, "@tail", SqlDbType.NVarChar, packet.TailNumber, TailLength);
        AddParameter(command, "@sequence", SqlDbType.BigInt, (long)packet.SequenceNumber);
        AddParameter(command, "@timestamp", SqlDbType.DateTime2, r.Timestamp);
        AddParameter(command, "@accelX", SqlDbType.Float, r.AccelX);
        AddParameter(command, "@accelY", SqlDbType.Float, r.AccelY);
        AddParameter(command, "@accelZ", SqlDbType.Float, r.AccelZ);
        AddParameter(command, "@weight", SqlDbType.Float, r.Weight);
        AddParameter(command, "@altitude", SqlDbType.Float, r.Altitude);
        AddParameter(command, "@pitch", SqlDbType.Float, r.Pitch);
        AddParameter(command, "@bank", SqlDbType.Float, r.Bank);
        AddParameter(command, "@storedAt", SqlDbType.DateTime2, storedAt);

        await command.ExecuteNonQueryAsync(token);
        await transaction.CommitAsync(token);
    }

    public async Task SaveErrorPacketAsync(string rawPacket, string reason, string sourceEndpoint, DateTime storedAt,
        CancellationToken token)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);

        await using var command = new SqlCommand(InsertErrorSql, connection);
        AddParameter(command, "@raw", SqlDbType.NVarChar, rawPacket, -1);
        AddParameter(command, "@reason", SqlDbType.NVarChar, Truncate(reason, ReasonLength), ReasonLength);
        AddParameter(command, "@source", SqlDbType.NVarChar, Truncate(sourceEndpoint, EndpointLength), EndpointLength);
        AddParameter(command, "@storedAt", SqlDbType.DateTime2, storedAt);

        await command.ExecuteNonQueryAsync(token);
    }

    public async Task<IReadOnlyList<TelemetryRow>> SearchAsync(SearchCriteria criteria, CancellationToken token)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);

        await using var command = new SqlCommand(SearchSql, connection);
        AddParameter(command, "@max", SqlDbType.Int, criteria.MaxResults);
        AddParameter(command, "@tail", SqlDbType.NVarChar, criteria.TailNumber, TailLength);
        AddParameter(command, "@from", SqlDbType.DateTime2, criteria.From);
        AddParameter(command, "@to", SqlDbType.DateTime2, criteria.To);

        var rows = new List<TelemetryRow>();
        await using SqlDataReader reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token))
        {
            rows.Add(new TelemetryRow(reader.GetString(0), reader.GetInt64(1), reader.GetDateTime(2),
                reader.GetDouble(3), reader.GetDouble(4), reader.GetDouble(5), reader.GetDouble(6),
                reader.GetDouble(7), reader.GetDouble(8), reader.GetDouble(9), reader.GetDateTime(10)));
        }
        return rows;
    }

    public async Task<IReadOnlyList<string>> GetTailNumbersAsync(CancellationToken token)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);

        await using var command = new SqlCommand(TailNumbersSql, connection);
        var tails = new List<string>();
        await using SqlDataReader reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token))
        {
            tails.Add(reader.GetString(0));
        }
        return tails;
    }

    //
    // METHOD      : AddParameter
    // DESCRIPTION : Adds a typed parameter; null becomes DBNull.
    // PARAMETERS  : SqlCommand command : the command
    //               string name        : parameter name
    //               SqlDbType type     : SQL type
    //               object? value      : the value
    //               int size           : size for text types (0 = default)
    // RETURNS     : void
    //
    private static void AddParameter(SqlCommand command, string name, SqlDbType type, object? value, int size = 0)
    {
        SqlParameter parameter = size == 0 ? command.Parameters.Add(name, type) : command.Parameters.Add(name, type, size);
        parameter.Value = value ?? DBNull.Value;
    }

    private static string Truncate(string text, int length)
    {
        return text.Length <= length ? text : text[..length];
    }
}
