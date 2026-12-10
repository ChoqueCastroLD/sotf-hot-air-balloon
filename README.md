# Hot Air Balloon

> **Abandoned:** this mod is no longer maintained and will not get updates or fixes. The code stays here as is.

Build a hot air balloon from the blueprint book, light the burner and drift over the island. Up to four players fit in the basket: one works the burner, the others enjoy the view, throw down the rope or jump off.

![The red and gold balloon floating over a quiet beach in the afternoon](screenshots/1-over-the-beach.png)

Single player and multiplayer. Every player needs the mod. Works on dedicated servers: install it on the server and on every player. Requires [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.

## Building it

Open the blueprint book: the balloon has its own page at the end. Place it like any other structure on flat, open ground, then fill it in:

| Material | Amount | Goes into |
|---|---|---|
| Cloth | 16 | the folded envelope |
| Sticks | 24 | the corner posts and the woven basket walls |
| Rope | 8 | the flying wires and the envelope lines |
| Planks | 4 | the basket floor |
| Wire | 2 | the burner coils |
| Tech mesh | 1 | the burner body |

![The balloon blueprint placed on the beach: basket, burner frame and the folded envelope behind it](screenshots/5-blueprint.png)

When the last piece goes in, the blueprint turns into a real balloon, its envelope laid out flat on the ground beside the basket.

## Flying

Walk up to the basket and **climb in**. The first player in stands at the burner; everyone else takes one of the other three corners. Anyone can **take the burner** if the pilot's corner is free.

The burner runs on **vodka**: add bottles at the fuel can (it holds 8, about a minute of burning each), then **light it**. The envelope fills with hot air and stands up over the basket.

| Key | What it does |
|---|---|
| Sprint (hold) | Fire the burner: heat the air and rise |
| Crouch (hold) | Open the vent: let hot air out and sink |
| A / D | Turn the basket |
| Jump | Jump off |

The keys shown in the corner while you ride are the ones you have bound in the game's settings.

![Looking down from the basket at the coast and the sea, the rope coiled on the rim](screenshots/2-from-the-basket.png)

A balloon goes where the wind takes it. You only choose how high: the wind is stronger the higher you go and turns with height, in layers that change from day to day, so climbing or sinking to the layer that goes your way is how you steer. Near the ground the trees hold the wind back. A balloon is slow to answer: the air takes time to heat up and to cool down, so fire the burner early and vent early. The air thins out near **650 m**; it will not climb much higher.

The pilot light keeps burning on its own while the burner is lit, but it only keeps the air warm, never hot enough to lift. A balloon nobody fires sinks slowly back to the ground and waits there.

![Looking up into the envelope over the burner and its flame](screenshots/3-burner.png)

Land gently: touching down faster than a brisk walk hurts everyone in the basket, and the harder the landing, the more it hurts.

## The rope

A coiled rope hangs on the rim. **Throw it** and it drops to the ground (or as far as it reaches): players below can climb it up into the basket, and riders can **climb down** it to step off without landing. Pull it back up when everyone is aboard.

## Holes

The envelope is cloth. A bullet, an arrow or a blade makes a hole; an explosion tears it wide open. Every hole lets hot air out: the balloon needs more fuel to stay up, and with many holes it gets wild, sways and spins, and finally cannot lift at all.

Land, let the envelope come down, and **patch the holes** with cloth, one piece for each.

![The balloon resting at the water's edge](screenshots/4-landed.png)

## Multiplayer

The pilot flies the balloon on their own machine, so it answers the keys at once; every other player sees it move smoothly. Fuel, holes, the rope and who stands where are shared by everyone. Balloons, their fuel and their holes are saved with the world.

The [Wingsuit](https://sotf-mods.com/) mod goes well with it: jump off high up and glide down.

## Settings

In the mod settings:

- **Controls legend**: show the keys while you are in a basket (on by default). It also hides with the rest of the HUD.

## Commands

For testing, in the console (F1):

| Command | What it does |
|---|---|
| `balloon_spawn` | A ready balloon in front of you |
| `balloon_fuel [bottles]` | Fill the nearest balloon's tank |
| `balloon_hurt [holes]` | Tear holes in the nearest balloon (4 by default) |
| `balloon_remove` | Remove the nearest balloon |
| `balloon_status` | Print every balloon's state to the log |
| `balloon_tune [name value]` | List the flight numbers, or change one live |

## Install

Copy the contents of the zip into the game folder, so that `Mods/HotAirBalloon.dll` and `Mods/HotAirBalloon/manifest.json` end up in the game's `Mods` folder.

## Building

`dotnet build -c Release`. The project expects the game in the default Steam folder; pass `-p:GameDir=...` if yours is elsewhere. The release zip is written to `ReleaseBuild/`.

## License

MIT
