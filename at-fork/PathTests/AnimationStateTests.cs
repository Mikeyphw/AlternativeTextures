using System;
using System.Collections.Generic;
using System.Globalization;
using AlternativeTextures.Framework.Enums;
using AlternativeTextures.Framework.Models;
using AlternativeTextures.Framework.Utilities;

internal static class AnimationStateTests
{
    private const string Frame = "AlternativeTextureCurrentFrame";
    private const string Index = "AlternativeTextureFrameIndex";
    private const string Duration = "AlternativeTextureFrameDuration";
    private const string Elapsed = "AlternativeTextureElapsedDuration";

    private static void Require(bool yes, string description)
    {
        if (!yes) throw new Exception("Animation: " + description);
    }

    private static int Legacy(Dictionary<string,string> data, List<AnimationModel> frames, bool machineAware, bool machineActive, int delta)
    {
        if (!data.ContainsKey(Frame) || !data.ContainsKey(Index) || !data.ContainsKey(Duration) || !data.ContainsKey(Elapsed))
        {
            data[Frame] = "0";
            data[Index] = "0";
            data[Duration] = frames[0].Duration.ToString();
            data[Elapsed] = "0";
        }

        int current = int.Parse(data[Frame]), index = int.Parse(data[Index]), duration = int.Parse(data[Duration]), elapsed = int.Parse(data[Elapsed]);
        bool Valid(int i)
        {
            var f = frames[i >= frames.Count ? 0 : i];
            return f is not null && !(f.Type == FrameType.MachineActive && !machineActive)
                && !(f.Type == FrameType.MachineIdle && machineActive);
        }
        int Next(int i)
        {
            i++;
            if (i >= frames.Count) return 0;
            return Valid(i) ? i : Next(i);
        }

        if (elapsed >= duration || (machineAware && !Valid(current)))
        {
            index = machineAware ? Next(index) : index + 1 >= frames.Count ? 0 : index + 1;
            var next = frames[index];
            current = next.Frame;
            data[Frame] = current.ToString();
            data[Index] = index.ToString();
            data[Duration] = next.Duration.ToString();
            data[Elapsed] = "0";
        }
        else
            data[Elapsed] = (elapsed + delta).ToString();
        return current;
    }

    internal static void Run()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.ReadOnly(new CultureInfo("en-US"));
        try
        {
            int writes = 0;
            var store = new TypedAnimationStore<Dictionary<string,string>>(
                static (Dictionary<string,string> data, string key, out string value) => data.TryGetValue(key, out value),
                (data, key, value) => { writes++; data[key] = value; });
            var native = new Dictionary<string,string>();
            var typed = new Dictionary<string,string>();
            var frames = new List<AnimationModel> {
                new AnimationModel { Frame = 0, Duration = 500 },
                new AnimationModel { Frame = 5, Duration = 681, Type = FrameType.MachineActive },
                new AnimationModel { Frame = 2, Duration = 55, Type = FrameType.MachineIdle },
                new AnimationModel { Frame = 4, Duration = 0 }
            };
            var random = new Random(830);
            for (int draw = 0; draw < 5000; draw++)
            {
                bool machineAware = draw % 7 != 0, machineActive = draw % 13 < 6;
                int delta = random.Next(0, 50);
                if (draw % 101 == 0 && draw != 0)
                {
                    // Copy/explicit checkpoint retains the exact phase.
                    store.FlushOne(typed);
                    Require(typed[Elapsed] == native[Elapsed], "copy checkpoint");
                }
                int expected = Legacy(native, frames, machineAware, machineActive, delta);
                Require(store.TryAdvance(typed, frames, machineAware, machineActive, delta, out int actual), "typed path");
                Require(expected == actual && typed[Frame] == native[Frame] && typed[Index] == native[Index]
                    && typed[Duration] == native[Duration], "frame/index/duration parity");
                Require(Math.Abs(long.Parse(typed[Elapsed]) - long.Parse(native[Elapsed])) < TypedAnimationStore<Dictionary<string,string>>.CheckpointMilliseconds, "bounded checkpoint lag");
            }
            store.FlushAll();
            Require(typed[Elapsed] == native[Elapsed], "save phase parity");
            store.Clear();
            Require(store.TryAdvance(typed, frames, false, false, 16, out int resumed) && resumed == Legacy(native, frames, false, false, 16), "reload resumes saved phase");

            // A long steady animation publishes far fewer elapsed values, but still saves exactly.
            store.Clear();
            var steady = new Dictionary<string,string>();
            var slow = new List<AnimationModel> { new AnimationModel { Frame = 0, Duration = 100000 } };
            int before = writes;
            for (int i = 0; i < 1000; i++)
                Require(store.TryAdvance(steady, slow, false, false, 16, out _), "steady advance");
            Require(writes - before < 100, "elapsed write reduction");
            store.FlushOne(steady);
            Require(steady[Elapsed] == "16000", "steady saved elapsed");
            store.TryAdvance(steady, slow, false, false, 20, out _);
            steady[Elapsed] = "77";
            store.FlushAll();
            Require(steady[Elapsed] == "77", "external edit wins over flush");
            store.TryAdvance(steady, slow, false, false, 10, out _);
            store.FlushOne(steady);
            Require(steady[Elapsed] == "87", "external edit rehydrates");
            steady.Remove(Index);
            store.FlushAll();
            Require(!steady.ContainsKey(Index), "removed key not resurrected by flush");
            Require(store.TryAdvance(steady, slow, false, false, 8, out _), "native missing-key reset");
            store.FlushAndClear();
            Require(steady[Elapsed] == "8" && steady[Index] == "0", "reset then mode-switch flush");
            Console.WriteLine("AT typed animation regression tests passed (5,000 parity draws, 1,000 steady draws)");
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }
}
