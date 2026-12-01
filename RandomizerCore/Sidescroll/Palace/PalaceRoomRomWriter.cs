using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NLog;
using js65;
using Z2Randomizer.RandomizerCore.Enemy;

namespace Z2Randomizer.RandomizerCore.Sidescroll.Palace;

using Z2Randomizer.RandomizerCore.Sidescroll.Room;

internal static class PalaceRoomRomWriter
{
    private static readonly Logger logger = LogManager.GetCurrentClassLogger();

    private const byte OUTSIDE_ROOM_EXIT = 0b11111100;
    private const int ItemPresenceTableLength = 0x20;

    /// <summary>Emits room data and symbolic sideview pointers for the assembly linker.</summary>
    internal static AsmModule BuildRoomDataModule(IReadOnlyList<Palace> palaces, ROM rom, bool hardCarock)
    {
        SeparateItemRoomSideviews(palaces);
        var module = new AsmModule();
        var itemPresenceTables = new Dictionary<PalaceGrouping, byte[]>
        {
            [PalaceGrouping.Palace125] = rom.GetBytes(RomMap.PALACE_ITEM_PRESENCE_BITS_P125, ItemPresenceTableLength),
            [PalaceGrouping.Palace346] = rom.GetBytes(RomMap.PALACE_ITEM_PRESENCE_BITS_P346, ItemPresenceTableLength),
            [PalaceGrouping.PalaceGp] = rom.GetBytes(RomMap.PALACE_ITEM_PRESENCE_BITS_GP, ItemPresenceTableLength),
        };

        // Regular palaces share the enemy data region. Great Palace has its own.
        var normalRooms = palaces.Where(palace => palace.Number < 7).SelectMany(palace => palace.AllRooms);
        var greatPalaceRooms = palaces.Where(palace => palace.Number == 7).SelectMany(palace => palace.AllRooms);
        WriteRoomGroup(module, normalRooms, "Sideview_", Enemies.NormalPalaceEnemyAddr, itemPresenceTables, hardCarock);
        WriteRoomGroup(module, greatPalaceRooms, "SideviewGP_", Enemies.GPEnemyAddr, itemPresenceTables, hardCarock);

        module.Segment("PRG5");
        foreach (var (group, itemPresenceBits) in itemPresenceTables)
        {
            module.RomOrg(RomMap.GetPalaceItemPresenceBitsTable(group));
            module.Byt(itemPresenceBits);
        }

        return module;
    }

    private static void SeparateItemRoomSideviews(IReadOnlyList<Palace> palaces)
    {
        // Give item rooms distinct temporary collectables before deduplication.
        // Each room needs its own sideview so its final collectable can be written independently.
        int itemRoomIndex = 0;
        Collectable[] temporaryCollectables = Enum.GetValues<Collectable>().Where(item => !item.IsInternalUse() && !item.IsMinorItem()).ToArray();
        foreach (Palace palace in palaces)
        {
            foreach (Room itemRoom in palace.ItemRooms)
            {
                while (((Collectable)itemRoomIndex).IsMinorItem())
                {
                    itemRoomIndex++;
                }
                itemRoom.UpdateSideviewItem(temporaryCollectables[itemRoomIndex++]);
            }
        }
    }

    private static void WriteRoomGroup(AsmModule module, IEnumerable<Room> rooms, string labelPrefix, int enemyAddress,
        Dictionary<PalaceGrouping, byte[]> itemPresenceTables, bool hardCarock)
    {
        var sideviews = rooms.Where(room => room.Enabled)
            .GroupBy(room => room.SideView, new Util.StandardByteArrayEqualityComparer());
        int sideviewIndex = 0;
        foreach (var sharedSideview in sideviews)
        {
            string label = labelPrefix + sideviewIndex++;
            module.Segment(["PRG1C", "PRG1D"]);
            module.Reloc();
            module.Label(label);
            module.Byt(sharedSideview.Key);

            foreach (Room room in sharedSideview)
            {
                PalaceGrouping group = GetPalaceGroup(room);
                WriteSideviewPointer(module, group, room.Map, label);
                SetRoomItemPresenceBits(itemPresenceTables[group], room.Map, room.ItemPresenceBits[0]);
                room.PrepareEnemiesForPalace(hardCarock);
                WriteEnemies(module, group, room.Map, enemyAddress, room.NewEnemies);
                enemyAddress += room.NewEnemies.Length;
            }
        }
    }

