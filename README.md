# AMS2 Car Workshop

[Português](README.pt-BR.md)

What an in-game car workshop could look like in Automobilista 2: pick a car, move a few sliders, race it with friends. This repository has only the idea, the screens and what I learned. **There is no code and no download**, because the prototype changes the game's own files.

> **Interested?** The prototype already changes original cars in the game. I can show it in detail and send it for testing, especially to someone at Reiza. [Open an issue](https://github.com/racing-HRE/ams2-car-workshop/issues) and we take it from there.

## The problem

A group of friends wanted to race an odd car for fun, such as a Chevette with 226 hp. Today that means editing physics files with dozens of technical fields, and everyone in the lobby has to copy the same files to the right place. In my group there are people over 60 and people on modest PCs, and nobody should be left out for that.

## The solution

Reduce it to choosing a car, moving six sliders and pressing one button, for whoever creates and for whoever receives.

## How I built it

A Windows program reads the cars of the installed game and shows the values that matter, each with a sentence about what it changes. When a setup is turned on, it writes the new values to the game; when it is turned off, it puts the original files back. For friends, it creates one small file that does the same with one button.

The hard part was putting everything back exactly as it was. The first version froze the game when the car was selected, because the game requires the files in a certain order; the next one respected that order and worked.

## What it does

| What | Why |
|---|---|
| **Create a copy** of a car, with its own name in the game's list, or **change the original** | A group of friends wanted a 226 hp Chevette for a laugh, without losing the normal one |
| **Six sliders in plain language**: power, weight, height of the weight, weight on the rear, air resistance and tyre grip. Each one says what it does to the car | Editing physics files means learning dozens of technical fields. My group has people over 60 and people on modest PCs |
| **Power curve** redrawn while you move the slider | You see the result before you try it on track |
| **Several setups per car**, on and off with a switch | To have the "light Opala" and the "Opala for beginners" at hand |
| **Send to friends**: one file, one button | Everyone in the lobby needs the same car, and nobody can be left out for not knowing where to copy a file |
| **Undo everything** | The game goes back to exactly how it was |

## How it works, step by step

The screens are in Brazilian Portuguese.

**1. Choose a car.** The 536 cars in the game, with search and category filter. Each card has the class, the power and the weight.

![Choosing the car](docs/img/escolher.png)

**2. Move the sliders.** Here a Chevette goes from 113 to 226 hp and loses 50 kg. The mark on each slider is the original value, and the graph shows the original power curve in grey and the new one in blue. On the left you choose between creating a copy and changing the original.

![Editing a Chevette: power doubled, weight reduced](docs/img/editar.png)

**3. Turn it on, or send it to friends.** Each saved setup has a switch to put it in the game or take it out. **Enviar a amigos** (send to friends) creates a single file with one button to install.

![Saved setups, each with its switch](docs/img/lista.png)

## What I learned

- Changing an original car worked in the game. The copy, the online lobby and the tyre grip have not been tested on track yet.
- A copied car takes about 2 MB, because it reuses the original's 3D model and sounds.

## What Reiza could bring to the base game

1. **Custom cars in private lobbies**: the host picks a car, moves sliders like these and everyone receives the settings when joining. It would be a small block of numbers sent by the host, with no file to install.
2. **Power, weight and grip scaling per car in the server settings**, visible to whoever joins. The dedicated server already accepts files for ballast, power and drag; what is missing is a screen, and showing it to the driver.
3. **A clear label on changed cars** and no leaderboard times with them.
4. **An official place for community cars**, with a check that everyone in the lobby has the same version.

This would keep the changes inside the game's own rules: no altered files, no risk to ranked sessions and nothing to uninstall.

## Talk to me

The idea is mine, made for my group of friends, and I would like to help bring something like this to the game: explain how each setting affects the car, show what went wrong, and adapt the screens. To see more or to receive the prototype for testing, [open an issue](https://github.com/racing-HRE/ams2-car-workshop/issues) in English or Portuguese.

## Licence

Text under the [MIT](LICENSE) licence. The car images belong to Reiza Studios and to the manufacturers, and appear here only to show the idea. Community project, not affiliated with Reiza Studios.
