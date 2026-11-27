#if UNITY_EDITOR && SATURA_SPACE
using System.Collections;
using SaturaSpace;
using UnityEngine;

namespace Tether
{
    public static class TetherHandles
    {
        static Game G => Game.I;

        [SaturaHandle("Starts the round from the title screen")]
        public static string StartRound() { G.StartRound(); return State(); }

        [SaturaHandle("Turns the autopilot bot on or off; bias = how early it lets go (0.3 late .. 0.8 early)")]
        public static string Bot(bool on, float bias) { G.bot = on; G.botReleaseBias = bias; if (!on) G.botHold = false; return State(); }

        [SaturaHandle("Waits game seconds or until the run ends, yields the state")]
        public static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end && G.state != GameState.Over) yield return null;
            yield return State();
        }

        [SaturaHandle("Moves the goo far down (for long bot runs)")]
        public static string DropGoo(float below) { G.goo = G.pos.y - below; return State(); }

        [SaturaHandle("Game state summary")]
        public static string State()
        {
            var g = G;
            return $"state={g.state} h={g.Height:0.0} score={g.Score} gems={g.gems} chain={g.chain} bestChain={g.bestChain} pegs={g.pegsCaught} walls={g.wallHits} att={g.attached} pos={g.pos} vel={g.vel} goo={g.goo:0.0} gap={(g.pos.y - g.goo):0.0} t={g.aliveTime:0.0} fps={1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0}";
        }
    }
}
#endif