    private static void WriteSideviewPointer(AsmModule module, PalaceGrouping group, byte map, string label)
    {
        module.Segment(group == PalaceGrouping.PalaceGp ? "PRG5" : "PRG4");
        module.RomOrg(RomMap.GetPalaceSideviewPointerAddress(group, map));
        module.Word(AsmModule.Symbol(label));
    }

    private static void SetRoomItemPresenceBits(byte[] table, byte map, byte itemPresenceBits)
    {
        // Each table byte holds the even map in its upper nibble and the odd map in its lower nibble.
        int index = map / 2;
        table[index] = map % 2 == 0
            ? (byte)((table[index] & 0x0F) | (itemPresenceBits << 4))
            : (byte)((table[index] & 0xF0) | itemPresenceBits);
    }

    private static void WriteEnemies(AsmModule module, PalaceGrouping group, byte map, int enemyAddress, byte[] enemies)
    {
        int table = group switch
        {
            PalaceGrouping.Palace125 => Enemies.Palace125EnemyPtr,
            PalaceGrouping.Palace346 => Enemies.Palace346EnemyPtr,
            PalaceGrouping.PalaceGp => Enemies.GPEnemyPtr,
            _ => throw new ArgumentOutOfRangeException(nameof(group), group, null),
        };
        int pointerBase = group == PalaceGrouping.PalaceGp
            ? RomMap.VANILLA_GP_ENEMY_POINTER_BASE
            : RomMap.VANILLA_PALACE_ENEMY_POINTER_BASE;

        module.RomOrg(table + map * 2);
        module.Word((ushort)(enemyAddress - pointerBase));
        module.RomOrg(enemyAddress);
        module.Byt(enemies);
    }

    /// <summary>Writes the final room graph to the connection tables during ROM finalization.</summary>
    internal static void WriteConnections(IReadOnlyList<Room> rooms, ROM rom)
    {
        foreach (Room room in rooms)
        {
            int address = RomMap.GetPalaceConnectionAddress(GetPalaceGroup(room), room.Map);
            rom.Put(address, EncodeConnections(room));
        }
    }

    private static byte[] EncodeConnections(Room room)
    {
        byte leftByte = (byte)(room.Left == null ? OUTSIDE_ROOM_EXIT : (room.Left.Map * 4 + 3));
        byte downByte = (byte)(room.Down == null ? OUTSIDE_ROOM_EXIT : (room.Down.Map * 4));
        byte upByte = (byte)(room.Up == null ? OUTSIDE_ROOM_EXIT : (room.Up.Map * 4));
        byte rightByte = (byte)(room.Right == null ? OUTSIDE_ROOM_EXIT : (room.Right.Map * 4));
        int pageCount = ((room.SideView[1] & 0b01100000) >> 5) + 1;

        //if the up/down exit is an elevator type, go to the page the elevator is on on that screen
        if (room.Down?.ElevatorScreen >= 0)
        {
            downByte = (byte)(downByte + room.Down.ElevatorScreen);
        }
        if (room.Up?.ElevatorScreen >= 0)
        {
            upByte = (byte)(upByte + room.Up.ElevatorScreen);
        }

        if (room.HasDroppableElevator)
        {
            byte? elevatorDropByte = null;
            if (room.Down?.ElevatorScreen == room.ElevatorScreen)
            {
                // best option: drop into the room below if the elevator screen is the same
                elevatorDropByte = downByte;
            }
            else if (room.HasUpExit || room.IsDropZone)
            {
                // 2nd best option: loop onto self
                elevatorDropByte = (byte)(room.Map * 4);
            }
            if (elevatorDropByte.HasValue)
            {
                switch (room.ElevatorScreen)
                {
                    case 0:
                        if (leftByte == OUTSIDE_ROOM_EXIT) { leftByte = elevatorDropByte.Value; }
                        break;
                    case 2:
                        if (upByte == OUTSIDE_ROOM_EXIT) { upByte = elevatorDropByte.Value; }
                        break;
                    case 3:
                        if (rightByte == OUTSIDE_ROOM_EXIT) { rightByte = elevatorDropByte.Value; }
                        break;
                }
            }
        }

        if (room.IsUpDownReversed)
        {
            (downByte, upByte) = (upByte, downByte);
        }

        //if the room on the left is a 2/3 page room, make the left exit go to the rightmost page in that room
        if (room.Left != null)
        {
            int leftPageCount = ((room.Left.SideView[1] & 0b01100000) >> 5) + 1;
            if (leftPageCount < 4)
            {
                leftByte -= (byte)(4 - leftPageCount);
            }
        }

        if (pageCount < 1)
        {
            throw new Exception("Palace rooms must have at least one page");
        }
        if (pageCount > 4)
        {
            throw new Exception("Palace rooms cannot have more than 4 pages");
        }

        // How the connection bytes work: Each byte can be
        // multipurpose, and you generally should only use them
        // for one of the things in each room.
        //
        // Byte 0, "left" can be:
        //   - The room to the left
        //   - A drop on the first page
        //
        // Byte 1, "down" can be:
        //   - If the room has an elevator going down: the room below
        //   - If the room is 2 pages long: the room to the right
        //   - A drop on the second page
        //
        // Byte 2, "up" can be:
        //   - If the room has an elevator going up: the room above
        //   - If the room is 3 pages long: the room to the right
        //   - A drop on the third page
        //
        // Byte 3, "right" can be:
        //   - If the room is 4 pages long: the room to the right
        //   - A drop on the fourth page
        if (pageCount == 2 && room.HasRightExit)
        {
            Debug.Assert(downByte == OUTSIDE_ROOM_EXIT);
            downByte = rightByte;
            rightByte = 0xFF;
        }
        else if (pageCount == 3 && room.HasRightExit)
        {
            Debug.Assert(upByte == OUTSIDE_ROOM_EXIT);
            upByte = rightByte;
            rightByte = 0xFF;
        }

        return [leftByte, downByte, upByte, rightByte];
    }

