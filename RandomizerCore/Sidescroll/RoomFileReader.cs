using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using YamlDotNet.Core;
using Z2Randomizer.RandomizerCore.Sidescroll.Palace;

namespace Z2Randomizer.RandomizerCore.Sidescroll;

/// <summary>File contents, source ROM, and default group used to read their definitions.</summary>
/// <remarks>IsBundled routes this file's rooms to the bundled output collection when supplied.</remarks>
internal sealed record RoomFileInput(string Filename, string Content, VanillaRoomData? VanillaRoomData,
    RoomGroup? DefaultGroup = null, bool IsBundled = false);

/// <summary>
/// Loads room definitions from supplied JSON/YAML contents, resolves inheritance
/// and vanilla ROM references, and constructs rooms with source locations.
/// </summary>
/// <remarks>
/// Reading has two passes. First, parse and normalize all supplied definitions
/// while retaining omitted fields and their file/array locations. Then resolve
/// named override targets across those definitions and the optional catalogue.
/// This allows a target to appear later in the input or in another supplied file.
///
/// Successful rooms and diagnostics are appended to the caller's collections.
/// File and definition errors are reported while independent definitions continue.
/// Callers inspect diagnostics before publishing the result and use RoomValidator
/// for layout, duplicate-name, and linked-room checks.
///
/// The reader resolves inherited field values. The overriding definition uses
/// its own group or the file default and keeps the base's palaceNumber.
/// RoomPool subsequently applies pool settings, selects overrides, and removes
/// their bases from the pool.
/// </remarks>
public static class RoomFileReader
{
    private enum RoomFileFormat { Unsupported, Json, Yaml }

    private static RoomFileFormat GetFormat(string filename) => Path.GetExtension(filename).ToLowerInvariant() switch
    {
        ".json" => RoomFileFormat.Json,
        ".yaml" or ".yml" => RoomFileFormat.Yaml,
        _ => RoomFileFormat.Unsupported,
    };

    /// <summary>Recognizes .json, .yaml, and .yml extensions case-insensitively.</summary>
    public static bool IsSupported(string filename) => GetFormat(filename) != RoomFileFormat.Unsupported;

    /// <summary>Reads one file using its extension to select the parser.</summary>
    /// <remarks>
    /// Override targets must be in this file. Use the multi-file overload when
    /// targets span files or come from an existing catalogue.
    /// </remarks>
    public static void Read(string filename, string content, ICollection<RoomValidationInput> rooms,
        ICollection<RoomDiagnostic> diagnostics, VanillaRoomData? vanillaRoomData = null, RoomGroup? defaultGroup = null) =>
        Read([(filename, content)], rooms, diagnostics, vanillaRoomData, defaultGroup);

    /// <summary>Reads files together with a shared ROM and default group.</summary>
    /// <param name="files">Contents in the intended output order. Array members retain their file order.</param>
    /// <param name="rooms">Receives successful rooms with file and one-based array locations.</param>
    /// <param name="diagnostics">Receives parsing and resolution findings, including blocking errors.</param>
    /// <param name="vanillaRoomData">Supplies omitted byte data for vanilla ROM references.</param>
    /// <param name="defaultGroup">Used when a resolved definition omits group.</param>
    /// <param name="catalogueContext">Already loaded rooms available as inheritance targets.</param>
    public static void Read(IEnumerable<(string Filename, string Content)> files, ICollection<RoomValidationInput> rooms,
        ICollection<RoomDiagnostic> diagnostics, VanillaRoomData? vanillaRoomData = null, RoomGroup? defaultGroup = null,
        IEnumerable<Room>? catalogueContext = null) =>
        Read(files.Select(file => new RoomFileInput(file.Filename, file.Content, vanillaRoomData, defaultGroup)),
            rooms, diagnostics, catalogueContext);

    /// <summary>Reads files with individual ROM/default-group contexts in one resolution session.</summary>
    /// <remarks>
    /// Both the incoming definitions and catalogueContext provide target lookup.
    /// Existing entries in the output collections retain their contents and order.
    /// When bundledRooms is supplied, files marked IsBundled append to that
    /// collection while other files append to rooms.
    /// </remarks>
    internal static void Read(IEnumerable<RoomFileInput> files, ICollection<RoomValidationInput> rooms,
        ICollection<RoomDiagnostic> diagnostics, IEnumerable<Room>? catalogueContext = null,
        ICollection<RoomValidationInput>? bundledRooms = null)
    {
        var definitions = new List<RoomDefinition>();
        foreach (var file in files)
        {
            ReadDefinitions(file, definitions, diagnostics);
        }
        new RoomReadSession(definitions, catalogueContext, diagnostics).Read(rooms, bundledRooms);
    }

