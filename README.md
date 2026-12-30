# AMS2 Car Workshop

[Português](README.pt-BR.md)

A car workshop for Automobilista 2: pick a car, adjust a few sliders and race with friends. It changes the game's own files and can put the originals back.

**[Download CarWorkshop.exe](https://github.com/racing-HRE/ams2-car-workshop/releases/latest/download/CarWorkshop.exe)** and read the **[user manual (PDF)](docs/USER-MANUAL.pdf)**.

There is nothing to install: close AMS2 and open the file. Windows may say it protected the PC, because the file isn't signed. To open it, click **More info**, then **Run anyway**.

> Questions or problems: [open an issue](https://github.com/racing-HRE/ams2-car-workshop/issues).

## What it solves

Making a car with custom settings means editing physics files with dozens of technical fields and installing the same files on every PC in the lobby. The workshop reduces that to one screen with eight sliders and one file to send to the other drivers.

## Features

| Feature | Description |
|---|---|
| **Copy or original** | Creates a copy of the car, with its own name in the game's list, or changes the original |
| **Eight sliders** | Power, weight, center of gravity height, rear weight, air drag, tire grip, brake force and downforce, each with a description of its effect on the car |
| **Power curve** | Redrawn with every adjustment |
| **Several configurations per car** | Each with its own switch to turn it on and off, in a list with search and filters |
| **Send to friends** | Creates a single file that installs the car with one button |
| **Undo** | Puts the game's original files back |

## How it works, step by step

**1. Choose a car.** All the cars in the game, with search and class filter. Each card has the class, the power and the weight.

![Choosing the car](docs/manual-images/choose.png)

**2. Move the sliders.** Here a Porsche 992 GT3 R goes from 521 to 729 hp and loses 90 kg, with more tire grip, brake force and downforce. The mark on each slider is the original value, and the graph shows the original power curve in grey and the new one in blue.

![Editing a Porsche 992 GT3 R](docs/manual-images/edit.png)

**3. Turn it on, or send it to friends.** Each saved configuration has a switch to put it in the game or take it out. **Send to friends** creates a single file with one button to install.

![Saved configurations, each with its switch](docs/manual-images/list.png)

## Status

- Tested in the game: changed originals, copied cars, tire grip, brake force, downforce and the online lobby.
- A copied car takes about 2 MB, because it reuses the original's 3D model and sounds.
- With track mods or older car mods installed, everything works except tire grip. Mods installed without AMS2 Content Manager may have to be uninstalled first.

## Build it

To build the program from the code, you need Windows 10 or 11 and nothing else: the script uses the C# compiler that comes with Windows.

1. Download or clone this repository.
2. In PowerShell, run `.\build.ps1`. It creates `CarWorkshop.exe`.

## Code

| Path | Contents |
|---|---|
| `src/Program.cs` | Local server, the window friends see and the start of the program |
| `src/Game.cs` | Finds the game, lists the cars, creates copies and changes originals |
| `src/Physics.cs` | Chassis and engine files: power, weight, drag, brakes and downforce |
| `src/Tires.cs` | `tire.bin`, where the tire grip is |
| `src/Package.cs` | Reads and writes the game's `.bff` packages |
| `src/PackageKeys.cs` | The keys of the `.bff` packages, published by PCarsTools |
| `src/SavedFormat.cs` | Names used in the saved files. They are in Portuguese since the first version and stay that way so existing configurations keep working |
| `web/` | The program's screen |
| `tests/` | Tests. They run on a copy of the game's folder, never on the real one |
| `docs/` | User manual and the script that builds its PDF |

## Suggestions for the base game

1. **Custom cars in private lobbies**: the host picks a car, moves sliders like these and everyone receives the settings when joining. It would be a small block of numbers sent by the host, with no file to install.
2. **Power, weight and grip scaling per car in the server settings**, visible to whoever joins. The dedicated server already accepts files for ballast, power and drag; what is missing is a screen, and showing it to the driver.
3. **A clear label on changed cars** and no leaderboard times with them.
4. **An official place for community cars**, with a check that everyone in the lobby has the same version.

This would keep the changes inside the game's own rules: no altered files, no risk to ranked sessions and nothing to uninstall.

## Licence

Code and text under the [MIT](LICENSE) licence. The package format and keys come from PCarsTools ([licence](THIRD-PARTY.md)). The car images belong to Reiza Studios and to the manufacturers, and appear here only to show the program. Community project, not affiliated with Reiza Studios.
