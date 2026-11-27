using UnityEngine;

namespace Tether
{
    /// Every sound effect is synthesised at start: no audio files except the music track.
    public class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        AudioClip shoot, attach, release, gem, chain, wall, miss, death, milestone, crack, boost, start;
        AudioSource[] pool;
        AudioSource musicSrc;
        int next;

        public void Init(AudioClip music)
        {
            shoot = Make("shoot", 0.09f, t => Sq(2 * Mathf.PI * (700 * t + 9000 * t * t)) * Env(t, 0.002f, 0.06f) * 0.22f);
            attach = Make("attach", 0.35f, Twang);
            release = Make("release", 0.28f, t => (Hash(t) - 0.5f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.28f)) * 0.5f + Mathf.Sin(2 * Mathf.PI * (300 * t + 900 * t * t)) * Env(t, 0.01f, 0.12f) * 0.18f);
            gem = Make("gem", 0.45f, Gem);
            chain = Make("chain", 0.3f, Chain);
            wall = Make("wall", 0.12f, t => Mathf.Sin(2 * Mathf.PI * (140 - 250 * t) * t) * Env(t, 0.002f, 0.06f) * 0.7f);
            miss = Make("miss", 0.2f, t => (Hash(t * 3) - 0.5f) * Env(t, 0.002f, 0.12f) * 0.5f * (1 + Mathf.Sin(2 * Mathf.PI * 60 * t)));
            death = Make("death", 1.1f, Death);
            milestone = Make("milestone", 0.9f, Milestone);
            crack = Make("crack", 0.18f, t => (Hash(t * 7) - 0.5f) * Env(t, 0.001f, 0.05f) * 1.0f);
            boost = Make("boost", 0.5f, t => Tri(2 * Mathf.PI * (400 * t + 1400 * t * t)) * Env(t, 0.005f, 0.3f) * 0.35f);
            start = Make("start", 0.5f, Start);
            pool = new AudioSource[12];
            for (int i = 0; i < pool.Length; i++) { pool[i] = gameObject.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }
            musicSrc = gameObject.AddComponent<AudioSource>();
            musicSrc.clip = music; musicSrc.loop = true; musicSrc.volume = 0.5f; musicSrc.playOnAwake = false;
        }

        public void Music(bool on)
        {
            if (musicSrc.clip == null) return;
            if (on && !musicSrc.isPlaying) musicSrc.Play(); else if (!on) musicSrc.Stop();
        }
        public void MusicVolume(float v) { musicSrc.volume = v; }

        void Play(AudioClip c, float vol, float pitch)
        {
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.clip = c; s.volume = vol; s.pitch = pitch; s.Play();
        }

        public void Shoot() => Play(shoot, 0.45f, Random.Range(0.95f, 1.08f));
        public void Attach(float pitch) => Play(attach, 0.7f, pitch);
        public void Release(float speed) => Play(release, Mathf.Clamp(0.25f + speed * 0.02f, 0.25f, 0.7f), Mathf.Clamp(0.8f + speed * 0.025f, 0.8f, 1.5f));
        public void Gem(int n) => Play(gem, 0.55f, 1f + (n % 5) * 0.06f);
        public void Chain(int n) => Play(chain, 0.5f, 1f + Mathf.Min(n, 10) * 0.07f);
        public void Wall() => Play(wall, 0.6f, Random.Range(0.9f, 1.1f));
        public void Miss() => Play(miss, 0.5f, 1f);
        public void Death() => Play(death, 0.85f, 1f);
        public void Milestone() => Play(milestone, 0.7f, 1f);
        public void Crack() => Play(crack, 0.6f, Random.Range(0.9f, 1.1f));
        public void Boost() => Play(boost, 0.6f, 1f);
        public void StartJingle() => Play(start, 0.6f, 1f);

        delegate float Wave(float t);
        static AudioClip Make(string name, float seconds, Wave w)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(w(i / (float)Rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static float Env(float t, float a, float r) => t < a ? t / a : Mathf.Exp(-(t - a) / r * 3f);
        static float Sq(float ph) => Mathf.Sin(ph) > 0 ? 1f : -1f;
        static float Tri(float ph) { float x = ph / (2 * Mathf.PI); x -= Mathf.Floor(x); return 4f * Mathf.Abs(x - 0.5f) - 1f; }
        static float Hash(float t) { float x = Mathf.Sin(t * 12345.678f) * 43758.5453f; return x - Mathf.Floor(x); }

        static float Twang(float t)
        {
            // plucked tether: bright twang with a slight pitch drop
            float f = 220f * (1f + 0.25f * Mathf.Exp(-t * 30f));
            float ph = 2 * Mathf.PI * f * t;
            float s = Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2.01f) * 0.3f * Mathf.Exp(-t * 12f) + Mathf.Sin(ph * 3.02f) * 0.15f * Mathf.Exp(-t * 20f);
            float click = (Hash(t) - 0.5f) * Mathf.Exp(-t * 300f) * 0.8f;
            return (s * Env(t, 0.002f, 0.22f) + click) * 0.7f;
        }

        static float Gem(float t)
        {
            float s = Mathf.Sin(2 * Mathf.PI * 1318.5f * t) * Env(t, 0.002f, 0.18f) * 0.4f;
            if (t > 0.07f) { float u = t - 0.07f; s += Mathf.Sin(2 * Mathf.PI * 1975.5f * u) * Env(u, 0.002f, 0.28f) * 0.35f; }
            return s;
        }

        static float Chain(float t)
        {
            float[] n = { 659.25f, 830.6f, 987.8f };
            float s = 0;
            for (int i = 0; i < 3; i++) { float st = i * 0.05f; if (t < st) continue; float u = t - st; s += Sq(2 * Mathf.PI * n[i] * u) * Env(u, 0.002f, 0.08f) * 0.12f; }
            return s;
        }

        static float Death(float t)
        {
            float f = Mathf.Lerp(600, 70, Mathf.Clamp01(t / 0.9f));
            float ph = 2 * Mathf.PI * (600 * t - (530f / 1.8f) * t * t);
            float s = Tri(ph) * 0.35f * Env(t, 0.01f, 0.7f);
            s += (Hash(t) - 0.5f) * 0.4f * Env(t, 0.005f, 0.5f) * (0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * 30 * t));
            return s;
        }

        static float Milestone(float t)
        {
            float[] n = { 523.25f, 659.25f, 783.99f, 1046.5f };
            float s = 0;
            for (int i = 0; i < 4; i++)
            {
                float st = i * 0.08f; if (t < st) continue; float u = t - st;
                float ph = 2 * Mathf.PI * n[i] * u;
                s += (Tri(ph) * 0.4f + Mathf.Sin(ph * 2f) * 0.12f) * Env(u, 0.004f, i == 3 ? 0.45f : 0.15f);
            }
            return s * 0.5f;
        }

        static float Start(float t)
        {
            float[] n = { 392f, 587.3f, 784f };
            float s = 0;
            for (int i = 0; i < 3; i++) { float st = i * 0.1f; if (t < st) continue; float u = t - st; s += Tri(2 * Mathf.PI * n[i] * u) * Env(u, 0.004f, 0.2f) * 0.35f; }
            return s;
        }
    }
}
