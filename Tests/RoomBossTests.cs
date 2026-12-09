using System.Text.Json;
using Z2Randomizer.RandomizerCore.Sidescroll;
using Z2Randomizer.RandomizerCore.Sidescroll.Palace;

namespace Z2Randomizer.Tests;

[TestClass]
public class RoomBossTests
{
    private const string BaseYaml = """
        name: Boss metadata
        author: Test
        palaceNumber: null
        connections: "00FCFC00"
        sideviewData: "04600F08"
        enemies: "01"
        """;

    [TestMethod]
    public void BossValuesRoundTripThroughJsonYamlAndCopying()
    {
        foreach (var boss in Enum.GetValues<Boss>())
        {
            var room = Read(BaseYaml + $"\nboss: {boss}");
            var copy = new Room(room);
            var json = room.Serialize();
            var roundTripped = new Room(json);
            Assert.AreEqual(boss, room.Boss);
            Assert.AreEqual(boss, copy.Boss);
            Assert.AreEqual(boss, roundTripped.Boss);
            Assert.AreEqual(room.GetDeterministicHash(), copy.GetDeterministicHash());
            Assert.AreEqual(room.GetDeterministicHash(), roundTripped.GetDeterministicHash());
            using var document = JsonDocument.Parse(json);
            Assert.AreEqual(boss.ToString(), document.RootElement.GetProperty("boss").GetString());
            Assert.IsFalse(document.RootElement.TryGetProperty("hasBoss", out _));
            Assert.IsFalse(document.RootElement.TryGetProperty("isThunderBirdRoom", out _));
        }
    }

    [TestMethod]
    [DataRow("", Boss.HORSEHEAD)]
    [DataRow("boss: NONE", Boss.NONE)]
    [DataRow("boss: THUNDERBIRD", Boss.THUNDERBIRD)]
    public void OverrideInheritsOrExplicitlyReplacesBoss(string field, Boss expected)
    {
        var inputs = new List<RoomValidationInput>();
        var diagnostics = new List<RoomDiagnostic>();
        RoomFileReader.Read([
            ("original.yaml", BaseYaml + "\nboss: HORSEHEAD"),
            ("variant.yaml", "name: Variant\noverrides: Boss metadata\n" + field),
        ], inputs, diagnostics);
        Assert.IsEmpty(diagnostics, string.Join(Environment.NewLine, diagnostics));
        Assert.AreEqual(expected, inputs.Single(input => input.Room.Name == "Variant").Room.Boss);
    }

    [TestMethod]
    [DataRow(null, false, false, false, Boss.NONE)]
    [DataRow(null, true, true, false, Boss.PALACE_DEFAULT)]
    [DataRow(1, true, true, false, Boss.HORSEHEAD)]
    [DataRow(2, true, true, false, Boss.HELMETHEAD)]
    [DataRow(3, true, true, false, Boss.REBONACK)]
    [DataRow(4, true, true, false, Boss.CAROCK)]
    [DataRow(5, true, true, false, Boss.GOOMA)]
    [DataRow(6, true, true, false, Boss.BARBA)]
    [DataRow(7, true, true, false, Boss.DARK_LINK)]
    [DataRow(null, true, false, false, Boss.REBONACK)]
    [DataRow(1, true, false, false, Boss.HORSEHEAD)]
    [DataRow(7, true, false, true, Boss.THUNDERBIRD)]
    [DataRow(7, false, false, true, Boss.THUNDERBIRD)]
    public void LegacyBossFlagsAreTranslated(int? palace, bool hasBoss, bool finalRoom, bool thunderbird, Boss expected)
    {
        string yaml = BaseYaml.Replace("palaceNumber: null", $"palaceNumber: {palace?.ToString() ?? "null"}", StringComparison.Ordinal)
            + $"\nhasBoss: {hasBoss.ToString().ToLowerInvariant()}"
            + $"\nisBossRoom: {finalRoom.ToString().ToLowerInvariant()}"
            + $"\nisThunderBirdRoom: {thunderbird.ToString().ToLowerInvariant()}";
        Assert.AreEqual(expected, Read(yaml).Boss);
    }

