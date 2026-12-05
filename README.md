# ✈️ Flight Data Management System (FDMS)

[![FDMS CI](https://github.com/Happytyagi1/Flight-Data-Management-System-Group-4/actions/workflows/ci.yml/badge.svg)](https://github.com/Happytyagi1/Flight-Data-Management-System-Group-4/actions/workflows/ci.yml)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![C#](https://img.shields.io/badge/language-C%23-239120)
![Tests](https://img.shields.io/badge/tests-67%20passing-brightgreen)

**SENG3020 Advanced Software Quality – Final Project, Group 4**

FDMS has two parts. The **Aircraft Transmitter** reads flight telemetry from a `.dat` file and sends it as checksummed packets over TCP. The **Ground Terminal** receives the packets, validates them, stores them in an Azure SQL database and shows them live in a WPF window. You can search the stored data and export it to a text file.

---

## 📐 Architecture

```mermaid
flowchart LR
    DAT[".dat telemetry file"] --> ATS["Aircraft Transmitter<br/>(console)"]
    ATS -- "TCP :5000<br/>TAIL|SEQ|BODY|CHECKSUM" --> GT["Ground Terminal<br/>(WPF)"]
    GT --> DB[("Azure SQL<br/>GForce / Attitude / ErrorPackets")]
    GT --> TXT["Exported .txt file"]
```

**Packet format** (one ASCII line, maximum 1024 characters):

```
C-FGAX|1|2025-07-08,19:34:03,-0.319754,-0.716176,1.797150,2154.670410,1643.844116,0.022278,0.033622|547
```

The checksum is `(Altitude + Pitch + Bank) / 3`, truncated to a whole number.

---

## 📁 Project Structure

```
├── src/
│   ├── FDMS.Common/               Shared models, checksum, line parser, packet serializer
│   ├── FDMS.AircraftTransmitter/  Console app that sends telemetry
│   ├── FDMS.GroundTerminal.Core/  Listener, packet processor, repositories, exporter
│   └── FDMS.GroundTerminal/       WPF user interface (MVVM)
├── tools/FDMS.PacketInjector/     Test tool that sends hand-made good and bad packets
├── tests/FDMS.Tests/              xUnit tests (unit and integration)
├── Database/                      SQL scripts (schema, app user, checks)
├── TestData/                      Provided .dat files, off-nominal files, packet sets
└── .github/                       CI workflow and templates
```

---

## ⚙️ Prerequisites

- Windows 10 or 11 (the Ground Terminal uses WPF)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- An Azure SQL database (optional: without one, the Ground Terminal uses an in-memory database)

---

## 🚀 Getting Started

**1. Clone**
```bash
git clone https://github.com/Happytyagi1/Flight-Data-Management-System-Group-4.git
cd Flight-Data-Management-System-Group-4
```

**2. Build**
```bash
dotnet build FDMS.sln
```

**3. Run the tests**
```bash
dotnet test FDMS.sln
```

**4. Start the Ground Terminal**
```bash
dotnet run --project src/FDMS.GroundTerminal
```

**5. Start one or more transmitters (each in a new terminal)**
```bash
dotnet run --project src/FDMS.AircraftTransmitter -- --file TestData/C-FGAX.dat
dotnet run --project src/FDMS.AircraftTransmitter -- --file TestData/C-GEFC.dat --interval 500
```

---

## 🖥️ Command Options

### Aircraft Transmitter

| Option | Default | Description |
|---|---|---|
| `--file <path>` | *(required)* | Telemetry `.dat` file to send |
| `--tail <tail>` | file name | Aircraft tail number |
| `--host <address>` | `127.0.0.1` | Ground Terminal address |
| `--port <n>` | `5000` | Ground Terminal port |
| `--interval <ms>` | `1000` | Time between packets |
| `--corrupt-every <N>` | `0` | Test option: sends a wrong checksum on every Nth packet |

**Exit codes:** `0` OK · `1` bad arguments · `2` file not found · `3` cannot reach the Ground Terminal

### Packet Injector (testing)

```bash
dotnet run --project tools/FDMS.PacketInjector -- --file TestData/Packets/OffNominalPackets.txt
dotnet run --project tools/FDMS.PacketInjector -- --oversize 2000
```

---

## 🗄️ Database Setup

1. Run the scripts in `Database/` in order: `01_CreateSchema.sql`, then `02_CreateAppUser.sql` (change the password first).
2. Set the connection string as an environment variable, so it is never committed:
   ```powershell
   setx FDMS_CONNECTION_STRING "Server=tcp:<server>.database.windows.net,1433;Database=FDMS;User ID=fdms_app;Password=<password>;Encrypt=True;"
   ```
3. Start the Ground Terminal. The event log shows `Using SQL Server database.`

Other settings are in `src/FDMS.GroundTerminal/appsettings.json` (`ListenPort`, `UseInMemoryDatabase`, `MaxLiveRows`).

---

## 🧪 Testing

| Area | Test IDs | What is checked |
|---|---|---|
| Checksum | CHK-01 … 03 | Truncation, negative values, overflow |
| Line parser | PAR-01 … 03 | Valid lines, file format quirks, bad lines |
| Packets | PKT-01 … 04 | Serialize, round trip, malformed, oversize |
| Transmitter | ATS-READ, ATS-OPT, ATS-CTL | File reading, options, sequence, corruption |
| Ground Terminal | GTP-01 … 05 | Accept, checksum reject, malformed reject, gaps |
| Search / Export | SRCH-01 … 03, EXP-01 | Filters, date validation, export format |
| Integration | IT-COM-01 | Transmitter to Ground Terminal over a real socket |

The test files are in `TestData/OffNominal` (empty, short, malformed and extreme-value files) and `TestData/Packets` (hand-made packet sets with their expected results). CI runs every test on each push and pull request to `main`.

---

## 👥 Team – Group 4

| Member | Responsibility |
|---|---|
| Happy Tyagi | Aircraft Transmitter, telemetry parser |
| Donald Attu | Packet protocol, checksum, listener, packet processor |
| Tri Phan | Database, repositories, packet injector |
| Nathanael Agnintedem Tsayem | WPF Ground Terminal, export, CI |
