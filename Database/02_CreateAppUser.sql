/*
 * FILE          : 02_CreateAppUser.sql
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Tri Phan
 * FIRST VERSION : 2026-11-08
 * DESCRIPTION   :
 *    Creates a contained database user for the ground terminal with only
 *    SELECT and INSERT rights (no UPDATE, DELETE or DDL).
 *    Replace the password before running. Never commit the real password.
 */

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'fdms_app')
BEGIN
    CREATE USER fdms_app WITH PASSWORD = '<CHANGE-ME-Strong-Password-1!>';
END
GO

GRANT SELECT, INSERT ON SCHEMA::dbo TO fdms_app;
GO
