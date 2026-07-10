using System.Reflection;
using Z2Randomizer.RandomizerCore;
using Random = Z2Randomizer.RandomizerCore.Primitives.Random;

namespace Z2Randomizer.Tests;

[TestClass]
public class ResolvedPropertyNormalizationTests
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void NormalizationKeepsTheValidatedPalaceAllocation(bool shufflePalaces, bool shuffleOverworld)
    {
        var config = new RandomizerConfiguration
        {
            NormalPalaceStyle = PalaceStyle.SEQUENTIAL,
            ShufflePalaceItems = shufflePalaces,
            ShuffleOverworldItems = shuffleOverworld,
            PalaceItemRoomCount = PalaceItemRoomCount.RANDOM_INCLUDE_ZERO,
        };
        var normalize = typeof(RandomizerConfiguration).GetMethod("NormalizeProperties", BindingFlags.NonPublic | BindingFlags.Static)!;

        for (int seed = 0; seed < 16; seed++)
        {
            var props = config.Export(new Random(seed));
            var validatedAllocation = props.PalaceItemRoomCounts;
            Assert.IsTrue(props.HasEnoughSpaceToAllocateItems());

            normalize.Invoke(null, [props]);

            Assert.AreSame(validatedAllocation, props.PalaceItemRoomCounts,
                "Normalization must retain the allocation that already passed capacity validation");
            Assert.IsTrue(props.HasEnoughSpaceToAllocateItems());
        }
    }

    [TestMethod]
    public void RandomParentDependenciesStillUseTheirResolvedValues()
    {
        var config = new RandomizerConfiguration
        {
            ShuffleEncounters = null,
            AllowUnsafePathEncounters = true,
            IncludeLavaInEncounterShuffle = true,
            ShuffleOverworldEnemies = null,
            ShufflePalaceEnemies = null,
            MixLargeAndSmallEnemies = true,
            PalacesCanSwapContinents = null,
            ShuffleGP = true,
            NormalPalaceStyle = PalaceStyle.SEQUENTIAL,
            EastBiome = Biome.VANILLA_SHUFFLE,
            HidePalace = null,
            HideKasuto = null,
            ShuffleWhichLocationIsHidden = true,
        };
        var encounterOutcomes = new HashSet<bool>();
        var enemyOutcomes = new HashSet<bool>();
        var palaceSwapOutcomes = new HashSet<bool>();
        var hiddenLocationOutcomes = new HashSet<bool>();

        for (int seed = 0; seed < 64; seed++)
        {
            var props = config.Export(new Random(seed));
            bool anyEnemiesShuffled = props.ShuffleOverworldEnemies || props.ShufflePalaceEnemies;
            bool anyHiddenLocation = props.HiddenPalace || props.HiddenKasuto;
            Assert.AreEqual(props.ShuffleEncounters, props.AllowPathEnemies);
            Assert.AreEqual(props.ShuffleEncounters, props.IncludeLavaInEncounterShuffle);
            Assert.AreEqual(anyEnemiesShuffled, props.MixLargeAndSmallEnemies);
            Assert.AreEqual(props.PalacesCanSwapContinent, props.P7shuffle);
            Assert.AreEqual(anyHiddenLocation, props.ShuffleHidden);
            encounterOutcomes.Add(props.ShuffleEncounters);
            enemyOutcomes.Add(anyEnemiesShuffled);
            palaceSwapOutcomes.Add(props.PalacesCanSwapContinent);
            hiddenLocationOutcomes.Add(anyHiddenLocation);
        }

        Assert.HasCount(2, encounterOutcomes);
        Assert.HasCount(2, enemyOutcomes);
        Assert.HasCount(2, palaceSwapOutcomes);
        Assert.HasCount(2, hiddenLocationOutcomes);
    }

    [TestMethod]
    public void VanillaWorldAndStartingItemRestrictionsStillApply()
    {
        var config = new RandomizerConfiguration
        {
            NormalPalaceStyle = PalaceStyle.SEQUENTIAL,
            GpStyle = PalaceStyle.VANILLA,
            ThunderbirdLogic = ThunderbirdLogic.REMOVE,
            EastBiome = Biome.VANILLA,
            HidePalace = true,
            HideKasuto = true,
            ShuffleWhichLocationIsHidden = true,
            WestBiome = Biome.VANILLA,
            GenerateBaguWoods = true,
            RemoveSpellItems = true,
            EnableSpellItemHints = true,
        };

        var props = config.Export(new Random(42));

        Assert.AreEqual(ThunderbirdLogic.REQUIRED_ON_PATH, props.ThunderbirdLogic);
        Assert.IsFalse(props.ShuffleHidden);
        Assert.IsFalse(props.BagusWoods);
        Assert.IsTrue(props.StartWithSpellItems);
        Assert.IsFalse(props.SpellItemHints);
    }

    [TestMethod]
    public void RandomThunderbirdLogicResolvesToEachConcreteOption()
    {
        var config = new RandomizerConfiguration
        {
            GpStyle = PalaceStyle.RECONSTRUCTED,
            ThunderbirdLogic = ThunderbirdLogic.RANDOM,
        };
        var outcomes = new HashSet<ThunderbirdLogic>();

        for (int seed = 0; seed < 64; seed++)
        {
            outcomes.Add(config.Export(new Random(seed)).ThunderbirdLogic);
        }

        CollectionAssert.AreEquivalent(new[]
        {
            ThunderbirdLogic.REQUIRED_ON_PATH, ThunderbirdLogic.ANYWHERE,
            ThunderbirdLogic.REQUIRED_UNLOCK, ThunderbirdLogic.REMOVE,
        }, outcomes.ToArray());
    }

    [TestMethod]
    [DataRow(ThunderbirdLogic.REQUIRED_ON_PATH)]
    [DataRow(ThunderbirdLogic.ANYWHERE)]
    [DataRow(ThunderbirdLogic.REQUIRED_UNLOCK)]
    [DataRow(ThunderbirdLogic.REMOVE)]
    [DataRow(ThunderbirdLogic.RANDOM)]
    public void ThunderbirdLogicRoundTripsWhenGreatPalaceIsShuffled(ThunderbirdLogic logic)
    {
        var config = new RandomizerConfiguration { GpStyle = PalaceStyle.SHUFFLED, ThunderbirdLogic = logic };

        var decoded = new RandomizerConfiguration(config.SerializeFlags());

        Assert.AreEqual(logic, decoded.ThunderbirdLogic);
    }

    [TestMethod]
    public void VanillaGreatPalaceIgnoresTheHiddenThunderbirdSetting()
    {
        var config = new RandomizerConfiguration
        {
            NormalPalaceStyle = PalaceStyle.SEQUENTIAL,
            GpStyle = PalaceStyle.VANILLA,
            ThunderbirdLogic = ThunderbirdLogic.RANDOM,
        };
        var decoded = new RandomizerConfiguration(config.SerializeFlags());
        var originalRandom = new Random(42);
        var decodedRandom = new Random(42);

        Assert.AreEqual(ThunderbirdLogic.REQUIRED_ON_PATH, decoded.ThunderbirdLogic);
        Assert.AreEqual(ThunderbirdLogic.REQUIRED_ON_PATH, config.Export(originalRandom).ThunderbirdLogic);
        Assert.AreEqual(ThunderbirdLogic.REQUIRED_ON_PATH, decoded.Export(decodedRandom).ThunderbirdLogic);
        Assert.AreEqual(decodedRandom.Next(), originalRandom.Next());
    }
}
