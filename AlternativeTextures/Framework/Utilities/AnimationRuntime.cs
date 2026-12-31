using AlternativeTextures.Framework.Models;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Mods;

namespace AlternativeTextures.Framework.Utilities
{
    internal static class AnimationRuntime
    {
        private static readonly TypedAnimationStore<ModDataDictionary> Store =
            new TypedAnimationStore<ModDataDictionary>(
                static (ModDataDictionary data, string key, out string value) => data.TryGetValue(key, out value),
                static (data, key, value) => data[key] = value);

        internal static bool CopyHookReady { get; set; }

        private static bool Enabled => CopyHookReady && Context.IsWorldReady && !Context.IsMultiplayer
            && AlternativeTextures.modConfig?.EnableTypedAnimationState == true;

        internal static bool TryAdvance(ModDataDictionary data, AlternativeTextureModel model, int variation,
            bool machineAware, bool machineActive, out int frame)
        {
            if (!Enabled)
            {
                Store.FlushAndForget(data);
                frame = 0;
                return false;
            }
            return Store.TryAdvance(data, model.GetAnimationData(variation), machineAware, machineActive,
                Game1.currentGameTime.ElapsedGameTime.Milliseconds, out frame);
        }

        internal static void FlushOne(ModDataDictionary data) => Store.FlushOne(data);
        internal static void FlushAll() => Store.FlushAll();
        internal static void FlushAndClear() => Store.FlushAndClear();
        internal static void Clear() => Store.Clear();
        internal static void CheckMode()
        {
            if (!Enabled)
                Store.FlushAndClear();
        }
    }
}