    /// <summary>Writes a final collectable using the sideview pointer resolved by the linker.</summary>
    internal static void WriteItemRoomCollectable(Room room, Collectable item, ROM rom)
    {
        int sideviewPtrAddr = RomMap.GetPalaceSideviewPointerAddress(GetPalaceGroup(room), room.Map);
        int sideviewNesPtr = rom.GetShort(sideviewPtrAddr + 1, sideviewPtrAddr);
        // Bank $1d follows $1c in the ROM, so $1c is the base for both expanded banks.
        // Pointers at $C000 and above are in fixed bank 7.
        int sideviewBank = sideviewNesPtr >= 0xC000 ? 0x7 : 0x1c;
        int sideviewRomPtr = NesPointer.ConvertNesPtrToPrgRomAddr(sideviewBank, sideviewNesPtr);

        byte sideviewLength = rom.GetByte(sideviewRomPtr);
        int offset = 4;

        do
        {
            int yPos = rom.GetByte(sideviewRomPtr + offset++);
            yPos = (byte)(yPos & 0xF0);
            yPos = (byte)(yPos >> 4);
            int byte2 = rom.GetByte(sideviewRomPtr + offset++);

            if (yPos >= 13 || byte2 != 0x0F) continue;
            int byte3 = rom.GetByte(sideviewRomPtr + offset++);

            if (((Collectable)byte3).IsMinorItem()) continue;
            rom.Put(sideviewRomPtr + offset - 1, item.GetROMCollectableIndex());
            return;
        } while (offset < sideviewLength);
        logger.Warn($"Could not write Collectable {item} to Item room {room.GetDebuggerDisplay()} in palace {room.FinalPalaceNumber}");
    }

    [Conditional("DEBUG")]
    internal static void AssertItemRoomsAreUnique(IReadOnlyList<Room> itemRooms, ROM rom)
    {
        var sideviewComparer = new Util.StandardByteArrayEqualityComparer();
        HashSet<byte[]> usedBytes = new(sideviewComparer);
        foreach (var room in itemRooms)
        {
            if (!usedBytes.Add(room.SideView))
            {
                Debug.Assert(false, "Item rooms share sideview bytes");
            }
        }

        HashSet<int> usedPtrs = new();
        foreach (var room in itemRooms)
        {
            int sideviewPtrAddr = RomMap.GetPalaceSideviewPointerAddress(GetPalaceGroup(room), room.Map);
            int sideviewNesPtr = rom.GetShort(sideviewPtrAddr + 1, sideviewPtrAddr);
            if (!usedPtrs.Add(sideviewNesPtr))
            {
                Debug.Assert(false, "Item rooms share a sideview pointer");
            }
        }
    }

    private static PalaceGrouping GetPalaceGroup(Room room) =>
        room.PalaceGroup ?? throw new ImpossibleException($"Room {room.Name} has no assigned palace group.");
}
