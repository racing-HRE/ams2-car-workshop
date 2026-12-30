# Tests

They run on a copy of the game's folder, never on the real one. That copy needs `Pakfiles\BOOTFLOW.bff`, `PHYSICSPERSISTENT.bff`, `PHYSICSMENU.bff`, `GUIVEHICLEIMAGES.bff`, `Vehicles\vehiclespersistent.bff` and the packages of the cars used in the test.

| File | What it does |
|---|---|
| `all-cars-*.cs`, `show-car.cs` | Compiled together with `src\*.cs` and `/main:AllCars`. They apply a change to every car and save the files before and after |
| `check-*.py`, `check-tires.js` | Independent readers. They compare those files without using the program's code |
| `test-*.mjs` | Start the program without a window and use it as the screen does: activate, reject, reopen and undo |