    /// <summary>
    /// A normalized definition with its source location and explicit fields.
    /// Its JSON data owns a clone that survives disposal of the file's parse document.
    /// </summary>
    private sealed record RoomDefinition(RoomFileInput File, int? Index, string? Name,
        JsonElement Data, Dictionary<string, JsonElement> Fields, bool FromYaml, bool UsesConnectionMask);

    /// <summary>Parses one object or an ordered list, converts supported aliases, and records parse errors.</summary>
    private static void ReadDefinitions(RoomFileInput file, List<RoomDefinition> definitions,
        ICollection<RoomDiagnostic> diagnostics)
    {
        var filename = file.Filename;
        var format = GetFormat(filename);
        if (format == RoomFileFormat.Unsupported)
        {
            Error("UnsupportedRoomFile", "Room files must use the .json, .yaml, or .yml extension.");
            return;
        }

        bool fromYaml = format == RoomFileFormat.Yaml;
        try
        {
            // Normalize YAML to the same schema used by the generated room deserializer.
            using var document = JsonDocument.Parse(fromYaml ? RoomYamlReader.ToJson(file.Content) : file.Content);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                int index = 0;
                foreach (var definition in root.EnumerateArray()) { AddDefinition(definition, ++index); }
            }
            else { AddDefinition(root, null); }
        }
        catch (YamlException exception)
        {
            Error("InvalidRoomFile", $"YAML line {exception.Start.Line}, column {exception.Start.Column}: {exception.Message}");
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            Error("InvalidRoomFile", exception.Message);
        }

        void AddDefinition(JsonElement definition, int? index)
        {
            string? name = null;
            try
            {
                definition = definition.Clone();
                var fields = RoomDefinitionFields.Read(definition);
                if (fields.GetValueOrDefault("name") is { ValueKind: JsonValueKind.String } nameField)
                {
                    name = nameField.GetString();
                }
                var normalized = RoomDefinitionFields.Normalize(definition, fields, fromYaml, out bool usesConnectionMask);
                var data = normalized == null ? definition : ToElement(normalized);
                if (normalized != null) { fields = RoomDefinitionFields.Read(data); }
                definitions.Add(new(file, index, name, data, fields, fromYaml, usesConnectionMask));
            }
            catch (FormatException exception)
            {
                Error("InvalidRoomDefinition", exception.Message, index, name);
            }
        }

