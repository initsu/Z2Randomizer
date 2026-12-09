using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Z2Randomizer.RandomizerCore.Sidescroll.Palace;

namespace Z2Randomizer.RandomizerCore.Sidescroll;

/// <summary>
/// Shared room-file rules for runtime loading and bundled-room aggregation.
/// </summary>
/// <remarks>
/// Centralizes defaults, field lookup, required-field checks, and conversion of
/// supported YAML forms and override aliases to the JSON names consumed by Room.
/// The aggregation tool compiles this source directly, allowing it to apply the
/// same rules while preserving authored definitions and vanilla ROM references.
///
/// These methods inspect raw fields before Room deserialization derives exits.
/// Field presence is preserved so inheritance can distinguish an omitted value
/// from an explicitly supplied default. RoomFileReader resolves inheritance and
/// ROM references, and RoomValidator checks the resulting room data.
/// </remarks>
internal static class RoomDefinitionFields
{
    internal const byte DefaultItemBits = 0xF;
    internal const int DefaultElevatorScreen = -1;
    internal const bool DefaultEnabled = true;
    internal const RoomGroup DefaultGroup = RoomGroup.NONE;
    internal const Boss DefaultBoss = Boss.NONE;
    internal const int DefaultPriority = 0;
    internal const string DefaultDuplicateGroup = "";

    // These are the values the Room loader restores when a bundled field is absent.
    // Vanilla item bits can come from the ROM.
    /// <summary>Checks whether omitting a field would restore its normal Room default.</summary>
    /// <remarks>
    /// Aggregation uses this to omit redundant fields. Override definitions retain
    /// explicit defaults so inherited values can be replaced.
    /// </remarks>
    internal static bool IsDefaultValue(string field, JsonElement value, bool vanilla) =>
        field.ToLowerInvariant() switch
        {
            "enabled" => value.ValueKind == (DefaultEnabled ? JsonValueKind.True : JsonValueKind.False),
            "bitmask" => !vanilla && value.ValueKind == JsonValueKind.String &&
                string.Equals(value.GetString(), DefaultItemBits.ToString("X2"), StringComparison.OrdinalIgnoreCase),
            "group" => value.ValueKind switch
            {
                JsonValueKind.String => string.Equals(value.GetString(), DefaultGroup.ToString(), StringComparison.OrdinalIgnoreCase),
                JsonValueKind.Number => value.TryGetInt32(out int group) && group == (int)DefaultGroup,
                _ => false,
            },
            "elevatorscreen" => value.ValueKind == JsonValueKind.Number &&
                value.TryGetInt32(out int screen) && screen == DefaultElevatorScreen,
            "boss" => value.ValueKind switch
            {
                JsonValueKind.String => string.Equals(value.GetString(), DefaultBoss.ToString(), StringComparison.OrdinalIgnoreCase),
                JsonValueKind.Number => value.TryGetInt32(out int boss) && boss == (int)DefaultBoss,
                _ => false,
            },
            "hasdrop" or "hasdroppableelevator" or "hasitem" or "isbossroom" or "isdropzone" or
                "isentrance" or "isstub" or "isupdownreversed" => value.ValueKind == JsonValueKind.False,
            "linkedroomname" or "overrides" or "mirrorsideviewdata" or "map" =>
                value.ValueKind == JsonValueKind.Null,
            "requirements" or "mariorequirements" or "suppresswarning" or "tags" =>
                value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 0,
            "duplicategroup" => value.ValueKind == JsonValueKind.String && value.GetString() == DefaultDuplicateGroup,
            "priority" => value.ValueKind == JsonValueKind.Number &&
                value.TryGetInt32(out int priority) && priority == DefaultPriority,
            _ => false,
        };

