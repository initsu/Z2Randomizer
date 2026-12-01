# Palace room comparison

Compared the monolithic `PalaceRooms.json` from `fbcf3acc1` with the six split files in
`5b23cfd7c`. Both sides used the loader and deterministic hash implementation from
`5b23cfd7c` and the same vanilla ROM. The generated room set came from the normal
bundled directory mode of AggregateRooms and matched the MSBuild output byte for byte.

| Input | Rooms | Aggregate hash |
| --- | ---: | --- |
| `fbcf3acc1` monolithic room set | 903 | `c8d10dda` |
| `5b23cfd7c^` split source before build filtering | 926 | `6c632d67` |
| `5b23cfd7c` split source before build filtering | 926 | `6c632d67` |
| `5b23cfd7c` generated `PalaceRooms.json` | 865 | `6cd1eb80` |

The commit itself preserves all 926 materialized room hashes and their order compared
with its parent. The parent's source files were concatenated in build order and loaded
through legacy compatibility because the canonical aggregator requires explicit
connection masks, which the parent omits for some vanilla rooms.

| Compared with `fbcf3acc1` | Shared names | Same hash | Changed hash | Old name only | New name only |
| --- | ---: | ---: | ---: | ---: | ---: |
| Split source | 900 | 812 | 88 | 3 | 26 |
| Generated room set | 839 | 754 | 85 | 64 | 26 |

Every legacy room is represented in the split source, including the three renames
listed below. The other 23 new names are disabled SGL overrides. The build omits
61 disabled standalone definitions and keeps linked segments, overrides, and
override targets. Every emitted room matches its split-source hash, and the build
preserves the relative order of emitted entries. Rooms enabled in both room sets
and still in the same group also retain their relative order within that group.

The comparisons found no changes to sideview data, mirrored sideview data, enemy
bytes, resolved connection destinations, item presence bits, requirements, or
derived elevator pages for matched rooms. Restoring the original names and the
identified metadata in memory, then using the legacy order and membership, reproduced
all 903 legacy room hashes and aggregate hash `c8d10dda`. The shipped room set
has different membership, metadata, and global order, which feed its aggregate hash.

## Why same-name hashes differ

| Change | Rooms |
| --- | ---: |
| Removed NotSGL | 50 |
| Added override target | 28 |
| Enabled and moved to group NONE | 5 |
| Boss metadata in a room omitted from build | 3 |
| Rebonack to Horsehead | 2 |

All 50 rooms that lost `NotSGL` have a named override in the generated room set.
There are 51 overrides covering those 50 targets. Of the 88 same-name changes in the
source, 85 are present in the generated room set. The other three are disabled
boss-metadata changes that the build omits.

## Verification

- The dedicated comparison loaded both pinned room sets, checked every room hash,
  and reproduced the legacy aggregate after restoring the identified changes.
- The focused room suite passed all 167 tests.
- The full suite initially had 15 missing-fixture failures. `5b23cfd7c` does not
  contain the referenced room fixtures. I copied the fixtures from `a900170dc`
  into the ignored test output directory for the rerun.
- The full rerun passed 1,200 of 1,202 tests. Both failures were
  `NoMagicKeyAndNoFairyBypassRejectsLegacyKeyLogic` in
  `LockedDoorsBlockFairyTests` (VANILLA and RANDOM_WALK). Both reproduced in isolation
  at the `CheckForFlagConflicts` assertion.

## Renamed rooms

| Legacy name | Split name | Other metadata changes |
| --- | --- | --- |
| Horsehead Lava Room (V2) (Plays like butt but maybe the community likes it?) | Horsehead Lava Room (V2) | `enabled` false → true, `group` "V5_0" → "NONE", `tags` [] → ["CustomBossRoom"] |
| Outside rebo dropzone (aaron 5 P4_32) | Outside Rebo Dropzone | `enabled` false → true, `group` "V5_0" → "NONE" |
| aaron jam 4_4 Curtian gooma room | aaron jam 4_4 Curtain gooma room | `enabled` false → true, `group` "V5_0" → "NONE", `tags` [] → ["CustomBossRoom"] |

## All same-name hash changes

