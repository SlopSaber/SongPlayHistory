using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IPA.Loader;

namespace SongPlayHistory.Utils;

internal static class NoodleScoring
{
#if LEGATO_BEFORE_MULTIPLAYER
    internal static int GetNoteCount(BeatmapKey key, BeatmapData data)
#else
    internal static IReadonlyBeatmapData GetScoringData(BeatmapKey key, IReadonlyBeatmapData data)
#endif
    {
        if (!PluginManager.EnabledPlugins.Any(plugin => plugin.Id == "NoodleExtensions") ||
            SongCore.Collections.GetCustomLevelSongDifficultyData(key)?.additionalDifficultyData?._requirements
                ?.Contains("Noodle Extensions") != true)
        {
#if LEGATO_BEFORE_MULTIPLAYER
            return data.notesCount;
#else
            return data;
#endif
        }

        var properties = new Dictionary<Type, PropertyInfo?>();
#if LEGATO_BEFORE_MULTIPLAYER
        return data.beatmapLinesData
            .SelectMany(line => line.beatmapObjectsData)
            .OfType<NoteData>()
            .Count(note => note.noteType is NoteType.NoteA or NoteType.NoteB
                && !IsFake(note, "_fake", properties));
#else
        var version = data.GetType().GetProperty("version")?.GetValue(data) as Version;
        var fakeKey = version?.Major == 2 ? "_fake" : "NE_fake";

        bool IsFake(BeatmapDataItem item)
        {
            if (item is not NoteData && item is not SliderData) return false;
            return NoodleScoring.IsFake(item, fakeKey, properties);
        }

        // Menu loading precedes Noodle's gameplay deserialization that marks fake notes unscorable.
        if (!data.GetBeatmapDataItems<NoteData>(0).Any(IsFake) &&
            !data.GetBeatmapDataItems<SliderData>(0).Any(IsFake))
            return data;

        // Keep the loaded map untouched; native scoring still handles arcs, chains and multiplier order.
        return data.GetFilteredCopy(item => IsFake(item) ? null! : item);
#endif
    }

    private static bool IsFake(object item, string key, IDictionary<Type, PropertyInfo?> properties)
    {
        var type = item.GetType();
        if (!properties.TryGetValue(type, out var property))
        {
            property = type.GetProperty("customData", BindingFlags.Public | BindingFlags.Instance);
            properties.Add(type, property);
        }

        return property?.GetValue(item) is IDictionary<string, object?> customData &&
               customData.TryGetValue(key, out var fake) && fake is true;
    }
}
