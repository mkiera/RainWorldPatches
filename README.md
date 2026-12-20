# Rain World patches

[RainWorld Companion](https://github.com/mkiera/RainWorldCompanion) downloads signed fixes for enabled Rain World mods.
Companion Game Hook applies them when the game starts. Your Workshop files stay unchanged.

## Browse the source

Choose a mod to see what each patch fixes, who needs it in multiplayer and the related upstream pull requests.

| Mod | Current patches | Retired | Supported builds |
| --- | ---: | ---: | --- |
| [Rain Meadow](patches/RainMeadow/README.md) | 44 | 0 | Workshop 1.16.3, Workshop 1.17.1, Release 1.17.2, Workshop 1.17.2 |

## Check your game

The table describes the source in this repository. The [signed release](https://github.com/mkiera/RainWorldPatches/releases/tag/mod-patches) contains the packs available for download.
Each mod has its own pack. Companion can update a pack independently of the app and Game Hook.

With the game running, open **Mods** in Companion and select a mod to see its active patches.
Turn individual fixes on or off there, then restart Rain World to apply the change.

## Build and maintain patches

See [Building and publishing](build/PatchPack/README.md). Run `python3 build/catalogue.py` after changing a manifest or a patch's source location.
Run `python3 build/catalogue.py --check` to check the catalogue without writing files.