| Room | Legacy hash | Split hash | Materialized changes | Emitted |
| --- | --- | --- | --- | --- |
| 4-Tile Wide Lava with Steel Bricks | `c959d73c` | `c8f0610d` | `tags` ["NotSGL"] → [] | Yes |
| 4-Tile Wide Lava with Steel Bricks (Remix) | `6ecf17f1` | `42b92c18` | `overrides` null → "4-Tile Wide Lava with Steel Bricks" | Yes |
| GP Forced Key Required | `5f3098ad` | `13829c7c` | `tags` ["NotSGL"] → [] | Yes |
| GP Forced Key or Jump Glove Block | `2f26dc3f` | `c5ae70c5` | `overrides` null → "GP Forced Key Required" | Yes |
| GP segmented drop/1up room left side | `49123ba0` | `47f57edf` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| GP segmented drop/1up room right side | `227cc90d` | `9368eafa` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| L7 Bottom Side | `2db5f1c0` | `81096869` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| L7 Top Side | `fa681b0d` | `c407453a` | `tags` ["NotSGL"] → [] | Yes |
| MaybeBrokenElevatorRoom #1 | `5419cb21` | `9a17b3ca` | `tags` ["Expert", "NotSGL"] → ["Expert"] | Yes |
| MaybeBrokenElevatorRoom #1 (Remix) | `1fd53856` | `cd19771a` | `overrides` null → "MaybeBrokenElevatorRoom #1" | Yes |
| MaybeBrokenElevatorRoom #2 | `acc31af9` | `e5d831c0` | `tags` ["Expert", "NotSGL"] → ["Expert"] | Yes |
| MaybeBrokenElevatorRoom #2 (Remix) | `373d6a7c` | `06f0e2c1` | `overrides` null → "MaybeBrokenElevatorRoom #2" | Yes |
| Mystery duplicate vanilla boss room | `9988c243` | `a3d3ed7e` | `boss` "REBONACK" → "PALACE_DEFAULT", `isBossRoom` false → true | No |
| P5 Dripper Entrance | `85194a92` | `5e97c791` | `enabled` false → true, `group` "V5_0" → "NONE" | Yes |
| Reverse EON drop? | `daa7b85b` | `e95d24e0` | `tags` ["NotSGL"] → [] | Yes |
| Reverse L7 Bottom Side | `252d98c3` | `af818312` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| Reverse L7 Top Side | `ef8d7a2b` | `74a468e6` | `tags` ["LongDeadEnd", "NotSGL"] → ["LongDeadEnd"] | Yes |
| Triforce of Courage M31 (Remix) | `159caaf9` | `b3d8e0bd` | `overrides` null → "triforceOfCourageGP M31" | Yes |
| Triforce of Courage M40 (Remix) | `4f51dc4f` | `197a12b5` | `overrides` null → "triforceOfCourageGP M40" | Yes |
| Vanilla GP L7 Dead-End Bottom (Jar) | `f6421f4d` | `ab86c6ee` | `overrides` null → "L7 Bottom Side" | Yes |
| Vanilla GP L7 Dead-End Top (Fairy) | `58812386` | `08371ada` | `overrides` null → "L7 Top Side" | Yes |
| Vanilla GP Reverse L7 Dead-End Bottom (Jar) | `19c33c71` | `2025fd3c` | `overrides` null → "Reverse L7 Bottom Side" | Yes |
| Vanilla GP Reverse L7 Dead-End Top (Fairy) | `ab8b7a3c` | `c07dc2b6` | `overrides` null → "Reverse L7 Top Side" | Yes |
| Vanilla P5 M45 | `d2c2f6a4` | `7ea61055` | `tags` ["LongDeadEnd", "NotSGL"] → ["LongDeadEnd"] | Yes |
| Vanilla P5 M49 | `0831488f` | `22982b98` | `tags` ["NotSGL"] → [] | Yes |
| Vanilla P5 M49 (Remix) | `b06e6db1` | `2bc9b42d` | `overrides` null → "Vanilla P5 M49" | Yes |
| Vanilla P6 M37 | `86cee261` | `58e15c72` | `tags` ["LongDeadEnd", "NoKeyTransform", "NotSGL"] → ["LongDeadEnd", "NoKeyTransform"] | Yes |
| Vanilla P6 M38 | `9c27cc75` | `55604692` | `tags` ["Expert", "NotSGL", "NoKeyTransform"] → ["Expert", "NoKeyTransform"] | Yes |
| Vanilla P6 M38 (Remix) | `820e0457` | `0b17d630` | `overrides` null → "Vanilla P6 M38" | Yes |
| Vanilla P6 M49 | `aff03cff` | `2fb8b974` | `tags` ["NotSGL"] → [] | Yes |
| Vanilla P7 M11 | `248ebb9f` | `dd997138` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| Vanilla P7 M18 | `e5f5ce47` | `f2bfa5de` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| Vanilla P7 M49 | `3dd633b6` | `3457105b` | `tags` ["NotSGL"] → [] | Yes |
| Vanilla P7 M49 (Remix) | `cc770c6d` | `58f1cce3` | `overrides` null → "Vanilla P7 M49" | Yes |
| aaron jam 4_4 GP53 | `ed8baad8` | `0cfc8528` | `enabled` false → true, `group` "V5_0" → "NONE", `tags` [] → ["CustomBossRoom"] | Yes |
| aaron jam 4_4 P1_M13 | `f2b29b11` | `b2548e95` | `enabled` false → true, `group` "V5_0" → "NONE", `tags` [] → ["CustomBossRoom"] | Yes |
| aaron jam 4_4 P2_M34 | `fd1ddd49` | `72fdd6eb` | `enabled` false → true, `group` "V5_0" → "NONE", `tags` [] → ["CustomBossRoom"] | Yes |
| aaron jam 4_4 P4_M28 - Magic jar carock room | `e93bd2b5` | `8236dbbb` | `enabled` false → true, `group` "V5_0" → "NONE", `tags` [] → ["CustomBossRoom"] | Yes |
| aaron jam 4_4 P6_M58 - flat ground barba room | `b2372a82` | `b2ee0a2c` | `boss` "PALACE_DEFAULT" → "BARBA", `group` "V5_0" → "NONE", `tags` [] → ["CustomBossRoom"] | No |
| aaronRoomJam M9 | `302277a5` | `752f1b72` | `tags` ["NotSGL"] → [] | Yes |
| aaronRoomJam M9 (Remix) | `21164848` | `c8c386f5` | `overrides` null → "aaronRoomJam M9" | Yes |
| benthicKing M15 | `fb8dd7c2` | `e75346e9` | `tags` ["NotSGL"] → [] | Yes |
| benthicKing M15 (Clarification) | `35685211` | `c58ca083` | `overrides` null → "benthicKing M15" | Yes |
| benthicKing M17 | `80788dd3` | `72962d8c` | `tags` ["NotSGL"] → [] | Yes |
| benthicKing M17 (Edit) | `46ab61a7` | `2d492633` | `overrides` null → "benthicKing M17" | Yes |
| benthicKing M2 | `1354d0c4` | `edf835fb` | `tags` ["NotSGL"] → [] | Yes |
| benthicKing M2 (Remix) | `82fe6528` | `afa4cf85` | `overrides` null → "benthicKing M2" | Yes |
| benthicKing M38 | `b646e880` | `a73fc35b` | `tags` ["NotSGL"] → [] | Yes |
| benthicKing M38 (Remix) | `cd4b3920` | `6b767353` | `overrides` null → "benthicKing M38" | Yes |
| benthicKing M4 | `bbbb0a71` | `cf50592c` | `tags` ["NotSGL", "NoKeyTransform"] → ["NoKeyTransform"] | Yes |
| benthicKing M4 (Edit) | `9420db3b` | `95ffcc8e` | `overrides` null → "benthicKing M4" | Yes |
| easternShadow M7 | `36f8bfa8` | `5254b63d` | `tags` ["Expert", "NotSGL"] → ["Expert"] | Yes |
| easternShadow M9 | `96692d5d` | `05a8d782` | `tags` ["NotSGL"] → [] | Yes |
| easternShadow M9 (Remix) | `106f725f` | `3523273f` | `overrides` null → "easternShadow M9" | Yes |
| eunosGpRooms M44 | `ca522925` | `6a7e4e9a` | `tags` ["NotSGL"] → [] | Yes |
| eunosGpRooms M44 (Remix) | `83ecd7dd` | `8cae033b` | `overrides` null → "eunosGpRooms M44" | Yes |
| eunosGpRooms M6 | `af33c6c4` | `d381d2f1` | `tags` ["Easy", "NotSGL"] → ["Easy"] | Yes |
| flippedGp M11 | `5c96aaa0` | `e053192f` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| flippedGp M18 | `6c548e3b` | `9b34c580` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| flippedGp M41 segmented room left side | `9abd31b9` | `823fa562` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| flippedGp M41 segmented room right side | `7f922027` | `8ca888ba` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| gtmNewgpRooms M11 | `4c72d359` | `c41b2f12` | `tags` ["NotSGL"] → [] | Yes |
| gtmNewgpRooms M11 v1 (Remix) | `898500e5` | `b24b2ab0` | `overrides` null → "gtmNewgpRooms M11" | Yes |
| gtmNewgpRooms M11 v2 (Remix) | `d97c8603` | `55ee360e` | `overrides` null → "gtmNewgpRooms M11" | Yes |
| gtmNewgpRooms M4 | `dfd369cc` | `108c21ef` | `tags` ["NotSGL"] → [] | Yes |
| gtmNewgpRooms M4 (Clarification) | `42cb0ef4` | `898456fe` | `overrides` null → "gtmNewgpRooms M4" | Yes |
| gtmOldgpRooms M41 | `5a1a4b58` | `445679d3` | `tags` ["NotSGL"] → [] | Yes |
| leftOpenItemRooms M13 | `0ac982fe` | `075fd1c0` | `boss` "REBONACK" → "HORSEHEAD" | Yes |
| leftOpenItemRooms M39 | `abbdc3f7` | `a85412b9` | `boss` "REBONACK" → "HORSEHEAD" | Yes |
| link7777RoomJam M11 | `d6b3ad7e` | `74c3290d` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| link7777RoomJam M18 | `a6290c6d` | `8533cfd2` | `tags` ["WalkthroughWall", "NotSGL"] → ["WalkthroughWall"] | Yes |
| link7777RoomJam M42 | `9454c79c` | `88dca795` | `tags` ["Expert", "NotSGL"] → ["Expert"] | Yes |
| link7777RoomJam M42 (Remix) | `ed093c49` | `2ef97522` | `overrides` null → "link7777RoomJam M42" | Yes |
| maxRoomJam 1 | `842900a4` | `d073e109` | `tags` ["NotSGL", "NoKeyTransform"] → ["NoKeyTransform"] | Yes |
| maxRoomJam 1 (Remix) | `ca758a64` | `1e5d97a6` | `overrides` null → "maxRoomJam 1" | Yes |
| rightOpenItemRooms M102 | `c8154ba1` | `41888bb8` | `tags` ["NotSGL"] → [] | Yes |
| rightOpenItemRooms M102 (Remix) | `9fe9706e` | `15e9f41e` | `overrides` null → "rightOpenItemRooms M102" | Yes |
| triforceOfCourage M39 | `cb55278f` | `c903a356` | `tags` ["NotSGL"] → [] | Yes |
| triforceOfCourageGP M31 | `9f8c7883` | `e5bb3c74` | `tags` ["Expert", "NotSGL"] → ["Expert"] | Yes |
| triforceOfCourageGP M40 | `ed155251` | `5ed2c786` | `tags` ["Expert", "NotSGL"] → ["Expert"] | Yes |
| triforceOfCourageGP M8 | `296f27e3` | `28adedbe` | `tags` ["NotSGL"] → [] | Yes |
| winterSolstice 1 M3 | `c136ef22` | `50cb2647` | `tags` ["LongDeadEnd", "NotSGL"] → ["LongDeadEnd"] | Yes |
| winterSolstice 1 M45 | `dd3665aa` | `506e81a5` | `tags` ["LongDeadEnd", "NotSGL"] → ["LongDeadEnd"] | Yes |
| winterSolstice M27 | `dcfc8e0f` | `2911bfe2` | `tags` ["NotSGL"] → [] | Yes |
| winterSolstice M30 | `499ee3e6` | `759a6ab7` | `tags` ["NotSGL"] → [] | Yes |
| winterSolstice M30 (Indoors/No Curtains) | `f96a9651` | `63098e28` | `overrides` null → "winterSolstice M30" | Yes |
| winterSolstice M49 | `468b6f07` | `fb778e46` | `tags` ["NotSGL"] → [] | Yes |
| z2oot Dark Link room - no cheese and dark link is invisible on over half the screen. Pretty much impossible. | `490da86e` | `51a3fb0a` | `boss` "REBONACK" → "DARK_LINK", `isBossRoom` false → true | No |

