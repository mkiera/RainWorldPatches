# Rain Meadow patches

[All mods](../../README.md) | [Manifest](patches.xml) | [Signed packs](https://github.com/mkiera/RainWorldPatches/releases/tag/mod-patches)

Choose a patch name to read its source. A linked pull request covers the same problem and may use a different approach. Check the pull request for its current status.

Game Hook checks the exact mod build. Each section lists the builds that support those patches.
Check **Mods → Rain Meadow** in Companion while the game is running to see which patches are active.

This pack needs Companion Game Hook 1.4.0 or later. Update Companion and the hook together.
If a patch shows **Waiting for players**, check who needs it below. Those players must enable the same revision.

## Workshop 1.17.2

| # | Patch source | Revision | What it fixes | Related PR |
| ---: | --- | ---: | --- | --- |
| 88 | [Arena settings changed after you joined](LateArenaSettings.cs#L7) | 1 | Starts your match with the wildlife, rain timer and Aggressive AI settings the host chose last. Before, a change made after you joined was missed, so you could see open dens in Drown and get stuck in one. Your own saved settings stay as they are. Each guest needs this fix. |  |
| 87 | [Drown round after a player quits](DrownQuitters.cs#L9) | 1 | Ends a Drown round when everyone left in it is dead, also after a player with enough points for Respawn went back to the lobby. The host needs this fix, and so does each other player still in the round to see the results. |  |
| 86 | [Drown store in other languages](StoreLanguage.cs#L8) | 1 | Fixes the Drown store taking your points and giving nothing when your game is not in English, and Respawn staying grey when you can pay for it. The holiday event store is fixed too. Each player who plays in another language needs this fix. |  |
| 85 | [Mushroom slow motion that never ends](MushroomTime.cs#L7) | 1 | Ends a mushroom’s slow motion after its normal time when the host died and the body is gone, for example in a pit. The host needs this fix. If the host does not have it, each guest with this fix is still helped. |  |
| 84 | [Stuck on the sleep screen after the host leaves](NewHostScreen.cs#L7) | 1 | Takes you back to the lobby menu when the host leaves the lobby while you are on the sleep or death screen, where READY no longer did anything. You are then the host and start from your own save. The player who becomes the host needs this fix. |  |
| 83 | [Extra traffic after visiting Five Pebbles](GoneObjects.cs#L8) | 1 | Stops your game from sending the host constant updates about pearls and neuron flies that no longer exist after you leave Five Pebbles. Each guest who visits him needs this fix. |  |
| 82 | [Guests reviving Moon as Hunter](MoonRevival.cs#L7) | 1 | Keeps Looks to the Moon alive after the group sleeps when a guest brings her the green neuron in Hunter’s campaign. Both the host and the guest who visits her need this fix. |  |
| 81 | [Creatures that never return after a guest’s kill](GuestKills.cs#L10) | 1 | Fixes dens that stay empty for the rest of the campaign after a creature dies in a guest’s room. Creatures killed by a guest now return after some cycles, as when the host kills them. The host needs this fix. Creatures already missing from your save do not come back. Very small creatures and creatures that die without a slugcat’s attack return in the next cycle. |  |
| 80 | [Friends missing after a region gate](RegionFriends.cs#L9) | 1 | Fixes the host staying invisible to you for the rest of the region after everyone goes through a gate. It also keeps creatures and items that change region with a player. Each guest needs this fix. |  |
| 79 | [Guests meeting Five Pebbles alone](PebblesVisit.cs#L7) | 1 | Keeps the mark, the karma and Hunter’s extra cycles for the whole group when a guest meets Five Pebbles without the host. Both the host and the guest who visits need this fix. |  |
| 78 | [Host dying as the shelter closes](HostDeathAtShelter.cs#L8) | 1 | Stops the cycle from failing for everyone when the host dies while the shelter door closes. The cycle counts if another player is alive in a shelter. The host needs this fix. |  |
| 77 | [Empty regions and rooms while watching a friend](SpectatingHost.cs#L7) | 1 | Fixes a new region having no creatures when the host was watching a friend through the player list while going through the gate. Also fixes missing rocks and spears in new rooms you enter while your camera is on a friend. The host needs this fix, and so does each player who watches others. |  |
| 76 | [Doubled items in a new room](RoomItems.cs#L9) | 1 | Stops fruit, rocks, spears and other items from being placed twice when players enter a new room at the same moment. Each guest needs this fix. A guest without it can still add a second set. |  |
| 75 | [Tamed lizards that switch to your friend](TamedFriends.cs#L9) | 1 | Fixes a tamed lizard taking another player for the one who tamed it once that player’s game controls the lizard. Each player needs this fix. With one player patched, the lizard only takes the wrong friend while the other player’s game controls it. |  |
| 74 | [Creatures lost in their dens](DenCreatures.cs#L9) | 1 | Fixes creatures that go into their den in a shared room and then never come out or no longer exist in the next cycle. The host needs this fix. Each guest needs it too, to see creatures that leave their den before the guest enters the room. Creatures already missing from your save do not come back. With only the host patched, a guest’s creature in the host’s room stays in its den until the next cycle. |  |
| 73 | [Void sea ending for everyone](VoidSeaEnding.cs#L8) | 1 | When one player reaches the light in the void sea, everyone in the game gets the ending and the host’s campaign is saved as finished. The host and each other player need this fix. |  |
| 72 | [Fruit and other items that never grow back](ItemRegrowth.cs#L7) | 1 | Fixes fruit, karma flowers and other picked items staying gone for the rest of an online campaign. They return after their normal number of cycles, including items already missing from your save. The host needs this fix. |  |
| 71 | [Sleeping after a starving night](CampaignFoodLimits.cs#L7) | 1 | Fixes players whose slugcat needs a different amount of food than the campaign’s losing food or being unable to sleep after a starving night or a frog’s drain. Each player with a different slugcat needs this fix. |  |
| 70 | [Hunter’s last cycle](HunterLastCycle.cs#L9) | 1 | Stops a Hunter campaign that has run out of cycles from ending for everyone when one player dies. The campaign still ends when nobody is left alive. The host needs this fix. With only the guest patched, the campaign continues after the guest dies but still ends when the host dies. |  |
| 69 | [Moon and Five Pebbles in Rubicon](RubiconIterators.cs#L8) | 1 | Fixes a frozen screen when you follow another Saint to Moon and Five Pebbles in Rubicon or come back to their room. The player who follows or comes back needs this fix. |  |
| 68 | [Joining as the host’s cycle ends](LateStoryStart.cs#L8) | 1 | Returns a guest to the Story menu instead of freezing or loading into the old cycle when the host leaves or dies while they join. The guest needs this fix. If only the host has it, the guest can still freeze when the host leaves, but the host can always continue after dying. |  |
| 67 | [Freeze when removed from a Story lobby](RemovedGuestMenu.cs#L7) | 1 | Fixes the lobby menu freezing when the host removes you after switching to another campaign. The player being removed needs this fix. Keep Crash when leaving a Story lobby on too. |  |
| 66 | [Progress lost after becoming the Story host](NewHostSave.cs#L7) | 1 | Fixes a campaign never saving when the host leaves the Story lobby menu and you become the host. The player who becomes the host needs this fix. |  |
| 65 | [White screen when rejoining Story](StaleStoryMenu.cs#L7) | 1 | Returns you to the main menu instead of leaving a white screen if the lobby closes while the Story menu is opening. The player joining needs this fix. |  |
| 64 | [Players left behind at a region gate](StaleShortcutRoom.cs#L6) | 1 | Fixes players getting stuck on opposite sides of a gate when a creature leaves a shortcut in the previous region. The player receiving the late message needs this fix. |  |
| 63 | [The Prince and the Outer Rim](WatcherPrince.cs) | 2 | Fixes players seeing different Prince encounters or finding the Outer Rim locked after another player unlocked it. Each player needs this fix. |  |
| 62 | [Watcher discoveries away from the host](WatcherRoomProgress.cs) | 2 | Fixes Watcher discoveries, warp locations and Void Weaver encounters going missing when players split up, sleep or rejoin. Each player needs this fix. |  |
| 61 | [Watcher warp destinations](WatcherWarpSequence.cs) | 2 | Fixes stable warps leading to different destinations for the host and guests. Each player needs this fix. |  |
| 60 | [Joining the Watcher’s final warp](WatcherEndingFlags.cs#L24) | 2 | Fixes returning guests missing the final warp sequence or the host’s Ascension. Both the host and guest need this fix. |  |
| 59 | [Watcher routes after rejoining](WatcherEndingFlags.cs#L7) | 2 | Fixes Watcher routes opening or staying closed based on a guest’s own endings instead of the host’s. Both the host and guest need this fix. |  |
| 58 | [Missing Watcher Ascension credits](WatcherFinales.cs#L25) | 2 | Fixes players missing the credits and the win when another Watcher ascends. Everyone in the lobby needs this fix. |  |
| 57 | [Missing Watcher endings](WatcherFinales.cs#L8) | 2 | Fixes players missing the Spinning Top, rot or Void Weaver ending when someone else finishes it. Everyone in the lobby needs this fix. |  |
| 56 | [Spearmaster broadcasts collected by guests](SpearmasterBroadcasts.cs) | 2 | Keeps broadcasts a guest collects as Spearmaster from showing up as unread after sleep. Everyone in the lobby needs this fix. | [#1763](https://github.com/henpemaz/Rain-Meadow/pull/1763) |
| 55 | [Moon's mark and message for Spearmaster](SpearmasterMoon.cs) | 2 | Keeps the mark and Moon's message on Spearmaster's pearl after a guest visits her and the group sleeps. Everyone in the lobby needs this fix. | [#1761](https://github.com/henpemaz/Rain-Meadow/pull/1761) |
| 54 | [Spearmaster's first meeting with Five Pebbles](SpearmasterPebbles.cs) | 2 | Stops Spearmaster's first meeting with Five Pebbles from repeating after a guest meets him alone. Everyone in the lobby needs this fix. | [#1760](https://github.com/henpemaz/Rain-Meadow/pull/1760) |
| 53 | [Saint ascending Moon or Five Pebbles](SaintIterators.cs) | 2 | Keeps the host's save from forgetting that a guest ascended Moon or Five Pebbles as Saint. Everyone in the lobby needs this fix. |  |
| 52 | [Frogs that stop taking food](FrogFeeding.cs) | 2 | Fixes thrown frogs missing meals or staying inedible after three bites when players pass them back and forth. Everyone in the lobby needs this fix. | [#1751](https://github.com/henpemaz/Rain-Meadow/pull/1751) |
| 51 | [Bodies left behind in worm grass](WormGrassBurial.cs) | 2 | Fixes a player’s body staying visible to others after worm grass pulls it underground. Both the player and the observer need this fix. | [#1750](https://github.com/henpemaz/Rain-Meadow/pull/1750) |
| 50 | [Mismatched Spearmaster needles](NeedleShape.cs) | 2 | Fixes a Spearmaster needle looking different on another player’s screen. Both players need this fix. | [#1764](https://github.com/henpemaz/Rain-Meadow/pull/1764) |
| 49 | [Rarefaction Cell looks inactive](CellActivity.cs) | 2 | Fixes an active Rarefaction Cell losing its glow and gravity effect for players who join late. Both players need this fix. | [#1741](https://github.com/henpemaz/Rain-Meadow/pull/1741) |
| 48 | [Missing vulture grub beam](GrubBeam.cs) | 2 | Fixes a missing beam or a wrong call result when you enter a room while a vulture grub is signalling. Both players need this fix. | [#1739](https://github.com/henpemaz/Rain-Meadow/pull/1739) |
| 47 | [Extra bites on Hazers](Bites.cs#L17) | 2 | Fixes Hazers showing more bites left than they have when you join late. Both players need this fix. | [#1737](https://github.com/henpemaz/Rain-Meadow/pull/1737) |
| 46 | [Extra petals on karma flowers](Bites.cs#L5) | 2 | Stops a partly used karma flower from looking whole to a player who joins late. Both players need this fix. | [#1736](https://github.com/henpemaz/Rain-Meadow/pull/1736) |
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