    /// <summary>Indexes an object's fields case-insensitively and rejects duplicate names.</summary>
    /// <remarks>The returned elements share the input element's document lifetime.</remarks>
    internal static Dictionary<string, JsonElement> Read(JsonElement definition)
    {
        if (definition.ValueKind != JsonValueKind.Object) { throw new FormatException("Expected a room object."); }
        var fields = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in definition.EnumerateObject())
        {
            if (!fields.TryAdd(property.Name, property.Value)) { throw new FormatException($"Duplicate room field '{property.Name}'."); }
        }
        return fields;
    }

    /// <summary>Reads the group, using the caller's default only when the field is omitted.</summary>
    internal static bool IsVanilla(Dictionary<string, JsonElement> fields, RoomGroup? defaultGroup = null)
    {
        var group = fields.GetValueOrDefault("group");
        return group.ValueKind switch
        {
            JsonValueKind.String => string.Equals(group.GetString(), nameof(RoomGroup.VANILLA), StringComparison.OrdinalIgnoreCase),
            JsonValueKind.Number => group.TryGetInt32(out int value) && value == (int)RoomGroup.VANILLA,
            JsonValueKind.Undefined => defaultGroup == RoomGroup.VANILLA,
            _ => false,
        };
    }

    /// <summary>Reads the pool restriction. Null allows sharing across regular palaces.</summary>
    internal static int? ReadPalaceNumber(Dictionary<string, JsonElement> fields)
    {
        var value = fields.GetValueOrDefault("palaceNumber");
        if (value.ValueKind == JsonValueKind.Null) { return null; }
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number is >= 1 and <= 7)
        {
            return number;
        }

        throw new FormatException("Room needs a palaceNumber field. Use null for a shared regular-palace room or a number from 1–7.");
    }

    /// <summary>Reads the required vanilla ROM source palace.</summary>
    internal static int ReadVanillaPalaceNumber(Dictionary<string, JsonElement> fields)
    {
        var value = fields.GetValueOrDefault("vanillaPalaceNumber");
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number is >= 1 and <= 7)
        {
            return number;
        }

        throw new FormatException("A vanilla room needs its vanillaPalaceNumber (1–7).");
    }

    /// <summary>Returns the target name when overrides contains a string.</summary>
    internal static string? OverrideTarget(Dictionary<string, JsonElement> fields) =>
        fields.GetValueOrDefault("overrides") is { ValueKind: JsonValueKind.String } target ? target.GetString() : null;

    /// <summary>Checks the required name, author, sideview data, and enemy fields.</summary>
    /// <remarks>
    /// Vanilla definitions may leave their byte data for ROM lookup. Callers check
    /// palaceNumber and connections separately and resolve inherited fields before
    /// applying this check to an override.
    /// </remarks>
    internal static void CheckRequired(Dictionary<string, JsonElement> fields, bool vanilla)
    {
        if (fields.GetValueOrDefault("name") is not { ValueKind: JsonValueKind.String } name ||
            string.IsNullOrWhiteSpace(name.GetString()))
        {
            throw new FormatException("Room needs a name.");
        }
        // Some existing rooms have no credited author and use an explicit empty string.
        if (fields.GetValueOrDefault("author").ValueKind != JsonValueKind.String)
        {
            throw new FormatException("Room needs an author field.");
        }
        CheckData("sideviewData");
        CheckData("enemies");

        void CheckData(string field)
        {
            var value = fields.GetValueOrDefault(field);
            if (vanilla && value.ValueKind == JsonValueKind.Undefined) { return; }
            if (value.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(value.GetString()))
            {
                throw new FormatException($"Room needs a {field} hexadecimal string.");
            }
        }
    }

    /// <summary>
    /// Converts legacy boss flags, YAML connection masks, itembits, and the
    /// override sideview alias to boss, connections, bitmask, and sideviewData.
    /// </summary>
    /// <returns>An editable copy when conversion is needed, or null to reuse the input.</returns>
    /// <remarks>
    /// Preserves the input and omitted fields. The connection-mask flag lets the
    /// caller reject mask syntax for vanilla rooms, which use destination bytes.
    /// </remarks>
    internal static JsonObject? Normalize(JsonElement definition, Dictionary<string, JsonElement> fields, bool fromYaml, out bool usesConnectionMask)
    {
        JsonObject? normalized = null;
        JsonObject Normalize() => normalized ??= ParseObject(definition);
        // The checksum-pinned CustomRooms.json and older loose files still use these flags.
        if (fields.ContainsKey("hasBoss") || fields.ContainsKey("isThunderBirdRoom"))
        {
            if (fields.ContainsKey("boss")) { throw new FormatException("Specify boss instead of hasBoss/isThunderBirdRoom, not both."); }
            var room = Normalize();
            room["boss"] = ReadLegacyBoss(fields).ToString();
            room.Remove("hasBoss");
            room.Remove("isThunderBirdRoom");
        }
        var connections = fields.GetValueOrDefault("connections");
        usesConnectionMask = fromYaml && (connections.ValueKind == JsonValueKind.Number ||
            (connections.ValueKind == JsonValueKind.String && connections.GetString()!.StartsWith("0b", StringComparison.Ordinal)));
        if (usesConnectionMask)
        {
            byte mask = ReadFourBits(connections, "connections");
            var exits = new byte[4];
            for (int index = 0; index < exits.Length; index++)
            {
                exits[index] = (mask & (0b1000 >> index)) == 0 ? (byte)0xFC : (byte)0x00;
            }
            Normalize()["connections"] = Convert.ToHexString(exits);
        }
        bool hasOverride = OverrideTarget(fields) != null;
        if (hasOverride && fields.ContainsKey("sideview"))
        {
            if (fields.ContainsKey("sideviewData")) { throw new FormatException("Specify sideview or sideviewData once per room."); }
            var room = Normalize();
            room["sideviewData"] = room["sideview"]?.DeepClone();
            room.Remove("sideview");
        }
        if ((fromYaml || hasOverride) && fields.TryGetValue("itembits", out var itemBits))
        {
            if (fields.ContainsKey("bitmask")) { throw new FormatException("Specify itembits or bitmask once per room."); }
            Normalize().Remove("itembits");
            Normalize()["bitmask"] = ReadFourBits(itemBits, "itembits").ToString("X2");
        }
        return normalized;
    }

    /// <summary>Converts the former boss flags while retaining generic final-boss definitions.</summary>
    private static Boss ReadLegacyBoss(Dictionary<string, JsonElement> fields)
    {
        bool ReadFlag(string field) => fields.GetValueOrDefault(field).ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.False => false,
            JsonValueKind.True => true,
            _ => throw new FormatException($"{field} must be true or false."),
        };

        if (ReadFlag("isThunderBirdRoom")) { return Boss.THUNDERBIRD; }
        if (!ReadFlag("hasBoss")) { return Boss.NONE; }
        var palace = fields.GetValueOrDefault(IsVanilla(fields) ? "vanillaPalaceNumber" : "palaceNumber");
        int? source = palace.ValueKind == JsonValueKind.Number && palace.TryGetInt32(out int number) ? number : null;
        if (!ReadFlag("isBossRoom"))
        {
            // Legacy shared miniboss rooms contain the Rebonack/Horsehead enemy ID.
            if (source is 1 or 2 or 5) { return Boss.HORSEHEAD; }
            return Boss.REBONACK;
        }
        return source switch
        {
            1 => Boss.HORSEHEAD,
            2 => Boss.HELMETHEAD,
            3 => Boss.REBONACK,
            4 => Boss.CAROCK,
            5 => Boss.GOOMA,
            6 => Boss.BARBA,
            7 => Boss.DARK_LINK,
            _ => Boss.PALACE_DEFAULT,
        };
    }

    /// <summary>Creates an editable copy with case-insensitive field lookup.</summary>
    internal static JsonObject ParseObject(JsonElement definition) =>
        JsonNode.Parse(definition.GetRawText(), new JsonNodeOptions { PropertyNameCaseInsensitive = true })!.AsObject();

    private static byte ReadFourBits(JsonElement value, string field)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetByte(out byte bits) && bits <= 0xF)
        {
            return bits;
        }
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { Length: 6 } binary &&
            binary.StartsWith("0b", StringComparison.Ordinal))
        {
            byte mask = 0;
            foreach (char digit in binary.AsSpan(2))
            {
                if (digit is not ('0' or '1')) { throw InvalidMask(); }
                mask = (byte)((mask << 1) | (digit - '0'));
            }
            return mask;
        }
        throw InvalidMask();

        FormatException InvalidMask() => new($"{field} must be a four-bit mask written as 0b0000 through 0b1111 or an integer from 0 to 15.");
    }
}
