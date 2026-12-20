# Rain Meadow patches

[All mods](../../README.md) | [Manifest](patches.xml) | [Signed packs](https://github.com/mkiera/RainWorldPatches/releases/tag/mod-patches)

Choose a patch name to read its source. A linked pull request covers the same problem and may use a different approach. Check the pull request for its current status.

Game Hook checks the exact mod build. Each section lists the builds that support those patches.
Check **Mods → Rain Meadow** in Companion while the game is running to see which patches are active.

## Workshop 1.17.2

| # | Patch source | Revision | What it fixes | Related PR |
| ---: | --- | ---: | --- | --- |
| 44 | [Carried items appearing twice](RoomReattachment.cs#L9) | 1 | Fixes seeing the same item twice when another player carries it into your room. Enable this fix on the game that shows the duplicate. |  |
| 43 | [Rarefaction Cell missing after sleep](ShelterCell.cs#L7) | 1 | Stops a Rarefaction Cell from returning to Five Pebbles overnight when you left it in a shelter. The host needs this fix. |  |
| 42 | [Five Pebbles stays powered after a cell is taken](CoreShutdown.cs#L8) | 1 | Fixes the core staying on in your game when another player takes a Rarefaction Cell. Each player who needs to see the shutdown should enable this fix. They can still take their own cell. | [#1805](https://github.com/henpemaz/Rain-Meadow/pull/1805) |
| 41 | [Extra Rarefaction Cells in Five Pebbles](CoreSocket.cs#L7) | 1 | Fixes extra cells appearing in the socket when several players enter the core. Each player can still take their own cell. |  |
| 40 | [Extra items after sleeping](CarriedShelterItem.cs#L7) | 1 | Prevents a guest’s carried item from also appearing on the shelter floor when the next cycle starts. With Sync Save off, the guest needs the fix to keep carrying the item. With only the host patched, the guest can pick it up from the floor. |  |

## Release 1.17.2, Workshop 1.17.2

| # | Patch source | Revision | What it fixes | Related PR |
| ---: | --- | ---: | --- | --- |
| 39 | [Crash when leaving a Story lobby](ChatShutdown.cs#L9) | 1 | Fixes the game getting stuck when you disconnect while the Story or Menagerie lobby menu is open. |  |
| 38 | [Watcher campaign seed](WatcherCampaignSeed.cs#L7) | 1 | Fixes Watcher campaigns starting without a seed when everyone plays as a creature. Only the host needs this fix. |  |
| 37 | [Arena countdown after a host change](ArenaCountdown.cs#L8) | 1 | Keeps the round countdown from switching to the new host’s personal setting when both hosts have this fix. |  |
| 36 | [Drown round after a disconnect](DrownRespawns.cs#L9) | 1 | Fixes Drown waiting for someone who left to respawn when you’re alone in the lobby or the host is already showing results. |  |
| 35 | [Remix settings after the host leaves](RemixHandoff.cs#L9) | 1 | Restores your own Remix settings when the host leaves you alone in the lobby. If other guests remain, everyone keeps the previous host’s settings. | [#1745](https://github.com/henpemaz/Rain-Meadow/pull/1745) |
| 34 | [Spearmaster’s broadcast ending](StoryEndings.cs#L64) | 1 | Fixes other players missing Spearmaster’s ending after the broadcast. The player at the antenna, the host and anyone saving the ending need this fix. This applies to standard Story lobbies only. Keep Interrupted online saves on to save the win to disk. | [#1762](https://github.com/henpemaz/Rain-Meadow/pull/1762) |
| 33 | [Saint’s ending and credits](StoryEndings.cs#L50) | 1 | Fixes seeing the credits without saving Saint’s ending. If a guest finishes, the host also needs this fix. This applies to standard Story lobbies only. Keep Interrupted online saves on to save the win to disk. | [#1804](https://github.com/henpemaz/Rain-Meadow/pull/1804) |
| 32 | [Rivulet’s ending at Moon](StoryEndings.cs#L36) | 1 | Fixes Rivulet’s ending at Moon missing from your save. If a guest finishes, the host also needs this fix. This applies to standard Story lobbies only. Keep Interrupted online saves on to save the win to disk. | [#1803](https://github.com/henpemaz/Rain-Meadow/pull/1803) |
| 31 | [Artificer’s Metropolis ending](StoryEndings.cs#L22) | 1 | Fixes Artificer’s victory in Metropolis missing from your save when another player finishes the campaign. This applies to standard Story lobbies only. Keep Interrupted online saves on to save the win to disk. | [#1802](https://github.com/henpemaz/Rain-Meadow/pull/1802) |
| 30 | [Gourmand’s Outer Expanse ending](StoryEndings.cs#L8) | 1 | Fixes seeing Gourmand’s ending without getting credit for it in your save when another player finishes the campaign. This applies to standard Story lobbies only. Keep Interrupted online saves on to save the win to disk. | [#1801](https://github.com/henpemaz/Rain-Meadow/pull/1801) |
| 29 | [Saint’s Rubicon entrance](SaintRubicon.cs#L7) | 1 | Fixes players getting stranded outside Rubicon when another player finishes Saint’s descent. Each player left behind needs this fix. | [#1753](https://github.com/henpemaz/Rain-Meadow/pull/1753) |
| 28 | [Popcorn plants on room entry](RoomPopcorn.cs#L10) | 2 | Stops the game from freezing when you enter a room with popcorn plants and prevents extra plants when players arrive together. Players without this fix can still create duplicates. | [#1754](https://github.com/henpemaz/Rain-Meadow/pull/1754) |
| 27 | [Living moths appearing dead](MothLife.cs#L7) | 1 | Fixes living moths looking dead to other players when your game controls the moth. |  |
| 26 | [Box worm larvae stuck after removal](BoxWormLarva.cs#L8) | 1 | Fixes a larva staying hidden or needing both hands after you pull it free while another player controls the worm. The player who controls the larva needs this fix. | [#1749](https://github.com/henpemaz/Rain-Meadow/pull/1749) |
| 25 | [Double damage from spears](LizardWeaponHit.cs#L7) | 1 | Fixes one spear hit counting twice when another player controls the lizard. The player who throws the spear needs this fix. | [#1744](https://github.com/henpemaz/Rain-Meadow/pull/1744) |
| 24 | [Frozen rain timer in the tutorial](TutorialRain.cs#L8) | 1 | Fixes the rain timer getting stuck after the host dies or another player reaches a checkpoint. The player controlling the region needs this fix. |  |
| 23 | [Rejoining after leaving a gate](GateRetreat.cs#L9) | 1 | Fixes guests being unable to rejoin a Story lobby after someone walks away from a gate. Only the host needs this fix. | [#1740](https://github.com/henpemaz/Rain-Meadow/pull/1740) |

## Workshop 1.16.3, Workshop 1.17.1, Release 1.17.2, Workshop 1.17.2

| # | Patch source | Revision | What it fixes | Related PR |
| ---: | --- | ---: | --- | --- |
| 22 | [Missing cape list](MissingCapes.cs#L8) | 2 | Fixes Rain Meadow failing to start when the cape list is missing. | [#1806](https://github.com/henpemaz/Rain-Meadow/pull/1806) |
| 21 | [Personal Arena settings](ArenaPreferences.cs#L11) | 2 | Fixes joined Arena lobbies overwriting your own settings and playlists. |  |
| 20 | [Spectating with a controller](SpectateFocus.cs#L7) | 2 | Fixes the spectate list opening with no way to select a player using a controller. |  |
| 19 | [Rooms reloading during a warp](WatcherRoomReload.cs#L7) | 2 | Fixes errors when a shortcut or room updates while a Watcher warp reloads the region. |  |
| 18 | [Joining after a Watcher warp](WatcherSavedWarp.cs#L8) | 2 | Fixes new guests starting at the previous shelter after the host has warped. |  |
| 17 | [Watcher warps ending early](WatcherWarpCompletion.cs#L7) | 2 | Fixes Watcher warps ending too soon or finishing twice for guests. |  |
| 16 | [Watcher ripple egg map](WatcherWarpMap.cs#L9) | 2 | Fixes the ripple egg map failing to open for guests who have no local Watcher campaign. |  |
| 15 | [Repeated vulture calls](VultureGrubCall.cs#L7) | 2 | Fixes a vulture grub calling a second time on another player’s screen. |  |
| 14 | [Frog drain and starvation](FrogDrain.cs#L8) | 2 | Fixes the effects of starvation and a frog draining food canceling each other out. | [#1751](https://github.com/henpemaz/Rain-Meadow/pull/1751) |
| 13 | [Thrown frogs](FrogAttachment.cs#L8) | 2 | Fixes a thrown frog appearing to fall off another player while still attached. | [#1751](https://github.com/henpemaz/Rain-Meadow/pull/1751) |
| 12 | [Spearmaster’s needles](NeedleFade.cs#L7) | 2 | Fixes Spearmaster’s needles going dark for other players while they are still connected. | [#1764](https://github.com/henpemaz/Rain-Meadow/pull/1764) |
| 11 | [Rotten popcorn](RottenPopcorn.cs#L8) | 2 | Fixes rotten popcorn giving a full food pip in online games. |  |
| 10 | [Invisible pomegranates](Pomegranate.cs#L6) | 2 | Fixes pomegranates that guests cannot see when they enter a room. | [#1748](https://github.com/henpemaz/Rain-Meadow/pull/1748) |
| 9 | [Creatures moving to the wrong region](RemoteDestination.cs#L7) | 2 | Fixes other players’ creatures trying to move back into the previous region after a region change. |  |
| 8 | [Losing control after a pipe](CarriedShortcut.cs#L8) | 2 | Fixes riders being unable to move after another player carries them through a pipe. | [#1783](https://github.com/henpemaz/Rain-Meadow/pull/1783) |
| 7 | [Getting stuck when leaving a lobby](LobbyDisconnect.cs#L83) | 2 | Fixes a crash or a stuck screen when a lobby error occurs during a menu change. | [#1730](https://github.com/henpemaz/Rain-Meadow/pull/1730) |
| 6 | [Late replies after disconnecting](LobbyDisconnect.cs#L61) | 2 | Fixes an error when a reply arrives after the player has disconnected. |  |
| 5 | [Objects that leave the world](LobbyDisconnect.cs#L34) | 2 | Fixes an error when another player tries to take control of an object that has already left the world. |  |
| 4 | [Freeze when the host leaves](LobbyDisconnect.cs#L7) | 2 | Fixes a freeze that can leave guests stuck in the game after the host disconnects. | [#1807](https://github.com/henpemaz/Rain-Meadow/pull/1807) |
| 3 | [Campaigns that look empty](OnlineSaves.cs#L53) | 2 | Fixes online campaigns appearing empty when a save and its backup share the same data. |  |
| 2 | [Interrupted online saves](OnlineSaves.cs#L29) | 2 | Protects your previous online save if the game closes while saving or cannot read the slot. | [#1743](https://github.com/henpemaz/Rain-Meadow/pull/1743) |
| 1 | [Rain Meadow LAN timeout](LanTimeout.cs#L7) | 2 | Fixes a bug that could disconnect players from a LAN game during a long load or a brief freeze. | [#1732](https://github.com/henpemaz/Rain-Meadow/pull/1732) |
