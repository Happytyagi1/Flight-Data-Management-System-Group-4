# Flight Data Management System (FDMS)

[![FDMS CI](https://github.com/Happytyagi1/Flight-Data-Management-System-Group-4/actions/workflows/ci.yml/badge.svg)](https://github.com/Happytyagi1/Flight-Data-Management-System-Group-4/actions/workflows/ci.yml)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![C#](https://img.shields.io/badge/language-C%23-239120)

SENG3020 Advanced Software Quality, Final Project - Group 4

FDMS has two parts. The Aircraft Transmitter reads flight telemetry from a `.dat` file and sends it to the ground over TCP, one packet per second, each with a checksum. The Ground Terminal receives the packets, checks them, saves the good ones to an Azure SQL database and shows them live in a WPF window. You can also search the saved data and export it to a text file.

## Architecture

```mermaid
flowchart LR
    DAT[".dat telemetry file"] --> ATS["Aircraft Transmitter<br/>(console)"]
    ATS -- "TCP :5000<br/>TAIL|SEQ|BODY|CHECKSUM" --> GT["Ground Terminal<br/>(WPF)"]
    GT --> DB[("Azure SQL<br/>GForce / Attitude / ErrorPackets")]
    GT --> TXT["Exported .txt file"]
```

Each packet is one ASCII line of at most 1024 characters:

```
C-FGAX|1|2025-07-08,19:34:03,-0.319754,-0.716176,1.797150,2154.670410,1643.844116,0.022278,0.033622|547
```

The checksum is `(Altitude + Pitch + Bank) / 3` with the decimals cut off.

## Project Structure

```
src/
  FDMS.Common/               shared models, checksum, line parser, packet serializer
  FDMS.AircraftTransmitter/  console app that sends telemetry
  FDMS.GroundTerminal.Core/  listener, packet processor, repositories, exporter
  FDMS.GroundTerminal/       WPF user interface (MVVM)
tools/FDMS.PacketInjector/   test tool that sends our own good and bad packets
tests/FDMS.Tests/            xUnit unit and integration tests
Database/                    SQL scripts (schema, app user, checks)
TestData/                    provided .dat files, off-nominal files, packet sets
.github/                     CI workflow and templates
```

## Prerequisites

- Windows 10 or 11 (the Ground Terminal uses WPF)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- An Azure SQL database. This is optional: without one the Ground Terminal keeps the data in memory.

## Getting Started

Clone the repo:
```bash
git clone https://github.com/Happytyagi1/Flight-Data-Management-System-Group-4.git
cd Flight-Data-Management-System-Group-4
```

Build and run the tests:
```bash
dotnet build FDMS.sln
dotnet test FDMS.sln
```

Start the Ground Terminal:
```bash
dotnet run --project src/FDMS.GroundTerminal
```

Then start one or more transmitters, each in its own terminal:
```bash
dotnet run --project src/FDMS.AircraftTransmitter -- --file TestData/C-FGAX.dat
dotnet run --project src/FDMS.AircraftTransmitter -- --file TestData/C-GEFC.dat --interval 500
```

## Command Options

### Aircraft Transmitter

| Option | Default | Description |
|---|---|---|
| `--file <path>` | (required) | telemetry `.dat` file to send |
| `--tail <tail>` | file name | aircraft tail number |
| `--host <address>` | `127.0.0.1` | Ground Terminal address |
| `--port <n>` | `5000` | Ground Terminal port |
| `--interval <ms>` | `1000` | time between packets |
| `--corrupt-every <N>` | `0` | for testing: send a wrong checksum on every Nth packet |

Exit codes:
- `0` - all packets sent
- `1` - bad arguments
- `2` - file not found
- `3` - cannot reach the Ground Terminal

### Packet Injector (testing only)

```bash
dotnet run --project tools/FDMS.PacketInjector -- --file TestData/Packets/OffNominalPackets.txt
dotnet run --project tools/FDMS.PacketInjector -- --oversize 2000
```

## Database Setup

1. Run `Database/01_CreateSchema.sql`, then `Database/02_CreateAppUser.sql`. Change the password in the second script before you run it.
2. Put the connection string in an environment variable so it never ends up in the repo:
   ```powershell
   setx FDMS_CONNECTION_STRING "Server=tcp:<server>.database.windows.net,1433;Database=FDMS;User ID=fdms_app;Password=<password>;Encrypt=True;"
   ```
3. Start the Ground Terminal. The event log should say `Using SQL Server database.`

The other settings (`ListenPort`, `UseInMemoryDatabase`, `MaxLiveRows`) are in `src/FDMS.GroundTerminal/appsettings.json`.

## Testing

| Area | Test IDs | What we check |
|---|---|---|
| Checksum | CHK-01 to 03 | truncation, negative values, overflow |
| Line parser | PAR-01 to 03 | valid lines, quirks in the data files, bad lines |
| Packets | PKT-01 to 04 | serialize, round trip, malformed, oversize |
| Transmitter | ATS-READ, ATS-OPT, ATS-CTL | file reading, options, sequence numbers, corrupt checksums |
| Ground Terminal | GTP-01 to 05 | accepted, wrong checksum, malformed, missing packets |
| Search / Export | SRCH-01 to 03, EXP-01 | filters, date checks, export format |
| Integration | IT-COM-01 | transmitter to Ground Terminal over a real socket |

`TestData/OffNominal` has our empty, short, malformed and extreme-value files. `TestData/Packets` has hand-written packet sets, with the expected result written above each packet. GitHub Actions runs all the tests on every push and pull request to `main`.

## Team - Group 4

| Member | Responsibility |
|---|---|
| Happy | Aircraft Transmitter, telemetry parser, database, repositories, packet injector |
| Donald Attu | packet protocol, checksum, listener, packet processor |
| Nathanael Agnintedem Tsayem | WPF Ground Terminal, export, CI |
