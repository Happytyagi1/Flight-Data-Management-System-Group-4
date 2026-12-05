/*
 * FILE          : AppSettings.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Nathanael Agnintedem Tsayem
 * FIRST VERSION : 2026-11-13
 * DESCRIPTION   :
 *    Ground terminal settings read from appsettings.json. The connection
 *    string can also come from the FDMS_CONNECTION_STRING environment
 *    variable so the password is never stored in the repository.
 */

using System.IO;
using System.Text.Json;

namespace FDMS.GroundTerminal;

//
// CLASS       : AppSettings
// DESCRIPTION : Settings for the ground terminal.
//
public sealed class AppSettings
{
    public const string FileName = "appsettings.json";
    public const string ConnectionStringVariable = "FDMS_CONNECTION_STRING";

    public int ListenPort { get; set; } = 5000;
    public string ConnectionString { get; set; } = string.Empty;
    public bool UseInMemoryDatabase { get; set; }
    public int MaxLiveRows { get; set; } = 500;

    //
    // METHOD      : Load
    // DESCRIPTION : Reads the settings file next to the program (defaults if missing)
    //               and applies the environment variable override.
    // PARAMETERS  : none
    // RETURNS     : AppSettings : the settings
    //
    public static AppSettings Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, FileName);
        AppSettings settings = new();

        if (File.Exists(path))
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), options) ?? settings;
        }

        string? fromEnvironment = Environment.GetEnvironmentVariable(ConnectionStringVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            settings.ConnectionString = fromEnvironment;
        }

        return settings;
    }
}
