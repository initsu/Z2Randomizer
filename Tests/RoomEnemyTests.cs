using Desktop.Common;
using Z2Randomizer.RandomizerCore;
using Z2Randomizer.RandomizerCore.Enemy;
using Z2Randomizer.RandomizerCore.Sidescroll.Palace;

namespace Z2Randomizer.Tests;

[TestClass]
public class RoomEnemyTests
{
    [TestMethod]
    [DataRow(1, false)]
    [DataRow(1, true)]
    [DataRow(2, false)]
    [DataRow(2, true)]
    [DataRow(5, false)]
    [DataRow(5, true)]
    public void CompatiblePalacePreservesHorseheadItemRoomEnemyPositions(int palace, bool shuffled)
    {
        var room = CreateRoom(1, "0549047A60", hasBoss: true, hasItem: true);
        room.FinalPalaceNumber = palace;
        byte[] expected = shuffled ? [5, 0x39, 0x03, 0x6A, 0x60] : room.Enemies.ToArray();
        if (shuffled) { room.NewEnemies = expected.ToArray(); }

        WriteEnemies(room);

        CollectionAssert.AreEqual(expected, room.NewEnemies);
    }

    [TestMethod]
    [DataRow("leftOpenItemRooms M39", 1)]
    [DataRow("leftOpenItemRooms M39", 2)]
    [DataRow("leftOpenItemRooms M39", 5)]
    [DataRow("leftOpenItemRooms M13", 1)]
    [DataRow("leftOpenItemRooms M13", 2)]
    [DataRow("leftOpenItemRooms M13", 5)]
    public void BundledHorseheadItemRoomPreservesPositionInCompatiblePalaces(string name, int palace)
    {
        var definition = TestRoomFiles.LoadNonVanillaRooms().GetRoomByName(name);
        Assert.IsNotNull(definition);
        var room = new Room(definition) { FinalPalaceNumber = palace };
        Assert.AreEqual(Boss.HORSEHEAD, room.Boss);
        Assert.IsTrue(room.HasItem);
        var expected = room.Enemies.ToArray();

        WriteEnemies(room);

        CollectionAssert.AreEqual(expected, room.NewEnemies);
    }

    [TestMethod]
    [DataRow(3, "035A4A", false)]
    [DataRow(4, "037B62", true)]
    public void ExactPalaceMatchPreservesEnemyIdsAndPositions(int palaceNumber, string enemies, bool hardCarock)
    {
        var room = CreateRoom(palaceNumber, enemies);
        var expected = room.Enemies.ToArray();

        WriteEnemies(room, hardCarock);

        CollectionAssert.AreEqual(expected, room.NewEnemies);
    }

    [TestMethod]
    public void CrossPalaceRoomStillConvertsTheP125GeneratorToAP346Generator()
    {
        var room = CreateRoom(1, "035A4A");
        room.FinalPalaceNumber = 3;

        WriteEnemies(room);

        CollectionAssert.AreEqual(new byte[] { 3, 0x5A, 0x4F }, room.NewEnemies);
    }

    private static Room CreateRoom(int palaceNumber, string enemies, bool hasBoss = false, bool hasItem = false)
    {
        var room = new Room($$"""
            {
                "name":"Authored enemies", "author":"Test", "group":"CUSTOM", "palaceNumber":{{palaceNumber}},
                "connections":"00FCFC00", "sideviewData":"04600F08", "enemies":"{{enemies}}"
            }
            """) { Boss = hasBoss ? Boss.HORSEHEAD : Boss.NONE, HasItem = hasItem, FinalPalaceNumber = palaceNumber };
        return room;
    }

    private static void WriteEnemies(Room room, bool hardCarock = false)
    {
        using var assembler = new DesktopJsEngine();
        var module = assembler.Module();
        module.Segment("PRG4");
        int bytesWritten = room.UpdateEnemies(module, Enemies.NormalPalaceEnemyAddr, hardCarock);
        Assert.AreEqual(room.NewEnemies.Length, bytesWritten);
    }
}