    [TestMethod]
    public void MixingBossWithLegacyFlagsIsRejected()
    {
        var inputs = new List<RoomValidationInput>();
        var diagnostics = new List<RoomDiagnostic>();
        RoomFileReader.Read("mixed.yaml", BaseYaml + "\nboss: HORSEHEAD\nhasBoss: true", inputs, diagnostics);
        Assert.IsEmpty(inputs);
        Assert.IsTrue(diagnostics.Any(diagnostic => diagnostic.Severity == RoomDiagnosticSeverity.Error));
    }

    [TestMethod]
    public void UndefinedNumericBossProducesAValidationError()
    {
        var room = Read(BaseYaml);
        room.Boss = (Boss)999;
        Assert.IsTrue(RoomValidator.Validate([new(room, "invalid.yaml")])
            .Any(diagnostic => diagnostic.Id == "InvalidBoss" && diagnostic.Severity == RoomDiagnosticSeverity.Error));
    }

    [TestMethod]
    public void OmittedBossMeansNoneAndIsIndependentOfFinalRoomRole()
    {
        var room = Read(BaseYaml + "\nisBossRoom: true");
        Assert.AreEqual(Boss.NONE, room.Boss);
        Assert.IsTrue(room.IsBossRoom);
        room.Boss = Boss.PALACE_DEFAULT;
        Assert.IsTrue(room.IsBossRoom);
    }

    [TestMethod]
    [DataRow(Boss.NONE, new int[] { 1, 2, 3, 4, 5, 6 })]
    [DataRow(Boss.HORSEHEAD, new int[] { 1, 2, 5 })]
    [DataRow(Boss.HELMETHEAD, new int[] { 1, 2, 5 })]
    [DataRow(Boss.REBONACK, new int[] { 3, 4, 6 })]
    [DataRow(Boss.BARBA, new int[] { 6 })]
    [DataRow(Boss.THUNDERBIRD, new int[] { 7 })]
    public void MinibossEligibilityStaysWithinCompatiblePalaces(Boss boss, int[] expected)
    {
        var room = new Room
        {
            Boss = boss,
            SourcePalaceNumber = boss == Boss.THUNDERBIRD ? 7 : null,
        };
        var eligible = Enumerable.Range(1, 7).Where(room.InPoolForPalace).ToArray();
        CollectionAssert.AreEqual(expected, eligible);
    }

    [TestMethod]
    [DataRow(Boss.GOOMA)]
    [DataRow(Boss.CAROCK)]
    [DataRow(Boss.PALACE_DEFAULT)]
    [DataRow(Boss.DARK_LINK)]
    public void FinalBossOnlyValuesAreRejectedInMinibossRooms(Boss boss)
    {
        var room = new Room { Boss = boss };
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => room.InPoolForPalace(1));
    }

    [TestMethod]
    public void ExplicitPalaceNumberStillRestrictsAMinibossWithinItsGroup()
    {
        var room = new Room { Boss = Boss.HORSEHEAD, SourcePalaceNumber = 1 };
        CollectionAssert.AreEqual(new[] { 1 }, Enumerable.Range(1, 7).Where(room.InPoolForPalace).ToArray());
    }

    [TestMethod]
    public void FinalBossRoomsKeepTheirExistingPalaceRestrictions()
    {
        var generic = new Room { Boss = Boss.PALACE_DEFAULT, IsBossRoom = true };
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Enumerable.Range(1, 7).Where(generic.InPoolForPalace).ToArray());
        var gooma = new Room { Boss = Boss.GOOMA, IsBossRoom = true, SourcePalaceNumber = 5 };
        CollectionAssert.AreEqual(new[] { 5 }, Enumerable.Range(1, 7).Where(gooma.InPoolForPalace).ToArray());
    }

    private static Room Read(string yaml)
    {
        var inputs = new List<RoomValidationInput>();
        var diagnostics = new List<RoomDiagnostic>();
        RoomFileReader.Read("room.yaml", yaml, inputs, diagnostics);
        Assert.IsEmpty(diagnostics, string.Join(Environment.NewLine, diagnostics));
        return inputs.Single().Room;
    }
}
