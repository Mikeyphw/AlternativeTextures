using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using AlternativeTextures.Framework.Enums;
using AlternativeTextures.Framework.Models;

namespace AlternativeTextures.Framework.Utilities
{
    // Keys deliberately match existing saves and API readers.
    internal sealed class TypedAnimationStore<T> where T : class
    {
        internal const string FrameKey = "AlternativeTextureCurrentFrame";
        internal const string IndexKey = "AlternativeTextureFrameIndex";
        internal const string DurationKey = "AlternativeTextureFrameDuration";
        internal const string ElapsedKey = "AlternativeTextureElapsedDuration";
        internal const int CheckpointMilliseconds = 250;

        internal delegate bool ReadValue(T source, string key, out string value);
        private readonly ReadValue read;
        private readonly Action<T, string, string> write;
        private ConditionalWeakTable<T, State> states = new ConditionalWeakTable<T, State>();
        private bool hasEntries;

        private sealed class State
        {
            internal string FrameText, IndexText, DurationText, ElapsedText;
            internal int Frame, Index, Duration, Elapsed, PublishedElapsed;
            internal NumberFormatInfo Format;
            internal bool Ready;
            internal bool Dirty => Ready && Elapsed != PublishedElapsed;
        }

        internal TypedAnimationStore(ReadValue read, Action<T, string, string> write)
        {
            this.read = read;
            this.write = write;
        }

        internal bool TryAdvance(T source, IReadOnlyList<AnimationModel> frames, bool machineAware, bool machineActive, int delta, out int frame)
        {
            frame = 0;
            var format = NumberFormatInfo.CurrentInfo;
            if (frames is null || frames.Count == 0 || !format.IsReadOnly)
            {
                FlushAndForget(source);
                return false;
            }

            State state = states.GetValue(source, static _ => new State());
            hasEntries = true;
            if (state.Ready && !ReferenceEquals(state.Format, format))
            {
                Flush(source, state);
                state.Ready = false;
            }

            // Read all four public fields live: changed strings (or removed keys) win over runtime state.
            bool hasFrame = read(source, FrameKey, out string frameText);
            bool hasIndex = read(source, IndexKey, out string indexText);
            bool hasDuration = read(source, DurationKey, out string durationText);
            bool hasElapsed = read(source, ElapsedKey, out string elapsedText);
            if (!hasFrame || !hasIndex || !hasDuration || !hasElapsed)
            {
                state.Frame = 0;
                state.Index = 0;
                state.Duration = frames[0].Duration;
                state.Elapsed = 0;
                state.Format = format;
                state.Ready = true;
                PublishAll(source, state);
            }
            else if (!state.Ready || !StringComparer.Ordinal.Equals(frameText, state.FrameText)
                || !StringComparer.Ordinal.Equals(indexText, state.IndexText)
                || !StringComparer.Ordinal.Equals(durationText, state.DurationText)
                || !StringComparer.Ordinal.Equals(elapsedText, state.ElapsedText))
            {
                // Match the original parsing order, preserving exceptions on malformed inputs.
                int currentFrame = int.Parse(frameText, format);
                int currentIndex = int.Parse(indexText, format);
                int currentDuration = int.Parse(durationText, format);
                int currentElapsed = int.Parse(elapsedText, format);
                state.Frame = currentFrame;
                state.Index = currentIndex;
                state.Duration = currentDuration;
                state.Elapsed = currentElapsed;
                state.PublishedElapsed = currentElapsed;
                state.FrameText = frameText;
                state.IndexText = indexText;
                state.DurationText = durationText;
                state.ElapsedText = elapsedText;
                state.Format = format;
                state.Ready = true;
            }

            // Intentionally preserve native quirks: machine-aware checks use the current frame as index;
            // wrap selects index zero even if its machine predicate does not match; one step per draw.
            if (state.Elapsed >= state.Duration || (machineAware && !IsValid(frames, state.Frame, machineActive)))
            {
                int next = unchecked(state.Index + 1);
                if (machineAware)
                {
                    while (next < frames.Count && !IsValid(frames, next, machineActive))
                        next++;
                }
                if (next >= frames.Count)
                    next = 0;
                var animation = frames[next];
                state.Index = next;
                state.Frame = animation.Frame;
                state.Duration = animation.Duration;
                state.Elapsed = 0;
                PublishAll(source, state);
            }
            else
            {
                state.Elapsed = unchecked(state.Elapsed + delta);
                if (Math.Abs((long)state.Elapsed - state.PublishedElapsed) >= CheckpointMilliseconds)
                    PublishElapsed(source, state);
            }
            frame = state.Frame;
            return true;
        }

        private static bool IsValid(IReadOnlyList<AnimationModel> frames, int index, bool machineActive)
        {
            var animation = frames[index >= frames.Count ? 0 : index];
            return animation is not null
                && !(animation.Type == FrameType.MachineActive && !machineActive)
                && !(animation.Type == FrameType.MachineIdle && machineActive);
        }

        private void PublishAll(T source, State state)
        {
            state.FrameText = state.Frame.ToString(state.Format);
            state.IndexText = state.Index.ToString(state.Format);
            state.DurationText = state.Duration.ToString(state.Format);
            write(source, FrameKey, state.FrameText);
            write(source, IndexKey, state.IndexText);
            write(source, DurationKey, state.DurationText);
            PublishElapsed(source, state);
        }

        private void PublishElapsed(T source, State state)
        {
            state.ElapsedText = state.Elapsed.ToString(state.Format);
            write(source, ElapsedKey, state.ElapsedText);
            state.PublishedElapsed = state.Elapsed;
        }

        private bool StillPublished(T source, State state) =>
            read(source, FrameKey, out string frame) && StringComparer.Ordinal.Equals(frame, state.FrameText)
            && read(source, IndexKey, out string index) && StringComparer.Ordinal.Equals(index, state.IndexText)
            && read(source, DurationKey, out string duration) && StringComparer.Ordinal.Equals(duration, state.DurationText)
            && read(source, ElapsedKey, out string elapsed) && StringComparer.Ordinal.Equals(elapsed, state.ElapsedText);

        private void Flush(T source, State state)
        {
            // Never overwrite a later external edit or resurrect deleted keys.
            if (state.Dirty && StillPublished(source, state))
                PublishElapsed(source, state);
        }

        internal void FlushOne(T source)
        {
            if (hasEntries && states.TryGetValue(source, out var state))
                Flush(source, state);
        }

        internal void FlushAndForget(T source)
        {
            FlushOne(source);
            if (hasEntries)
                states.Remove(source);
        }

        internal void FlushAll()
        {
            if (!hasEntries)
                return;
            foreach (var pair in states)
                Flush(pair.Key, pair.Value);
        }

        internal void Clear()
        {
            states = new ConditionalWeakTable<T, State>();
            hasEntries = false;
        }

        internal void FlushAndClear()
        {
            if (!hasEntries)
                return;
            FlushAll();
            Clear();
        }
    }
}