        void Error(string id, string message, int? index = null, string? name = null) =>
            diagnostics.Add(new(id, RoomDiagnosticSeverity.Error, filename, index, name, false, message));
    }

    /// <summary>
    /// Resolves definitions through shared name indexes, caching successes and
    /// failures. The active resolution path identifies cycles in override chains.
    /// </summary>
    private sealed class RoomReadSession(List<RoomDefinition> definitions, IEnumerable<Room>? catalogueContext,
        ICollection<RoomDiagnostic> diagnostics)
    {
        private readonly ILookup<string?, RoomDefinition> definitionsByName = definitions.ToLookup(room => room.Name, StringComparer.Ordinal);
        private readonly ILookup<string, Room> catalogueByName = (catalogueContext ?? []).ToLookup(room => room.Name, StringComparer.Ordinal);
        private readonly Dictionary<RoomDefinition, Room?> resolved = new(ReferenceEqualityComparer.Instance);
        private readonly List<RoomDefinition> resolving = [];

        /// <summary>Emits resolved rooms in input order within each destination collection.</summary>
        internal void Read(ICollection<RoomValidationInput> rooms, ICollection<RoomValidationInput>? bundledRooms)
        {
            foreach (var definition in definitions)
            {
                if (Resolve(definition) is not { } room) { continue; }
                var destination = definition.File.IsBundled ? bundledRooms ?? rooms : rooms;
                destination.Add(new(room, definition.File.Filename, definition.Index));
            }
        }

        /// <summary>Resolves a definition once, reporting cycles and definition failures.</summary>
        /// <returns>The resolved room, or null when the definition failed or was skipped.</returns>
        private Room? Resolve(RoomDefinition definition)
        {
            if (resolved.TryGetValue(definition, out var room)) { return room; }
            int cycleStart = resolving.FindIndex(room => ReferenceEquals(room, definition));
            if (cycleStart >= 0)
            {
                foreach (var member in resolving.Skip(cycleStart))
                {
                    Report(member, "CyclicRoomOverride", RoomDiagnosticSeverity.Error, "The override chain returns to this room.");
                }
                return null;
            }
            resolving.Add(definition);
            try
            {
                room = BuildRoom(definition);
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException
                or InvalidOperationException or KeyNotFoundException)
            {
                Report(definition, "InvalidRoomDefinition", RoomDiagnosticSeverity.Error, exception.Message);
            }
            finally
            {
                resolving.RemoveAt(resolving.Count - 1);
                resolved.Add(definition, room);
            }
            return room;
        }

        /// <summary>
        /// Overlays supplied fields on the resolved target, fills omitted vanilla
        /// bytes, and checks fields needed before Room deserialization derives exits.
        /// </summary>
        /// <remarks>
        /// An unresolved partial override is skipped with a warning because its
        /// inherited values are unavailable. A self-contained definition can still
        /// load, with missing-reference reporting handled by the caller's validator.
        /// </remarks>
        private Room? BuildRoom(RoomDefinition definition)
        {
            var fields = definition.Fields;
            var data = definition.Data;
            if (RoomDefinitionFields.OverrideTarget(fields) is { } targetName)
            {
                if (string.IsNullOrWhiteSpace(definition.Name)) { throw new FormatException("Room needs a name."); }
                var sourceTargets = definitionsByName[targetName];
                var catalogueTargets = catalogueByName[targetName];
                int matches = sourceTargets.Count() + catalogueTargets.Count();
                if (matches > 1) { throw new FormatException($"Room to override \"{targetName}\" is ambiguous."); }
                if (matches == 0)
                {
                    // A complete definition can enter the pool on its own. The validator reports its missing reference.
                    if (!HasRequiredFields(fields, definition.File.DefaultGroup))
                    {
                        Report(definition, "MissingOverrideTarget", RoomDiagnosticSeverity.Warning,
                            $"Room to override \"{targetName}\" was not found. This override was skipped.");
                        return null;
                    }
                }
                else
                {
                    var sourceTarget = sourceTargets.FirstOrDefault();
                    var target = sourceTarget == null ? catalogueTargets.First() : Resolve(sourceTarget);
                    if (target == null) { return null; }
                    if (fields.ContainsKey("palaceNumber") &&
                        RoomDefinitionFields.ReadPalaceNumber(fields) != target.SourcePalaceNumber)
                    {
                        throw new FormatException($"An override must keep the palaceNumber of its base room \"{targetName}\".");
                    }

                    var merged = JsonNode.Parse(target.Serialize(), new JsonNodeOptions { PropertyNameCaseInsensitive = true })!.AsObject();
                    // Group controls pool selection, so it belongs to this definition rather than its base.
                    merged.Remove("group");
                    foreach (var (field, value) in RoomDefinitionFields.ParseObject(data))
                    {
                        merged[field] = value?.DeepClone();
                    }
                    data = ToElement(merged);
                    fields = RoomDefinitionFields.Read(data);
                }
            }

            if (fields.TryGetValue("requirements", out var requirements)) { CheckRequirements(requirements, allowComplex: true); }

            var defaultGroup = definition.File.DefaultGroup;
            bool isVanilla = RoomDefinitionFields.IsVanilla(fields, defaultGroup);
            JsonObject? roomData = null;
            if (!fields.ContainsKey("group") && defaultGroup is { } fallback)
            {
                roomData = RoomDefinitionFields.ParseObject(data);
                roomData["group"] = fallback.ToString();
            }
            if (isVanilla && definition.UsesConnectionMask) { throw new FormatException("Vanilla rooms need four connection bytes with destination maps."); }
            if (isVanilla)
            {
                roomData = ResolveVanillaFields(data, fields, definition.File.VanillaRoomData, roomData,
                    RoomDefinitionFields.ReadVanillaPalaceNumber(fields));
            }
            string? connections = null;
            if (roomData?["connections"] is JsonValue resolvedConnections)
            {
                resolvedConnections.TryGetValue(out connections);
            }
            else if (fields.GetValueOrDefault("connections") is { ValueKind: JsonValueKind.String } value)
            {
                connections = value.GetString();
            }
            // Exit flags are derived during deserialization, so check this field before invoking it.
            if (connections is not { Length: 8 })
            {
                Report(definition, "InvalidConnections", RoomDiagnosticSeverity.Error, definition.FromYaml
                    ? "Room connections must be a four-bit mask such as 0b1010 or a four-byte hexadecimal string."
                    : "Room must have four connection bytes encoded as a hexadecimal string.");
                return null;
            }
            RoomDefinitionFields.ReadPalaceNumber(fields);
            RoomDefinitionFields.CheckRequired(fields, isVanilla);
            return roomData == null
                ? data.Deserialize(RoomSerializationContext.Default.Room)!
                : roomData.Deserialize(RoomSerializationContext.Default.Room)!;
        }

        /// <summary>
        /// Checks whether a missing-target override supplies the fields needed
        /// to attempt loading independently. Their values are validated during construction.
        /// </summary>
        private static bool HasRequiredFields(Dictionary<string, JsonElement> fields, RoomGroup? defaultGroup) =>
            fields.ContainsKey("name") && fields.ContainsKey("author") && fields.ContainsKey("palaceNumber") &&
            (RoomDefinitionFields.IsVanilla(fields, defaultGroup) && fields.ContainsKey("map") ||
                fields.ContainsKey("connections") && fields.ContainsKey("sideviewData") && fields.ContainsKey("enemies"));

        private void Report(RoomDefinition definition, string id, RoomDiagnosticSeverity severity, string message) =>
            diagnostics.Add(new(id, severity, definition.File.Filename, definition.Index, definition.Name, false, message));
    }

    /// <summary>Creates an element whose lifetime is independent of the temporary document.</summary>
    private static JsonElement ToElement(JsonObject data)
    {
        using var document = JsonDocument.Parse(data.ToJsonString());
        return document.RootElement.Clone();
    }

    /// <summary>Fills omitted connections, sideview, enemies, and item bits from the source palace/map.</summary>
    /// <remarks>
    /// Explicit data takes precedence over ROM values. A ROM and valid map are
    /// required whenever one of those fields needs lookup. Returns the supplied
    /// normalized object or a new copy when lookup is needed.
    /// </remarks>
    private static JsonObject? ResolveVanillaFields(JsonElement definition, Dictionary<string, JsonElement> fields,
        VanillaRoomData? vanillaRoomData, JsonObject? normalized, int vanillaPalaceNumber)
    {
        bool hasItemBits = fields.ContainsKey("bitmask") || normalized?.ContainsKey("bitmask") == true;
        if (fields.ContainsKey("connections") && fields.ContainsKey("sideviewData") &&
            fields.ContainsKey("enemies") && hasItemBits) { return normalized; }

        var mapNumber = fields.GetValueOrDefault("map");
        if (mapNumber.ValueKind != JsonValueKind.Number || !mapNumber.TryGetByte(out byte map) || map > VanillaRoomData.LastMap)
        {
            throw new FormatException($"A vanilla ROM reference needs a map from 0–{VanillaRoomData.LastMap}.");
        }
        if (vanillaRoomData == null) { throw new FormatException("A base ROM is required to load this vanilla room."); }

        var sourceGroup = Util.AsPalaceGrouping(vanillaPalaceNumber)!.Value;
        var resolved = normalized ?? RoomDefinitionFields.ParseObject(definition);
        if (!fields.ContainsKey("connections")) { resolved["connections"] = Convert.ToHexString(vanillaRoomData.ReadConnections(sourceGroup, map)); }
        if (!fields.ContainsKey("sideviewData")) { resolved["sideviewData"] = Convert.ToHexString(vanillaRoomData.ReadSideview(sourceGroup, map)); }
        if (!fields.ContainsKey("enemies")) { resolved["enemies"] = Convert.ToHexString(vanillaRoomData.ReadEnemies(sourceGroup, map)); }
        if (!hasItemBits) { resolved["bitmask"] = vanillaRoomData.ReadItemBits(sourceGroup, map).ToString("X2"); }
        return resolved;
    }

    /// <summary>
    /// Checks requirement-array shapes and ability names before invoking the
    /// requirements converter. Targeted requirements permit a single complex level.
    /// </summary>
    private static void CheckRequirements(JsonElement requirements, bool allowComplex)
    {
        if (requirements.ValueKind != JsonValueKind.Array) { throw new FormatException("Room requirements must be an array."); }
        foreach (var requirement in requirements.EnumerateArray())
        {
            switch (requirement.ValueKind)
            {
                case JsonValueKind.String:
                    CheckRequirementName(requirement);
                    break;
                case JsonValueKind.Array:
                    foreach (var member in requirement.EnumerateArray()) { CheckRequirementName(member); }
                    break;
                case JsonValueKind.Object when allowComplex:
                    if (!requirement.TryGetProperty("requires", out var alternatives))
                    {
                        throw new FormatException("A complex requirement must contain a 'requires' array.");
                    }
                    CheckRequirements(alternatives, allowComplex: false);
                    break;
                default:
                    throw new FormatException("Expected a requirement name, a list of names, or a complex requirement.");
            }
        }
    }

    private static void CheckRequirementName(JsonElement name)
    {
        if (name.ValueKind != JsonValueKind.String || !Enum.TryParse<RequirementType>(name.GetString(), true, out var type)
            || !Enum.IsDefined(type) || !string.Equals(name.GetString(), type.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException($"Unrecognized requirement {name.GetRawText()}.");
        }
    }
}
