/*
 * FILE          : 01_CreateSchema.sql
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-08
 * DESCRIPTION   :
 *    Creates the FDMS tables, indexes and view. Safe to run more than once.
 *    Run this on the Azure SQL database before starting the ground terminal.
 */

IF OBJECT_ID('dbo.Aircraft', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Aircraft
    (
        TailNumber  NVARCHAR(10) NOT NULL,
        FirstSeenAt DATETIME2(3) NOT NULL,
        CONSTRAINT PK_Aircraft PRIMARY KEY (TailNumber)
    );
END
GO

-- G-Force parameters: one row per accepted packet
IF OBJECT_ID('dbo.GForceParameters', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.GForceParameters
    (
        GForceId        BIGINT IDENTITY(1,1) NOT NULL,
        RecordId        UNIQUEIDENTIFIER     NOT NULL,
        TailNumber      NVARCHAR(10)         NOT NULL,
        SequenceNumber  BIGINT               NOT NULL,
        PacketTimestamp DATETIME2(0)         NOT NULL,
        AccelX          FLOAT                NOT NULL,
        AccelY          FLOAT                NOT NULL,
        AccelZ          FLOAT                NOT NULL,
        Weight          FLOAT                NOT NULL,
        StoredAt        DATETIME2(3)         NOT NULL,
        CONSTRAINT PK_GForceParameters PRIMARY KEY (GForceId),
        CONSTRAINT UQ_GForce_RecordId UNIQUE (RecordId),
        CONSTRAINT FK_GForce_Aircraft FOREIGN KEY (TailNumber) REFERENCES dbo.Aircraft (TailNumber),
        CONSTRAINT CK_GForce_Seq CHECK (SequenceNumber BETWEEN 0 AND 4294967295)
    );

    CREATE INDEX IX_GForce_Tail_Time ON dbo.GForceParameters (TailNumber, PacketTimestamp);
END
GO

-- Attitude parameters: linked 1-to-1 with the G-Force row by RecordId
IF OBJECT_ID('dbo.AttitudeParameters', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AttitudeParameters
    (
        AttitudeId      BIGINT IDENTITY(1,1) NOT NULL,
        RecordId        UNIQUEIDENTIFIER     NOT NULL,
        TailNumber      NVARCHAR(10)         NOT NULL,
        SequenceNumber  BIGINT               NOT NULL,
        PacketTimestamp DATETIME2(0)         NOT NULL,
        Altitude        FLOAT                NOT NULL,
        Pitch           FLOAT                NOT NULL,
        Bank            FLOAT                NOT NULL,
        StoredAt        DATETIME2(3)         NOT NULL,
        CONSTRAINT PK_AttitudeParameters PRIMARY KEY (AttitudeId),
        CONSTRAINT FK_Attitude_GForce FOREIGN KEY (RecordId) REFERENCES dbo.GForceParameters (RecordId),
        CONSTRAINT FK_Attitude_Aircraft FOREIGN KEY (TailNumber) REFERENCES dbo.Aircraft (TailNumber),
        CONSTRAINT CK_Attitude_Seq CHECK (SequenceNumber BETWEEN 0 AND 4294967295)
    );

    CREATE INDEX IX_Attitude_Tail_Time ON dbo.AttitudeParameters (TailNumber, PacketTimestamp);
END
GO

-- Rejected packets, stored exactly as received
IF OBJECT_ID('dbo.ErrorPackets', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ErrorPackets
    (
        ErrorId        BIGINT IDENTITY(1,1) NOT NULL,
        RawPacket      NVARCHAR(MAX)        NOT NULL,
        Reason         NVARCHAR(200)        NOT NULL,
        SourceEndpoint NVARCHAR(64)         NOT NULL,
        StoredAt       DATETIME2(3)         NOT NULL,
        CONSTRAINT PK_ErrorPackets PRIMARY KEY (ErrorId)
    );

    CREATE INDEX IX_ErrorPackets_StoredAt ON dbo.ErrorPackets (StoredAt);
END
GO

-- Joined view of both parameter tables (used for manual checks)
CREATE OR ALTER VIEW dbo.vw_Telemetry
AS
SELECT g.TailNumber, g.SequenceNumber, g.PacketTimestamp,
       g.AccelX, g.AccelY, g.AccelZ, g.Weight,
       a.Altitude, a.Pitch, a.Bank, g.StoredAt
FROM dbo.GForceParameters g
JOIN dbo.AttitudeParameters a ON a.RecordId = g.RecordId;
GO
