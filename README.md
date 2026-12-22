# AMS2 Car Workshop

[Português](README.pt-BR.md)

Prototype of a car workshop for Automobilista 2: pick a car, adjust a few sliders and race with friends. This repository has the idea and the screens. **There is no code and no download**, because the prototype changes the game's own files.

> For more details or to receive the prototype for testing, [open an issue](https://github.com/racing-HRE/ams2-car-workshop/issues).

## What it solves

Making a car with custom settings means editing physics files with dozens of technical fields and installing the same files on every PC in the lobby. The workshop reduces that to one screen with six sliders and one file to send to the other drivers.

## Features

| Feature | Description |
|---|---|
| **Copy or original** | Creates a copy of the car, with its own name in the game's list, or changes the original |
| **Six sliders** | Power, weight, height of the weight, weight on the rear, air resistance and tyre grip, each with a description of its effect on the car |
| **Power curve** | Redrawn with every adjustment |
| **Several setups per car** | Each with its own switch to turn it on and off |
| **Send to friends** | Creates a single file that installs the car with one button |
| **Undo** | Puts the game's original files back |

## How it works, step by step

The screens are in Brazilian Portuguese.

**1. Choose a car.** The 536 cars in the game, with search and category filter. Each card has the class, the power and the weight.

![Choosing the car](docs/img/escolher.png)

**2. Move the sliders.** Here a Chevette goes from 113 to 226 hp and loses 50 kg. The mark on each slider is the original value, and the graph shows the original power curve in grey and the new one in blue. On the left you choose between creating a copy and changing the original.

![Editing a Chevette: power doubled, weight reduced](docs/img/editar.png)

**3. Turn it on, or send it to friends.** Each saved setup has a switch to put it in the game or take it out. **Enviar a amigos** (send to friends) creates a single file with one button to install.

![Saved setups, each with its switch](docs/img/lista.png)

## Status

- Changing an original car worked in the game. The copy, the online lobby and the tyre grip have not been tested on track yet.
- A copied car takes about 2 MB, because it reuses the original's 3D model and sounds.

## Suggestions for the base game

1. **Custom cars in private lobbies**: the host picks a car, moves sliders like these and everyone receives the settings when joining. It would be a small block of numbers sent by the host, with no file to install.
2. **Power, weight and grip scaling per car in the server settings**, visible to whoever joins. The dedicated server already accepts files for ballast, power and drag; what is missing is a screen, and showing it to the driver.
3. **A clear label on changed cars** and no leaderboard times with them.
4. **An official place for community cars**, with a check that everyone in the lobby has the same version.

This would keep the changes inside the game's own rules: no altered files, no risk to ranked sessions and nothing to uninstall.

## Licence

Text under the [MIT](LICENSE) licence. The car images belong to Reiza Studios and to the manufacturers, and appear here only to show the idea. Community project, not affiliated with Reiza Studios.
