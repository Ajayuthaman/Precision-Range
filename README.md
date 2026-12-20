# Precision Range

A small 3D target-shooting simulation built in Unity 6. One shooter fires at a circle target with five scoring
rings, within a 60-second, 10-shot session. Every shot is recorded with its timing, mouse position, trajectory and
impact, then reviewed through a results screen, a numbered impact plot, a replay with several camera views and an
exportable report. Results are saved to MySQL, and the session can be controlled remotely over UDP.

- Unity **6000.3.26f1** (Unity 6.3 LTS), Universal Render Pipeline, Windows
- Mono scripting backend, .NET Standard 2.1
- Input System package (mouse and keyboard)

- **Walkthrough video:** [Google Drive](https://drive.google.com/file/d/1RcNiRAJLi2x270WBPZ55pyv5biur8l4W/view?usp=sharing)
- **Windows build:** [Google Drive](https://drive.google.com/file/d/1dBFUBpotLLbreMj3yn_PvDUCzacjjX5v/view?usp=sharing)
  (unzip and run `Precision Range.exe`)

---

## Contents

1. [Quick start](#quick-start)
2. [Setup](#setup)
3. [Running a session](#running-a-session)
4. [Results, analysis and replay](#results-analysis-and-replay)
5. [MySQL results](#mysql-results)
6. [UDP listener](#udp-listener)
7. [Reports](#reports)
8. [How the parts work together](#how-the-parts-work-together)
9. [Project layout](#project-layout)
10. [Data files](#data-files)
11. [Tests](#tests)
12. [Building](#building)
13. [Troubleshooting](#troubleshooting)

---

## Quick start

1. Open the project folder in Unity Hub with Unity **6000.3.26f1**.
2. Open `Assets/PrecisionRange/Scenes/Range.unity` and press **Play**.
3. Click **START**, aim with the mouse and **left-click** to fire.

The simulation runs without a database or UDP sender. MySQL and UDP are optional extras covered below.

---

## Setup

### Requirements

| Tool | Version | Needed for |
|---|---|---|
| Unity | 6000.3.26f1 | Opening and building the project |
| Git | any | Unity downloads the NuGetForUnity package from GitHub when the project opens |
| MySQL Community Server | 8.0 or later (tested on 8.4 LTS) | Saving results (optional) |
| Windows PowerShell | 5.1 (included with Windows) | Sending UDP test messages (optional) |

### Third-party libraries

The MySQL driver is installed through **NuGetForUnity** and its DLLs are committed under `Assets/Packages`, so no
extra install step is needed after cloning:

| Package | Version | Purpose |
|---|---|---|
| MySqlConnector | 3.0.0 | MySQL client |
| Microsoft.Extensions.Logging.Abstractions, DependencyInjection.Abstractions, System.Diagnostics.DiagnosticSource, System.Runtime.CompilerServices.Unsafe | see `Assets/packages.config` | Dependencies of MySqlConnector |
| NuGetForUnity | 4.5.0 | Editor tool that manages the packages above (`Packages/manifest.json`) |

All are MIT licensed; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). To reinstall them, use
**NuGet > Manage NuGet Packages** in the Unity menu bar. `Assets/PrecisionRange/link.xml` keeps the driver from
being stripped in builds.

---

## Running a session

### Controls

| Input | Action |
|---|---|
| Mouse | Aim |
| Left click | Fire |
| Hold right click | Raise the rifle and look through the scope |
| Hold Shift | Hold breath: steadies the aim for up to 3.5 s; the breath bar in the scope view shows what is left, and running out makes the aim shakier while you recover |
| START | Begins a session, from the start menu shown before each session |
| PAUSE / RESTART / END | Control bar at the bottom, shown while a session is running |
| Esc | Pause or resume |
| RESUME / RESTART / END | Pause card, shown while paused |
| LAST RESULTS / HISTORY | Start menu buttons for the latest results and earlier sessions |
| INSTRUCTIONS / QUIT | Start menu buttons for the rules and controls, and to close the game |
| F2 | Show or hide the network panel |
| Alt + Enter | Toggle fullscreen |

### Session flow

| Control | Effect |
|---|---|
| **Start** | Begins a new session. The 60-second clock starts and shots are recorded. |
| **Pause** | Stops the clock. Shots fired while paused are ignored. |
| **Resume** | Continues the paused session with its shots and score intact. |
| **Restart** | Asks for confirmation, then discards the current session and returns to the start. |
| **End** | Finishes the session and keeps its results. |

A session ends when the shooter ends it, when the 60 seconds run out, or when the 10th shot is fired.

The screen only offers what applies at each moment:

- **Before a session** a start menu shows the shooter and the rules, with **START**, **LAST RESULTS** (after a
  session), **HISTORY** (once a session is saved), **INSTRUCTIONS** and **QUIT**. INSTRUCTIONS explains the rules,
  controls and review screens; BACK or Esc returns to the menu. The rifle is carried lowered and can't be aimed or
  scoped until the session starts.
- **While running** the control bar offers PAUSE, RESTART and END.
- **While paused** the range is dimmed and a pause card shows the time left, shots and score, with RESUME, RESTART
  and END. The rifle is held still and the scope is lowered.
- **When the session ends** a completion card shows why it ended and the score, with a progress bar and the save
  status, while the last bullet lands and the session is saved (about 1.5 s). The results then open; click or press
  Space to open them straight away.

During a session the dashboard shows time remaining, shots fired out of 10, score, the last shot and the session
status (RUNNING, PAUSED, COMPLETE). On the start menu these are hidden, since the menu shows the rules instead.
Shots are only recorded while a session is running: not before **Start**, while paused, after the end or after
the 10th shot.

### Target and scoring

The target is a 1 m circle with five rings, each 10 cm wide:

| Ring | Distance from centre | Points |
|---|---|---|
| 1 (centre) | 0 - 10 cm | 10 |
| 2 | 10 - 20 cm | 8 |
| 3 | 20 - 30 cm | 6 |
| 4 | 30 - 40 cm | 4 |
| 5 | 40 - 50 cm | 2 |
| Outside | over 50 cm | 0 (miss) |

- A shot exactly on a ring line scores the inner (higher) ring.
- A shot outside the rings is a miss and scores 0. A shot that lands on the backing board stops there; a shot that
  passes beside the board continues to the backstop, a side wall or the floor.
- The rings, points, time limit and shot limit are set in `Assets/PrecisionRange/Settings/RangeConfiguration.asset`.
- Breathing sway is set there too, under **Aim Sway**: about 6 cm of drift from the hip and 3 cm through the scope at
  10 m, about 0.6 cm while holding breath. A breath can be held for 3.5 s; running out makes the aim shakier for
  3.5 s while the shooter recovers.

---

## Results, analysis and replay

### Results screen

Opens after each session, or later from **LAST RESULTS** / **HISTORY** on the start menu. It shows:

- Total score, shots, hits and misses, and hit percentage.
- A **score check** (`10 + 8 + 0 + ... = 18`), so the total can be verified against the individual shots.
- A **target plot** with every impact numbered by shot order.
- A **shot table**: time, ring, result, points, impact position and distance from the centre.
- **Statistics**: average per shot, mean point of impact, extreme spread, mean radius, best shot, shot interval and
  shots per ring.
- **Flight paths** of every shot from the side and from above, measured from the target centre, with the board and its rings drawn at the target distance. Misses that pass the board continue to the back wall. Hits are orange and misses grey, each numbered in firing order; the caption gives the average rise above the line of fire.
- The local save and database status.

**HISTORY** lists every saved session, newest first. Selecting one opens its results, from where it can be
replayed or exported.

### Replay

Click **REPLAY** on the results screen. The replay fires every shot again from the recorded data, in the original
order and at the recorded times, along the recorded path, and marks each impact when the bullet arrives. It only
reads the saved session, so it can be played any number of times without changing the results.

| Input | Action |
|---|---|
| PLAY / PAUSE, Space | Play or pause |
| RESTART, R | Back to the start |
| Speed buttons | 0.5x, 1x, 2x, 4x |
| Left / Right arrows, shot marks on the timeline | Jump to the previous / next / chosen shot |
| Click or drag the timeline | Scrub through the session |
| View buttons, keys 1 - 5 | Shooter, Side, Target, Free, Bullet |
| EXIT REPLAY | Back to the results screen |

Camera views:

- **Shooter** - the shooter's own view, including the scope for shots fired through it, with a short tracer.
- **Side** - over the shooter's shoulder, showing the full recorded paths.
- **Target** - close-up of the target face with the numbered impacts.
- **Free** - fly anywhere: hold right mouse to look, WASD to move, Q/E down and up, scroll to move forward or
  back, Shift for speed, F to reset.
- **Bullet** - follows each bullet from the muzzle to its impact. In this view the next shot waits until the camera
  has returned, so quick shots are not cut short; the other views keep the recorded timing.

The elapsed session time and each shot's time are shown in the replay bar, and the timeline marks show when every
shot was fired.

### How the drawn path relates to the stored data

Each shot stores 24 trajectory points (position and time since firing), sampled from the ballistic simulation
described below. The replay and the side views draw exactly these points, joined by straight segments, and move the
bullet along them using the stored times (slowed down so the flight is visible). The impact marker is placed at the
stored impact position.

Shots are simulated along the line of sight, which runs a few centimetres from the barrel. In the Side, Free and
Bullet views the drawing starts at the rifle's muzzle and joins the recorded path 2.5 m down-range, so the path is
seen leaving the barrel. This changes only the drawing; the stored trajectory, impact and score are untouched.

---

## MySQL results

Only results are sent to MySQL: the shooter, session details, totals, and each shot's order, timing, hit or miss
and points. Trajectories, aim positions, replay data and analysis stay in the local session file.

### 1. Install MySQL

Install **MySQL Community Server 8.4 LTS** (free) from <https://dev.mysql.com/downloads/mysql/>. During setup choose
*Development Computer*, keep port **3306** and set a root password.

### 2. Create the database and the game's account

Open PowerShell, go to the project folder (the one with this README), and start the MySQL client with the root
password chosen during setup:

```powershell
cd "C:\path\to\PrecisionRange"
& "C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe" -u root -p
```

The prompt changes to `mysql>`. Type these lines one at a time, pressing Enter after each, and replace
`your-password` with a password of your own for the game's account. If you are reading this file as plain
text, leave out the ```` ```sql ```` and ```` ``` ```` lines around the commands.

```sql
SOURCE Database/schema.sql
CREATE USER 'precision_range'@'localhost' IDENTIFIED BY 'your-password';
GRANT SELECT, INSERT, UPDATE, DELETE ON precision_range.* TO 'precision_range'@'localhost';
exit
```

If `SOURCE` says it failed to open the file, the client was started from another folder: type `exit`, `cd` to the
project folder and start it again. If the account already exists, `CREATE USER` reports an error that can be
ignored. The same account statements are in `Database/create_user.sql`. `schema.sql` can be run again safely; it never drops
data.

### 3. Point the game at the database

Run the game once. It creates `database.json` in the data folder (see [Data files](#data-files)) with the database
switched off. Open that file in a text editor (this is a file, not something to type at the `mysql>` prompt), change
it to the following with the password from step 2, and save it:

```json
{
    "Enabled": true,
    "Host": "localhost",
    "Port": 3306,
    "Database": "precision_range",
    "User": "precision_range",
    "Password": "your-password",
    "SslMode": "Preferred",
    "AllowPublicKeyRetrieval": true,
    "ConnectTimeoutSeconds": 5
}
```

Instead of putting the password in the file, it can be set in the `PRECISIONRANGE_DB_PASSWORD` environment
variable, which takes priority. `database.json` is outside the project and never part of a build, so no credentials
are stored in the repository. `Database/database.example.json` is a template.

### Behaviour

- Each completed session is saved locally first, then uploaded on a background thread, so the game never waits for
  the database.
- The results screen shows the outcome: *Database: saving...*, *saved*, or *not saved* with a short reason (server
  not reachable, login refused, database or tables missing).
- If a save fails, the session stays in memory and in its local file, and is put on a retry list
  (`database-pending.txt`). It is uploaded again automatically when another upload succeeds and the next time the
  game starts.
- Uploads are idempotent: the session id is the primary key and all rows are written in one transaction, so a retry
  replaces the session instead of duplicating it.

### Schema

| Table | Contents |
|---|---|
| `shooters` | Placeholder shooter id and name |
| `sessions` | One row per session: shooter, scenario, target distance, start and end time (UTC), active duration, end reason, time limit, shot limit, shot count, hit count, total score |
| `session_shots` | One row per shot: shot number, shot id, elapsed time, time fired (UTC), hit or miss, ring, points |
| `session_summary` (view) | One readable line per session |

Useful queries are in `Database/queries.sql`, for example:

```powershell
& "C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe" -u root -p -e "SELECT * FROM precision_range.session_summary;"
```

---

## UDP listener

The UDP listener lets another program control the session and send messages to the shooter, for example an
instructor station starting and pausing a trainee's session, or a scoreboard checking the score.

### Ports and configuration

By default the game listens on **127.0.0.1**, ports **5005, 5006 and 5007**. Settings are in `network.json` in the
data folder, created on first run:

```json
{
    "Enabled": true,
    "BindAddress": "127.0.0.1",
    "Ports": [5005, 5006, 5007],
    "SendReplies": true
}
```

- `BindAddress` `127.0.0.1` accepts messages from this computer only; `0.0.0.0` accepts them from the network
  (Windows may ask for firewall permission). The protocol has no authentication, so anyone who can reach the port
  can start or end sessions: only use `0.0.0.0` on a trusted network.
- Up to 8 ports, each between 1024 and 65535, no duplicates. Invalid settings switch the listener off with a warning.
- Changes take effect the next time the game starts.

### Message format

Plain UTF-8 text, one command per packet (at most 512 bytes):

| Message | What the game does |
|---|---|
| `PR1;START` | Starts a session (closes the results screen if open) |
| `PR1;PAUSE` | Pauses the running session |
| `PR1;RESUME` | Resumes the paused session |
| `PR1;END` | Ends the session and keeps its results |
| `PR1;PING` | Replies with the current state, shots, score and time remaining |
| `PR1;NOTE;text` | Shows the text on the dashboard (up to 200 characters) |

The prefix and command are not case-sensitive. Session commands behave exactly like the dashboard buttons and are
refused with a reason when they don't apply, for example `PAUSE` with no running session, or any session command
while a replay is open. Restart is not available remotely because it needs the shooter's confirmation.

With `SendReplies` on, every message is answered from the port it arrived on:

```
PR1;OK;PING;state=Running;shots=3/10;score=24;remaining=41.2
PR1;ERROR;PAUSE;no running session to pause
PR1;ERROR;unknown command 'FIRE'
```

### Malformed messages and errors

- Messages without the `PR1;` prefix, with an unknown command, extra text after a command, a missing or overlong
  note, more than 512 bytes, or invalid UTF-8 are rejected, counted and answered with `PR1;ERROR;<reason>`.
- Note text is cleaned of control characters and cannot change the interface's formatting.
- A receive error on a port is logged and the port keeps listening.
- A port already in use by another program is reported in the Console and the network panel; the other ports still
  open.
- At most 1000 messages wait to be processed; any more are dropped and counted, so a flood cannot use up memory.

### Threads, start and stop

- Each port has its own background thread, which blocks waiting for packets. Waiting never happens on Unity's main
  thread.
- Receive threads only copy packets into a thread-safe queue. Each frame the main thread takes up to 64 messages
  from the queue, parses them and applies them; nothing on the receive threads touches Unity objects.
- The listener starts with the game and stops when the game closes or Play mode ends: the sockets are closed, which
  wakes the threads, and the ports are released.

### Network panel

Press **F2** in the game to see each port's status and message count, totals for handled, rejected, malformed and
dropped messages, the latest messages, and the current frame time.

### Demonstration

With the game running, open a command prompt or PowerShell in the project folder:

```powershell
# One message
powershell -ExecutionPolicy Bypass -File .\Tools\Send-UdpMessage.ps1 "PR1;PING"
powershell -ExecutionPolicy Bypass -File .\Tools\Send-UdpMessage.ps1 "PR1;NOTE;wind picking up" -Port 5007

# Type commands yourself: start, pause, resume, end, ping, note <text>, port <number>, quit
powershell -ExecutionPolicy Bypass -File .\Tools\Send-UdpMessage.ps1 -Interactive

# Scripted session across all three ports: ping, start, note, pause, resume, two malformed messages, end
powershell -ExecutionPolicy Bypass -File .\Tools\Send-UdpMessage.ps1 -Demo

# 3000 messages as fast as possible, to show the game keeps running (watch the network panel)
powershell -ExecutionPolicy Bypass -File .\Tools\Send-UdpMessage.ps1 -Flood 3000
```

The script prints each reply. During the flood the session timer keeps counting and the frame time in the network
panel stays steady.

---

## Reports

Click **EXPORT REPORT** on the results screen. Two files are written to the `Reports` folder in the data folder, and
the HTML report opens in the default browser:

- **HTML** - a single page laid out for A4. Use the *Print or save as PDF* button. A full 10-shot session fits on
  one page.
- **CSV** - the same data for editing in Excel, LibreOffice or Google Sheets. Numbers use a dot as the decimal
  separator and carry no units, so they can be summed or charted.

Each report contains:

- Shooter, session id, scenario and target (diameter, rings, distance).
- Start and end time, active duration and completion status.
- Total score, shots, hits and misses, and the score check.
- Every shot: order, elapsed time, time fired, mouse position, scoped or not, impact position in cm, distance from
  centre, ring, result, points and running total.
- The analysis statistics and the target zones with the number of shots in each.
- The HTML version adds a numbered target plot.

Reports are built from the same session data, analysis and wording as the results screen, so they always agree with
it. Trajectories and replay data are not included. Any earlier session can be exported from **HISTORY**.

A sample report is in [`Docs/SampleReport`](Docs/SampleReport).

---

## How the parts work together

```
Mouse + keyboard ──► RangeSessionController ──► ShotResolver (ballistics + scoring)
                              │                          │
                              ▼                          ▼
                       SessionRecorder ◄──────── ShotOutcome
                              │
                              ▼  completed
                       SessionSnapshot (immutable)
        ┌──────────────┬──────┴───────┬──────────────┬──────────────┐
        ▼              ▼              ▼              ▼              ▼
 Local JSON file   Results +      Replay        MySQL upload     Reports
 (history)         analysis                     (results only)   (CSV / HTML)

UDP ports ──► receive threads ──► queue ──► RemoteControl (main thread) ──► session controls
```

**Session flow and controls.** `SessionStateMachine` defines the allowed transitions (Idle, Running, Paused,
Completed) and `SessionClock` only advances while running. `SessionRecorder` owns the current session, enforces the
time and shot limits and produces an immutable `SessionSnapshot` when the session ends. Everything after a session
(results, replay, database, reports) reads only that snapshot. `RangeSessionController` connects the dashboard
buttons, input and scene objects to the recorder.

**Mouse input and shot recording.** The mouse position is turned into a ray from the camera. Breathing sway moves
this aim ray slightly (holding Shift steadies it), and the crosshair is drawn where the shot will actually go. On a
click the aim point on the target is resolved into a complete shot at that moment: the projectile animation is only
presentation, so pausing or the session ending never leaves a shot half-recorded. Each `ShotRecord` stores the
session and shot ids, order, elapsed time and UTC time, mouse position (pixels and normalised), whether the scope
was up, the 24-point trajectory, the impact position and the points. The recorder rejects shots before the start,
while paused, after the end and after the 10th shot.

**Circle target hit detection and scoring.** The target is a plane facing the shooter. The simulated bullet is
stepped every 0.5 ms (330 m/s, gravity and air drag) until it crosses that plane; the crossing point is converted to
target coordinates and its distance from the centre is looked up in `ScoringRules`. The sight is zeroed at the target
distance, so a steady aim at the centre hits the centre. A shot outside the board continues to the backstop, walls
or floor (`RangeEnclosure`) but is still scored where it crossed the target face.

**Trajectory storage and replay.** Every shot keeps its trajectory as 24 time-stamped points. Sessions are saved as
JSON (`SessionFileMapper`), written atomically and validated again when loaded, so a damaged or edited file is
skipped instead of breaking the history. `ReplayTimeline` re-fires the shots at their recorded times on a virtual
clock with play, pause, seek and speed control; `ReplayController` drives the cameras, rifle, paths and impact
markers from it.

**Shot analysis.** `ShotAnalyzer` computes the totals, hit ratio, mean point of impact, extreme spread, mean radius,
average distance from centre, best shot, average shot interval and shots per ring from the snapshot. The results
screen and the reports both use it and the same text formatting (`AnalysisText`), so they show identical numbers.

**MySQL integration.** `SessionResult` maps a snapshot to table rows. `ResultUploadService` uploads them on one
background thread and reports progress back to the main thread. `MySqlResultRepository` writes each session in a
single transaction with `INSERT ... ON DUPLICATE KEY UPDATE`. `DatabaseSync` keeps the retry list and shows the
status on the results screen. Settings come from `database.json` or the environment, never from the project.

**UDP listener and threading.** `UdpListenerService` runs one `UdpPortReceiver` thread per configured port; the
threads copy packets into a capped `ConcurrentQueue`. `RemoteControl` drains the queue on the main thread, parses each
message with `RemoteMessageParser` and applies it through the same methods as the dashboard buttons.

**Report generation.** `SessionReport` gathers everything a report shows from the snapshot and its analysis.
`CsvReportWriter` and `HtmlReportWriter` render it, and `ReportExporter` writes both files.

---

## Project layout

```
Assets/PrecisionRange/
  Scenes/Range.unity            The playable scene
  Settings/                     RangeConfiguration (shooter, limits, rings, ballistics), render settings
  Scripts/
    Domain/                     Plain C# rules with no Unity dependency (own assembly)
      Geometry/                 Vectors and the target plane
      Scoring/                  Rings and scoring rules
      Ballistics/               Projectile simulation
      Shots/                    Shot records, resolver, range surroundings
      Session/                  State machine, clock, recorder, snapshot
      Analysis/                 Shot statistics and trajectory profile
      Replay/                   Replay timeline
    Runtime/                    Unity side
      App/                      Composition root and controllers (session, review, replay, database, remote control)
      Shooting/                 Camera, rifle, aim sway, trajectories, impact markers, sounds, replay cameras
      Targets/                  Target rendering
      Persistence/              Local JSON history; Database/ for MySQL
      Networking/               UDP listener and message parser
      Reporting/                Report model, CSV and HTML writers
      Presentation/             Interface views
  Tests/EditMode/               Unit tests for Domain and Runtime
  UI/                           Interface prefabs and sprites
  link.xml                      Keeps the MySQL driver in builds
Assets/Packages/                MySqlConnector and dependencies (NuGetForUnity)
Database/                       schema.sql, create_user.sql, queries.sql, database.example.json
Tools/Send-UdpMessage.ps1       UDP test sender
Docs/SampleReport/              Example exported report
```

---

## Data files

Everything the game writes goes to the player data folder:

```
%USERPROFILE%\AppData\LocalLow\Ajay\Precision Range\
```

The same folder is used by the Editor and the build.

| Path | Contents |
|---|---|
| `Sessions\*.json` | One file per completed session, including trajectories (used by history and replay) |
| `Reports\*.html`, `Reports\*.csv` | Exported reports |
| `database.json` | MySQL settings (created on first run, database off) |
| `database-pending.txt` | Sessions waiting to be uploaded |
| `network.json` | UDP listener settings (created on first run) |

**HISTORY > Open Folder** opens the `Sessions` folder.

---

## Tests

Open **Window > General > Test Runner** and click **Run All** on each tab.

- **EditMode** covers the session state machine and clock, recording rules and limits, scoring and ring
  boundaries, ballistics and zeroing, snapshots and analysis, replay timing, the session file format, the database
  mapping, upload service and settings, the UDP parser and listener (using real sockets on the local machine), and
  report generation.
- **PlayMode** loads the real scene and checks that everything is connected, that the session controls follow the
  session flow, that UDP commands are answered and reach the session through the main thread, and that leaving
  the scene releases the UDP ports. Close any running copy of the game first, as it would hold the ports. These
  tests never complete a session, so nothing is added to the history or the database.

---

## Building

1. **File > Build Profiles**, select **Windows**, and check that `Scenes/Range` is in the scene list.
2. Click **Build** and choose an empty folder outside the project, for example `..\Build`.
3. Run `Precision Range.exe` from that folder.

The build uses the same data folder as the Editor, so `database.json` and `network.json` work for both. A prebuilt
Windows version is linked at the top of this README.

---

## Troubleshooting

| Problem | What to check |
|---|---|
| Results screen says *Database: off* | Set `"Enabled": true` in `database.json` and restart the game |
| *login refused* | User and password in `database.json` (or `PRECISIONRANGE_DB_PASSWORD`) |
| *database not found* or *tables missing* | Run `Database/schema.sql` |
| *MySQL server not reachable* | The MySQL service is running (Windows Services, *MySQL84*) and the port is 3306 |
| The UDP script prints *no reply* | The game is running, the port is listed in the network panel (F2), and `SendReplies` is on |
| *port already in use* | Another program uses that port; change `Ports` in `network.json` |
| The report doesn't open | It is still saved in the `Reports` folder shown on the results screen |
