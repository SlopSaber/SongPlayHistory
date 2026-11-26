using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace SongPlayHistory.Patches;

//Modified from MappingExtensions
#if LEGATO_BEFORE_MULTIPLAYER
[HarmonyPatch(typeof(BeatmapDataLoader), nameof(BeatmapDataLoader.GetBeatmapDataFromBeatmapSaveData))]
#else
[HarmonyPatch(typeof(BeatmapObjectsInTimeRowProcessor), nameof(BeatmapObjectsInTimeRowProcessor.HandleCurrentTimeSliceAllNotesAndSlidersDidFinishTimeSlice))]
#endif
public static class BeatmapLoadingPatch
{
#if !LEGATO_BEFORE_MULTIPLAYER
    private static readonly MethodInfo ClampMethod = AccessTools.Method(typeof(UnityEngine.Mathf), nameof(UnityEngine.Mathf.Clamp),
        new[] { typeof(int), typeof(int), typeof(int) });
#endif

    [HarmonyPrepare]
    // MappingExtensions' patch will throw if we happen to patch it first
    private static bool Prepare() => !Plugin.Instance.MappingExtensionsInstalled;

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
#if LEGATO_BEFORE_MULTIPLAYER
        return Legato.Beatmaps.LegacyBeatmapLineClamp.Apply(instructions, message => Plugin.Log.Warn(message));
#else
        var instructs = new List<CodeInstruction>(instructions);
        var patched = instructs.Exists(instruction => instruction.Calls(ClampMethod));
        if (patched)
        {
            Plugin.Log.Debug("BeatmapObjectsInTimeRowProcessor is already patched. Skipping SPH patch");
            return instructs;
        }

        Plugin.Log.Debug("Patching BeatmapObjectsInTimeRowProcessor");
        // Prevents an IndexOutOfRangeException when processing precise line indexes.
        var matcher = new CodeMatcher(instructs);
        matcher.MatchEndForward(
                new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Callvirt),
                new CodeMatch(OpCodes.Ldelem_Ref))
            .ThrowIfInvalid("Failed to patch BeatmapObjectsInTimeRowProcessor.")
            .Insert(
                new CodeInstruction(OpCodes.Ldc_I4_0),
                new CodeInstruction(OpCodes.Ldc_I4_3),
                new CodeInstruction(OpCodes.Call, ClampMethod));

        Plugin.Log.Debug("BeatmapObjectsInTimeRowProcessor patched");
        return matcher.InstructionEnumeration();
#endif
    }
}
