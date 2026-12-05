/*
 * FILE          : 03_VerificationQueries.sql
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-08
 * DESCRIPTION   :
 *    Queries used during testing to check what the ground terminal stored.
 */

-- 1. Rows per aircraft in each parameter table (the two counts must match)
SELECT g.TailNumber,
       COUNT(*) AS GForceRows,
       (SELECT COUNT(*) FROM dbo.AttitudeParameters a WHERE a.TailNumber = g.TailNumber) AS AttitudeRows
FROM dbo.GForceParameters g
GROUP BY g.TailNumber
ORDER BY g.TailNumber;

-- 2. G-Force rows with no matching Attitude row (must return nothing)
SELECT g.*
FROM dbo.GForceParameters g
LEFT JOIN dbo.AttitudeParameters a ON a.RecordId = g.RecordId
WHERE a.RecordId IS NULL;

-- 3. Most recent rejected packets
SELECT TOP (50) ErrorId, StoredAt, SourceEndpoint, Reason, RawPacket
FROM dbo.ErrorPackets
ORDER BY ErrorId DESC;