## New disabled SGL overrides

| Name | Removes |
| --- | --- |
| GP segmented drop/1up room left side DISABLE | GP segmented drop/1up room left side |
| GP segmented drop/1up room right side DISABLE | GP segmented drop/1up room right side |
| Reverse EON drop? DISABLE | Reverse EON drop? |
| Vanilla P5 M45 DISABLE | Vanilla P5 M45 |
| Vanilla P6 M37 DISABLE | Vanilla P6 M37 |
| Vanilla P6 M49 DISABLE | Vanilla P6 M49 |
| Vanilla P7 M11 DISABLE | Vanilla P7 M11 |
| Vanilla P7 M18 DISABLE | Vanilla P7 M18 |
| easternShadow M7 DISABLE | easternShadow M7 |
| eunosGpRooms M6 DISABLE | eunosGpRooms M6 |
| flippedGp M11 DISABLE | flippedGp M11 |
| flippedGp M18 DISABLE | flippedGp M18 |
| flippedGp M41 segmented room left side DISABLE | flippedGp M41 segmented room left side |
| flippedGp M41 segmented room right side DISABLE | flippedGp M41 segmented room right side |
| gtmOldgpRooms M41 DISABLE | gtmOldgpRooms M41 |
| link7777RoomJam M11 DISABLE | link7777RoomJam M11 |
| link7777RoomJam M18 DISABLE | link7777RoomJam M18 |
| triforceOfCourage M39 DISABLE | triforceOfCourage M39 |
| triforceOfCourageGP M8 DISABLE | triforceOfCourageGP M8 |
| winterSolstice 1 M3 DISABLE | winterSolstice 1 M3 |
| winterSolstice 1 M45 DISABLE | winterSolstice 1 M45 |
| winterSolstice M27 DISABLE | winterSolstice M27 |
| winterSolstice M49 DISABLE | winterSolstice M49 |

## Disabled source entries omitted from the build

- Battle at the big bridge - redesigned because of multiple wrong warps
- Black sky 3x3 ground blocks (Moas) (aaron jam 4_4 P4_M33)
- Bugged Exitless flippedGP room
- Connecting Room
- Digshake's old Duplicate vanilla barba room
- Elevator up left normal item room (formerly with walldoor)
- Fake staircase fairy item room.
- Intersecting Halves - Doesn't work, central elevator
- KEYKW - Disabled because the key door doesn't actually work, probably because it's on a page transition. But also the timewaste up top is too long in a not fun way.
- Key Room
- LavaPits (precision jumps over ground lava suck)
- Mystery duplicate vanilla boss room
- P1 Dripper Entrance
- P2 Dripper Entrance
- P3 Dripper Entrance
- P4 Dripper Entrance
- P6 Dripper Entrance
- Path of Needles (disabled because double drop doesn't work properly yet)
- aaron GP set 2 M12 - disabled too many clones of this room
- aaron GP set 2 M35 v2 (5)
- aaron GP set 2 M36
- aaron GP set 2 M38
- aaron GP set 2 M39
- aaron GP set 2 M41 - double segmented room, we could maybe just use the middle but you could climb the ceiling and side exit
- aaron GP set 2 M43 - double segmented room, we could maybe just use the middle but you could climb the ceiling and side exit
- aaron GP set 2 M50
- aaron GP set 2 M9 - disabled too many clones of this room
- aaron jam 4_4 P1_M5 (Disabled because hidden walls)
- aaron jam 4_4 P2_M17 (disabled because invisible walls)
- aaron jam 4_4 P2_M18
- aaron jam 4_4 P4_M16 - something broke on this, very broken
- aaron jam 4_4 P4_M18 - corrupted
- aaron jam 4_4 P5_M43 - Drop over lava and also block generators over lava suck
- aaron jam 4_4 P5_M56
- aaron jam 4_4 P5_M60 - Lava removed
- aaron jam 4_4 P6_M41 - Segmented drop room. Disabled for now because I have no clue if/how the logic can handle it. Revisit later
- aaron jam 4_4 P6_M50
- aaron jam 4_4 P6_M58 - flat ground barba room
- aaron jam 4_4 P6_M60 - invisible floor fairy required drop room
- cloud key dead end (original)
- crumbling bridges - Disabled because it's a mess with randomized enemies
- dashAndJumpOrFairyItemRoom
- down dead end troll with pbag (broken, but also not fun)
- downOpenItemRooms M5
- gtmNewgpRooms 1 M42
- gtmNewgpRooms 2 M42
- gtmNewgpRooms M15
- gtmNewgpRooms M22
- gtmNewgpRooms M49
- hiddenkeyroom
- island adventure fairy room - disabled due to negative feedback
- island adventure outdoor iron knuckle room
- up elevator dead end troll (broken, but also not fun)
- winterSolstice 2 M45
- winterSolstice M55
- winterSolsticeGP M42
- z2oot Dark Link room - no cheese and dark link is invisible on over half the screen. Pretty much impossible.
- z2oot Ganon's castle elevator troll - disabled because it can become actually impossible with shuffled enemies
- z2oot fire temple difficult path ground fire room
- z2oot shadow temple entrance (disabled for now because i'm not sure what the intention was)
- z2oot spirit temple bouncing block room
