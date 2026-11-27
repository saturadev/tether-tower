using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Tether
{
    public enum GameState { Title, Playing, Dead, Over }
    public enum PegKind { Normal, Mover, Crumble, Boost }

    public class Peg
    {
        public Transform t; public Vector3 basePos; public PegKind kind;
        public float phase, amp, speed, pulse, crumble = -1f;
        public bool broken;
        public Renderer ring;
        public Vector3 Pos => t.position;
    }

    public class GemPick { public Transform t; public bool taken; public float phase; }

    /// Builds the whole game at start and runs it: swing up an endless neon tower on a tether
    /// while glowing goo rises below.
    public class Game : MonoBehaviour
    {
        [SerializeField] Shader neonShader, backdropShader, gooShader;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] Material fontOutline;
        [SerializeField] AudioClip music;

        public static Game I;
        static bool skipTitle;

        public const float HalfWidth = 4.15f, Gravity = -24f, Range = 7.4f, MinRope = 1.4f, ReelSpeed = 3.0f,
            PlayerR = 0.36f, MaxSpeed = 26f, Pump = 9f, StartPegY = 3.5f;

        public GameState state;
        public Vector3 pos, vel;
        public bool attached;
        public Peg anchor, candidate;
        public float ropeLen, goo, maxY, startY, aliveTime;
        public int gems, chain, bestChain, bonus, best, pegsCaught, wallHits;
        public bool bot, botHold;
        public int Score => Mathf.FloorToInt(Height) + gems * 10 + bonus;
        public float Height => Mathf.Max(0f, maxY - startY);

        bool wasHeld, touchedWall, pendingStartRelease;
        Peg lastPeg;
        float nextPegY, lastPegX, lastTry = -10f, shake, deadT, camY, camX, shotT = -1f, squash, nextMilestone = 50f;
        int nextMarker = 25;
        Vector3 shotDir;
        public readonly List<Peg> pegs = new List<Peg>();
        readonly List<GemPick> gemList = new List<GemPick>();
        readonly List<GameObject> markers = new List<GameObject>();

        // world
        public Camera cam;
        Transform player, visual, highlight, backdrop, wallL, wallR, gooQ;
        LineRenderer rope;
        TrailRenderer trail;
        ParticleSystem sparks;
        Material bodyMat, darkMat, eyeMat, tipMat, ropeMat, hiMat, gemMat, wallMat, edgeMat, markMat, partMat, trailMat, backMat, gooMat;
        Material[] pegMats;
        Sfx sfx;

        // UI
        Canvas canvas; RectTransform canvasRt;
        GameObject hud, titleScreen, endScreen;
        TextMeshProUGUI heightText, bestText, gemText, chainText, bannerText, bannerSub, tapText, endHeight, endGems, endScore, endBest, endTap, dangerText;
        Image dangerGlow;
        float bannerT = -1f, chainT = -1f, endT;
        readonly List<(TextMeshProUGUI t, Vector3 world, float age)> floats = new List<(TextMeshProUGUI, Vector3, float)>();
        readonly Queue<TextMeshProUGUI> floatPool = new Queue<TextMeshProUGUI>();

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static Color HDR(string h, float k) { var c = Hex(h); return new Color(c.r * k, c.g * k, c.b * k, 1f); }

        Material Neon(string name, Color c, float lit = 0f, float rim = 0f, Color? rimC = null)
        {
            var m = new Material(neonShader) { name = name };
            m.SetColor("_Color", c); m.SetFloat("_Lit", lit); m.SetFloat("_Rim", rim);
            m.SetColor("_RimColor", rimC ?? Color.white);
            return m;
        }

        Material Additive(string name, Color c, float soft)
        {
            var m = Neon(name, c);
            m.SetFloat("_UseVC", 1f); m.SetFloat("_Soft", soft);
            m.SetFloat("_Src", (float)BlendMode.One); m.SetFloat("_Dst", (float)BlendMode.One);
            m.SetFloat("_ZW", 0f); m.SetFloat("_Cull", 0f);
            m.renderQueue = 3000;
            return m;
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            UIKit.Font = font; UIKit.Outline = fontOutline;
            try { best = PlayerPrefs.GetInt("tether_best", 0); } catch { best = 0; }

            bodyMat = Neon("Body", Hex("#e9ecff"), 1f, 1.6f, HDR("#59e4ff", 1.6f));
            darkMat = Neon("Dark", Hex("#141029"), 1f, 0.8f, HDR("#8a5cff", 1.2f));
            eyeMat = Neon("Eye", HDR("#5ff3ff", 3.2f));
            tipMat = Neon("Tip", HDR("#ff4fd8", 3.0f));
            ropeMat = Neon("Rope", HDR("#7cf6ff", 2.6f));
            hiMat = Neon("Highlight", HDR("#ffffff", 1.8f));
            gemMat = Neon("Gem", HDR("#ffc21a", 1.25f), 1f, 1.2f, HDR("#ff8a1a", 1.2f));
            wallMat = Neon("Wall", Hex("#1a1236"), 1f, 0f);
            edgeMat = Neon("Edge", HDR("#ff4fd8", 2.2f));
            markMat = Additive("Mark", HDR("#8a5cff", 0.7f), 2f);
            partMat = Additive("Particles", Color.white, 1f);
            trailMat = Additive("Trail", Color.white, 2f);
            pegMats = new[]
            {
                Neon("PegNormal", HDR("#3ee8ff", 2.4f)),
                Neon("PegMover", HDR("#ff4fd8", 2.4f)),
                Neon("PegCrumble", HDR("#ff9a3c", 2.4f)),
                Neon("PegBoost", HDR("#ffe14a", 2.8f)),
            };
            backMat = new Material(backdropShader) { name = "Backdrop" };
            gooMat = new Material(gooShader) { name = "Goo" };

            SetupWorld();
            BuildPlayer();
            sfx = gameObject.AddComponent<Sfx>();
            sfx.Init(music);
            BuildUI();
            ResetRun();
            if (skipTitle) StartRound(); else ShowTitle();
        }

        void SetupWorld()
        {
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#07051a");
            cam.fieldOfView = 52f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 120f;
            cam.transform.rotation = Quaternion.identity;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;

            var vgo = new GameObject("PostFX");
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = prof.Add<Bloom>(true);
            bloom.intensity.Override(1.1f); bloom.threshold.Override(0.95f); bloom.scatter.Override(0.68f);
            var vig = prof.Add<Vignette>(true);
            vig.intensity.Override(0.32f); vig.smoothness.Override(0.5f);
            var ca = prof.Add<ChromaticAberration>(true); ca.intensity.Override(0.08f);
            vol.sharedProfile = prof;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            var world = new GameObject("World").transform;
            backdrop = MeshKit.Obj("Backdrop", world, MeshKit.Quad, backMat, new Vector3(0, 0, 18f), new Vector3(150f, 90f, 1f)).transform;
            wallL = BuildWall(world, -1);
            wallR = BuildWall(world, 1);
            gooQ = MeshKit.Obj("Goo", world, MeshKit.Quad, gooMat, Vector3.zero, new Vector3(40f, 40f, 1f)).transform;
            highlight = MeshKit.Obj("Target", world, MeshKit.ThinTorus, hiMat, Vector3.zero, Vector3.one).transform;

            var rgo = new GameObject("Tether");
            rgo.transform.SetParent(world, false);
            rope = rgo.AddComponent<LineRenderer>();
            rope.sharedMaterial = ropeMat; rope.positionCount = 2; rope.widthMultiplier = 0.075f;
            rope.numCapVertices = 3; rope.useWorldSpace = true; rope.enabled = false;
            rope.shadowCastingMode = ShadowCastingMode.Off;

            var pgo = new GameObject("Sparks");
            pgo.transform.SetParent(world, false);
            sparks = pgo.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.5f; main.startSpeed = 0f; main.startSize = 0.2f; main.gravityModifier = 0.6f; main.maxParticles = 600;
            var em = sparks.emission; em.enabled = false;
            var sh = sparks.shape; sh.enabled = false;
            var col = sparks.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = sparks.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.1f));
            var pr = pgo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = partMat; pr.renderMode = ParticleSystemRenderMode.Billboard;
            sparks.Play();
        }

        Transform BuildWall(Transform parent, int side)
        {
            var w = new GameObject(side < 0 ? "WallL" : "WallR").transform;
            w.SetParent(parent, false);
            float x = side * (HalfWidth + 0.55f);
            MeshKit.Obj("Block", w, MeshKit.Cube, wallMat, new Vector3(x + side * 0.6f, 0, 0), new Vector3(1.4f, 70f, 2.4f));
            MeshKit.Obj("Edge", w, MeshKit.Cube, edgeMat, new Vector3(side * (HalfWidth + 0.08f), 0, -0.4f), new Vector3(0.07f, 70f, 0.07f));
            for (int i = 0; i < 18; i++)
                MeshKit.Obj("Rib", w, MeshKit.Cube, darkMat, new Vector3(side * (HalfWidth + 0.28f), -35f + i * 4f, -0.2f), new Vector3(0.35f, 0.18f, 1.2f));
            return w;
        }

        void BuildPlayer()
        {
            player = new GameObject("Bolt").transform;
            visual = new GameObject("Visual").transform;
            visual.SetParent(player, false);
            MeshKit.Obj("Body", visual, MeshKit.Sphere, bodyMat, Vector3.zero, Vector3.one * 0.72f);
            MeshKit.Obj("Visor", visual, MeshKit.Sphere, darkMat, new Vector3(0, 0.05f, -0.2f), new Vector3(0.6f, 0.32f, 0.36f));
            MeshKit.Obj("EyeL", visual, MeshKit.Sphere, eyeMat, new Vector3(-0.12f, 0.06f, -0.37f), Vector3.one * 0.11f);
            MeshKit.Obj("EyeR", visual, MeshKit.Sphere, eyeMat, new Vector3(0.12f, 0.06f, -0.37f), Vector3.one * 0.11f);
            MeshKit.Obj("Antenna", visual, MeshKit.Cube, darkMat, new Vector3(0, 0.42f, 0), new Vector3(0.04f, 0.2f, 0.04f));
            MeshKit.Obj("Tip", visual, MeshKit.Sphere, tipMat, new Vector3(0, 0.55f, 0), Vector3.one * 0.13f);
            MeshKit.Obj("Belt", visual, MeshKit.Torus, edgeMat, new Vector3(0, -0.12f, 0), new Vector3(0.82f, 0.82f, 0.9f)).transform.localRotation = Quaternion.Euler(90, 0, 0);
            trail = player.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMat; trail.time = 0.32f; trail.minVertexDistance = 0.08f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, 0.55f), new Keyframe(1, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(HDR("#5ff3ff", 1.6f), 0), new GradientColorKey(HDR("#ff4fd8", 1.4f), 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            trail.colorGradient = g;
            trail.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------- run setup ----------
        void ResetRun()
        {
            foreach (var p in pegs) Destroy(p.t.gameObject);
            foreach (var g in gemList) if (g.t) Destroy(g.t.gameObject);
            foreach (var m in markers) Destroy(m);
            pegs.Clear(); gemList.Clear(); markers.Clear();
            Random.InitState(System.Environment.TickCount);
            startY = 0f; maxY = 0f; gems = 0; chain = 0; bestChain = 0; bonus = 0; pegsCaught = 0; wallHits = 0;
            nextMilestone = 50f; nextMarker = 25; aliveTime = 0f;
            var first = SpawnPeg(new Vector3(0, StartPegY, 0), PegKind.Normal);
            lastPegX = 0f; nextPegY = StartPegY + 3.3f;
            GenPegs(StartPegY + 30f);
            anchor = first; attached = true; ropeLen = 2.6f;
            pos = new Vector3(0, StartPegY - ropeLen, 0); vel = Vector3.zero;
            lastPeg = first; touchedWall = false;
            goo = startY - 7.5f;
            camY = pos.y + 2.8f; camX = 0;
            player.gameObject.SetActive(true);
            player.position = pos; trail.Clear();
        }

        Peg SpawnPeg(Vector3 p, PegKind kind)
        {
            var go = new GameObject("Peg " + pegs.Count + " " + kind);
            go.transform.position = p;
            var ring = MeshKit.Obj("Ring", go.transform, MeshKit.Torus, pegMats[(int)kind], Vector3.zero, Vector3.one);
            MeshKit.Obj("Core", go.transform, MeshKit.Sphere, darkMat, Vector3.zero, Vector3.one * 0.3f);
            if (kind == PegKind.Boost)
                MeshKit.Obj("Arrow", go.transform, MeshKit.Octa, pegMats[3], new Vector3(0, 0.75f, 0), new Vector3(0.18f, 0.16f, 0.1f));
            var peg = new Peg { t = go.transform, basePos = p, kind = kind, ring = ring.GetComponent<Renderer>(), phase = Random.value * 6.28f };
            if (kind == PegKind.Mover)
            {
                peg.amp = Random.Range(1.2f, 2.2f); peg.speed = Random.Range(0.9f, 1.5f);
                peg.basePos.x = Mathf.Clamp(p.x, -HalfWidth + 0.8f + peg.amp, HalfWidth - 0.8f - peg.amp);
                go.transform.position = peg.basePos;
            }
            pegs.Add(peg);
            return peg;
        }

        void GenPegs(float upTo)
        {
            while (nextPegY < upTo)
            {
                float h = nextPegY - startY;
                float side = lastPegX > 0.3f ? -1f : lastPegX < -0.3f ? 1f : (Random.value < 0.5f ? -1f : 1f);
                if (Random.value < 0.22f) side = -side;
                float x = lastPegX + side * Random.Range(1.8f, 4.0f);
                if (x > HalfWidth - 0.9f || x < -HalfWidth + 0.9f) x = lastPegX - side * Random.Range(1.8f, 3.2f);
                x = Mathf.Clamp(x, -HalfWidth + 0.9f, HalfWidth - 0.9f);
                var kind = PegKind.Normal;
                float r = Random.value;
                if (h > 20f && r < 0.07f) kind = PegKind.Boost;
                else if (h > 35f && r < 0.07f + Mathf.Min(0.28f, 0.12f + (h - 35f) / 400f)) kind = PegKind.Mover;
                else if (h > 70f && r < 0.6f && Random.value < 0.4f) kind = PegKind.Crumble;
                float prevY = pegs.Count > 0 ? pegs[pegs.Count - 1].basePos.y : nextPegY - 3f;
                var peg = SpawnPeg(new Vector3(x, nextPegY, 0), kind);
                if (Random.value < 0.55f)
                {
                    var gp = new Vector3(Mathf.Lerp(lastPegX, x, 0.5f) + Random.Range(-0.6f, 0.6f), Mathf.Lerp(prevY, nextPegY, 0.5f) - 0.4f, 0);
                    gp.x = Mathf.Clamp(gp.x, -HalfWidth + 0.6f, HalfWidth - 0.6f);
                    var gt = MeshKit.Obj("Gem", null, MeshKit.Octa, gemMat, gp, Vector3.one * 0.26f).transform;
                    gemList.Add(new GemPick { t = gt, phase = Random.value * 6.28f });
                }
                lastPegX = peg.basePos.x;
                nextPegY += Random.Range(2.9f, 3.6f) + Mathf.Min(1.1f, h / 260f);
                while (startY + nextMarker < nextPegY)
                {
                    var mk = new GameObject("Marker " + nextMarker);
                    mk.transform.position = new Vector3(0, startY + nextMarker, 0.3f);
                    MeshKit.Obj("Line", mk.transform, MeshKit.Quad, markMat, Vector3.zero, new Vector3(HalfWidth * 2f, 0.5f, 1f));
                    var tgo = new GameObject("Label");
                    tgo.transform.SetParent(mk.transform, false);
                    tgo.transform.localPosition = new Vector3(-HalfWidth + 2.3f, 0.45f, -0.3f);
                    var tm = tgo.AddComponent<TextMeshPro>();
                    tm.font = font; tm.fontSize = 4.5f; tm.text = nextMarker + " m"; tm.color = new Color(0.75f, 0.6f, 1f, 0.85f);
                    tm.alignment = TextAlignmentOptions.Left; tm.rectTransform.sizeDelta = new Vector2(4, 1);
                    markers.Add(mk);
                    nextMarker += 25;
                }
            }
        }

        // ---------- flow ----------
        void ShowTitle()
        {
            state = GameState.Title;
            titleScreen.SetActive(true); hud.SetActive(false); endScreen.SetActive(false);
            vel = new Vector3(3.2f, 0, 0);
        }

        public void StartRound()
        {
            if (state == GameState.Playing) return;
            state = GameState.Playing;
            titleScreen.SetActive(false); hud.SetActive(true); endScreen.SetActive(false);
            if (vel.sqrMagnitude < 4f) vel = new Vector3(7.5f, 0, 0);
            wasHeld = true; pendingStartRelease = true;
            sfx.Music(true); sfx.StartJingle();
            Banner("LET GO TO FLY!", "hold again to grab the next ring", 1.6f);
        }

        void Die()
        {
            state = GameState.Dead; deadT = 0f;
            attached = false; rope.enabled = false;
            Burst(pos + Vector3.down * 0.2f, HDR("#9dff5a", 2f), 40, 9f);
            Burst(pos, HDR("#5ff3ff", 2f), 16, 6f);
            player.gameObject.SetActive(false);
            shake = 0.6f;
            sfx.Death(); sfx.MusicVolume(0.2f);
            dangerText.gameObject.SetActive(false);
            Banner("GOO GOT YOU!", "", 1.3f);
        }

        void ShowEnd()
        {
            state = GameState.Over; endT = 0f;
            int s = Score;
            bool newBest = s > best && s > 0;
            if (s > best) { best = s; try { PlayerPrefs.SetInt("tether_best", best); PlayerPrefs.Save(); } catch { } }
            hud.SetActive(false); endScreen.SetActive(true);
            endHeight.text = Mathf.FloorToInt(Height) + " m";
            endGems.text = gems + " gems   ·   best chain x" + bestChain;
            endScore.text = "SCORE  " + s.ToString("N0");
            endBest.text = newBest ? "NEW BEST!" : "BEST  " + best.ToString("N0");
            endBest.color = newBest ? Hex("#ffe14a") : new Color(1, 1, 1, 0.7f);
        }

        public static void Restart()
        {
            skipTitle = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ---------- input ----------
        public bool Held()
        {
            if (bot) return botHold;
            bool h = false;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) h = true;
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) h = true;
            var k = Keyboard.current;
            if (k != null && (k.spaceKey.isPressed || k.upArrowKey.isPressed || k.wKey.isPressed)) h = true;
            return h;
        }

        // ---------- loop ----------
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (bot) BotThink();
            bool held = Held();
            bool pressed = held && !wasHeld, released = !held && wasHeld;
            wasHeld = held;

            switch (state)
            {
                case GameState.Title:
                    if (pressed) StartRound();
                    Simulate(dt, false);
                    break;
                case GameState.Playing:
                    aliveTime += dt;
                    FindCandidate();
                    if (released && attached) Release();
                    if (released) pendingStartRelease = false;
                    if (!attached && held && (pressed || Time.time - lastTry > 0.22f)) TryAttach(pressed);
                    Simulate(dt, true);
                    UpdateGoo(dt);
                    if (pos.y - PlayerR * 0.5f < goo) Die();
                    break;
                case GameState.Dead:
                    deadT += dt;
                    UpdateGoo(dt * 0.3f);
                    if (deadT > 1.3f) ShowEnd();
                    break;
                case GameState.Over:
                    endT += dt;
                    UpdateGoo(dt * 0.3f);
                    if (pressed && endT > 0.6f) Restart();
                    break;
            }

            UpdatePegs(dt);
            UpdateGems(dt);
            UpdateVisuals(dt);
            UpdateCamera(dt);
            UpdateUI(dt);
            if (state == GameState.Playing) GenPegs(camY + 26f);
            Cull();
        }

        void FindCandidate()
        {
            candidate = null;
            if (attached) return;
            float bestS = float.MaxValue;
            foreach (var p in pegs)
            {
                if (p.broken) continue;
                var d = p.Pos - pos;
                float dist = d.magnitude;
                if (dist > Range || dist < 0.5f) continue;
                if (d.y < (vel.y < 0f ? -2.0f : -0.3f)) continue;
                // prefer rings above and ahead
                float s = dist - d.y * 0.35f - Vector3.Dot(d.normalized, vel.normalized) * 0.8f;
                if (p == lastPeg) s += 2.5f;
                if (s < bestS) { bestS = s; candidate = p; }
            }
        }

        void TryAttach(bool fresh)
        {
            lastTry = Time.time;
            if (candidate == null)
            {
                if (fresh) { sfx.Miss(); shotT = 0f; shotDir = (Vector3.up + vel.normalized * 0.3f).normalized; }
                return;
            }
            var p = candidate;
            attached = true; anchor = p;
            ropeLen = Mathf.Max(MinRope, (p.Pos - pos).magnitude);
            pegsCaught++;
            p.pulse = 1f;
            squash = 0.35f;
            shotT = -1f;
            if (p.kind == PegKind.Crumble) p.crumble = 1.0f;
            bool higher = lastPeg == null || p.basePos.y > lastPeg.basePos.y + 0.5f;
            if (p != lastPeg && higher)
            {
                chain = touchedWall ? 1 : chain + 1;
                if (chain > bestChain) bestChain = chain;
                if (chain >= 2)
                {
                    int b = chain * 2;
                    bonus += b;
                    ShowChain();
                    Float(p.Pos + Vector3.up * 0.7f, "+" + b, Hex("#ff7ae6"), 56);
                    sfx.Chain(chain);
                }
            }
            touchedWall = false;
            lastPeg = p;
            sfx.Shoot();
            sfx.Attach(1f + Mathf.Clamp01((p.Pos.y - startY) / 400f) * 0.3f + Random.Range(-0.03f, 0.03f));
            Burst(p.Pos, pegMats[(int)p.kind].GetColor("_Color"), 10, 3.5f);
        }

        void Release()
        {
            attached = false;
            float sp = vel.magnitude;
            if (vel.y > 0f) { vel.y += 2.6f; vel *= 1.05f; }
            if (anchor != null && anchor.kind == PegKind.Boost && !anchor.broken)
            {
                vel.y = Mathf.Max(vel.y, 0f) + 11f;
                sfx.Boost();
                Float(anchor.Pos + Vector3.up, "BOOST!", Hex("#ffe14a"), 64);
                Burst(anchor.Pos, HDR("#ffe14a", 2f), 24, 7f);
                shake = Mathf.Max(shake, 0.25f);
            }
            sfx.Release(sp);
            squash = -0.3f;
        }

        void Simulate(float dt, bool reel)
        {
            const int steps = 4;
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                vel.y += Gravity * h;
                vel *= 1f - 0.08f * h;
                if (attached && anchor != null)
                {
                    var a = anchor.Pos;
                    if (reel) ropeLen = Mathf.Max(MinRope, ropeLen - ReelSpeed * h);
                    var d = pos - a; float dist = Mathf.Max(0.001f, d.magnitude); var dir = d / dist;
                    if (reel && pos.y < a.y + 0.2f)
                    {
                        var tan = new Vector3(-dir.y, dir.x, 0);
                        float vt = Vector3.Dot(vel, tan);
                        vel += tan * Mathf.Sign(vt) * Pump * h;
                    }
                }
                pos += vel * h;
                if (attached && anchor != null)
                {
                    var a = anchor.Pos;
                    var d = pos - a; float dist = d.magnitude;
                    if (dist > ropeLen)
                    {
                        var dir = d / dist;
                        pos = a + dir * ropeLen;
                        float vr = Vector3.Dot(vel, dir);
                        if (vr > 0) vel -= dir * vr;
                    }
                }
                float lim = HalfWidth - PlayerR;
                if (pos.x > lim || pos.x < -lim)
                {
                    float s = Mathf.Sign(pos.x);
                    pos.x = s * lim;
                    if (vel.x * s > 0)
                    {
                        if (Mathf.Abs(vel.x) > 3f && state == GameState.Playing)
                        {
                            sfx.Wall(); wallHits++;
                            Burst(pos + Vector3.right * s * PlayerR, HDR("#ff4fd8", 2f), 8, 4f);
                            shake = Mathf.Max(shake, 0.12f);
                            if (chain >= 2) Float(pos + Vector3.up * 0.6f, "chain lost", new Color(1, 1, 1, 0.8f), 40);
                            chain = 0;
                        }
                        touchedWall = true;
                        vel.x = -vel.x * 0.45f;
                    }
                }
            }
            if (vel.magnitude > MaxSpeed) vel = vel.normalized * MaxSpeed;
            if (state == GameState.Playing) maxY = Mathf.Max(maxY, pos.y - (StartPegY - 2.6f));
        }

        void UpdateGoo(float dt)
        {
            if (state == GameState.Playing)
            {
                float speed = aliveTime < 2.5f ? 0f : Mathf.Lerp(1.0f, 2.8f, Mathf.Clamp01(Height / 320f));
                goo += speed * dt;
                goo = Mathf.Max(goo, pos.y - 12.5f);
            }
            else goo += 0.4f * dt;
            gooMat.SetFloat("_TopY", goo);
            gooQ.position = new Vector3(0, goo - 19.5f, -1.2f);
        }

        void UpdatePegs(float dt)
        {
            float t = Time.time;
            foreach (var p in pegs)
            {
                if (p.kind == PegKind.Mover && !p.broken)
                    p.t.position = p.basePos + Vector3.right * Mathf.Sin(t * p.speed + p.phase) * p.amp;
                p.pulse = Mathf.Max(0, p.pulse - dt * 3f);
                float s = 1f + p.pulse * 0.45f + Mathf.Sin(t * 3f + p.phase) * 0.04f;
                if (p.crumble > 0f && !p.broken)
                {
                    p.crumble -= dt;
                    p.t.position += (Vector3)Random.insideUnitCircle * 0.05f;
                    if (p.crumble <= 0f) BreakPeg(p);
                }
                if (!p.broken) p.t.localScale = Vector3.one * s;
                p.t.rotation = Quaternion.Euler(0, Mathf.Sin(t * 1.3f + p.phase) * 25f, 0);
            }
        }

        void BreakPeg(Peg p)
        {
            p.broken = true;
            p.t.gameObject.SetActive(false);
            sfx.Crack();
            Burst(p.Pos, HDR("#ff9a3c", 2f), 22, 6f);
            if (attached && anchor == p) { attached = false; anchor = null; }
        }

        void UpdateGems(float dt)
        {
            float t = Time.time;
            foreach (var g in gemList)
            {
                if (g.taken || !g.t) continue;
                g.t.rotation = Quaternion.Euler(0, t * 140f + g.phase * 50f, 0);
                g.t.localScale = Vector3.one * (0.26f + Mathf.Sin(t * 4f + g.phase) * 0.03f);
                if (state == GameState.Playing && (g.t.position - pos).sqrMagnitude < 0.75f * 0.75f)
                {
                    g.taken = true;
                    gems++;
                    sfx.Gem(gems);
                    Burst(g.t.position, HDR("#ffd84a", 2.2f), 14, 5f);
                    Float(g.t.position + Vector3.up * 0.4f, "+10", Hex("#ffe14a"), 52);
                    g.t.gameObject.SetActive(false);
                }
            }
        }

        void Cull()
        {
            float lim = goo - 8f;
            for (int i = pegs.Count - 1; i >= 0; i--)
                if (pegs[i].basePos.y < lim && pegs[i] != anchor) { Destroy(pegs[i].t.gameObject); pegs.RemoveAt(i); }
            for (int i = gemList.Count - 1; i >= 0; i--)
                if (!gemList[i].t || gemList[i].t.position.y < lim) { if (gemList[i].t) Destroy(gemList[i].t.gameObject); gemList.RemoveAt(i); }
            for (int i = markers.Count - 1; i >= 0; i--)
                if (markers[i].transform.position.y < lim) { Destroy(markers[i]); markers.RemoveAt(i); }
        }

        void UpdateVisuals(float dt)
        {
            player.position = pos;
            squash = Mathf.MoveTowards(squash, 0f, dt * 1.6f);
            Vector3 up;
            if (attached && anchor != null) up = (anchor.Pos - pos).normalized;
            else up = Vector3.Lerp(Vector3.up, vel.normalized, 0.35f).normalized;
            visual.rotation = Quaternion.Slerp(visual.rotation, Quaternion.LookRotation(Vector3.forward, up), dt * 14f);
            float st = 1f + Mathf.Clamp(vel.magnitude / MaxSpeed, 0, 1) * 0.12f;
            float sq = 1f - squash * 0.5f;
            visual.localScale = new Vector3(1f / Mathf.Sqrt(st * sq), st * sq, 1f / Mathf.Sqrt(st * sq)) * 1.45f;

            if (attached && anchor != null && player.gameObject.activeSelf)
            {
                rope.enabled = true;
                rope.SetPosition(0, pos + visual.up * 0.42f);
                rope.SetPosition(1, anchor.Pos);
                rope.widthMultiplier = 0.06f + squash * 0.06f;
            }
            else if (shotT >= 0f && shotT < 0.22f)
            {
                shotT += dt;
                float k = Mathf.Sin(shotT / 0.22f * Mathf.PI);
                rope.enabled = true;
                rope.SetPosition(0, pos);
                rope.SetPosition(1, pos + shotDir * Range * 0.6f * k);
                rope.widthMultiplier = 0.04f;
            }
            else rope.enabled = false;

            bool showHi = state == GameState.Playing && !attached && candidate != null;
            highlight.gameObject.SetActive(showHi);
            if (showHi)
            {
                highlight.position = candidate.Pos + Vector3.back * 0.05f;
                float k = 1f + Mathf.Sin(Time.time * 10f) * 0.08f;
                highlight.localScale = Vector3.one * k;
            }
        }

        void UpdateCamera(float dt)
        {
            float target = Mathf.Max(pos.y + 2.6f, goo + 7.2f);
            if (state == GameState.Title) target = pos.y + 3.2f;
            camY = Mathf.Lerp(camY, target, 1f - Mathf.Exp(-dt * 4.5f));
            camX = Mathf.Lerp(camX, pos.x * 0.12f, 1f - Mathf.Exp(-dt * 3f));
            shake = Mathf.Max(0, shake - dt * 1.8f);
            var off = (Vector3)(Random.insideUnitCircle * shake * 0.35f);
            float dist = Mathf.Clamp((HalfWidth + 0.45f) / (Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Min(cam.aspect, 0.5625f)), 15f, 24f);
            cam.transform.position = new Vector3(camX, camY, -dist) + off;
            backdrop.position = new Vector3(0, camY, 18f);
            backMat.SetFloat("_CamY", camY);
            wallL.position = new Vector3(0, Mathf.Round(camY / 4f) * 4f, 0);
            wallR.position = wallL.position;
        }

        // ---------- fx ----------
        void Burst(Vector3 at, Color c, int n, float speed)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = at + (Vector3)(Random.insideUnitCircle * 0.15f);
                var v = Random.insideUnitSphere; v.z *= 0.3f;
                ep.velocity = v.normalized * speed * Random.Range(0.4f, 1f);
                ep.startColor = c;
                ep.startSize = Random.Range(0.12f, 0.3f);
                ep.startLifetime = Random.Range(0.35f, 0.7f);
                sparks.Emit(ep, 1);
            }
        }

        // ---------- UI ----------
        void BuildUI()
        {
            var cgo = new GameObject("UI", typeof(RectTransform));
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();
            canvasRt = (RectTransform)cgo.transform;

            dangerGlow = UIKit.Img("Danger", cgo.transform, UIKit.VGrad, new Color(0.6f, 1f, 0.3f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 160), new Vector2(1080, 320));
            dangerGlow.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            dangerGlow.rectTransform.anchorMin = new Vector2(0, 0); dangerGlow.rectTransform.anchorMax = new Vector2(1, 0);
            dangerGlow.rectTransform.sizeDelta = new Vector2(0, 320);

            hud = new GameObject("HUD", typeof(RectTransform)); hud.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)hud.transform);
            heightText = UIKit.Text("Height", hud.transform, "0 m", 120, Color.white, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(800, 150));
            bestText = UIKit.Text("Best", hud.transform, "", 40, new Color(0.8f, 0.75f, 1f, 0.85f), new Vector2(0.5f, 1f), new Vector2(0, -245), new Vector2(800, 60));
            UIKit.Img("GemIcon", hud.transform, UIKit.Diamond, Hex("#ffd84a"), new Vector2(1f, 1f), new Vector2(-190, -95), new Vector2(54, 64));
            gemText = UIKit.Text("Gems", hud.transform, "0", 64, Hex("#ffe14a"), new Vector2(1f, 1f), new Vector2(-85, -95), new Vector2(150, 80), true, TextAlignmentOptions.Left);
            gemText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            chainText = UIKit.Text("Chain", hud.transform, "", 76, Hex("#ff7ae6"), new Vector2(0.5f, 1f), new Vector2(0, -360), new Vector2(900, 100));
            dangerText = UIKit.Text("DangerText", hud.transform, "GOO RISING!", 54, Hex("#b6ff6a"), new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(900, 80));

            bannerText = UIKit.Text("Banner", cgo.transform, "", 104, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1060, 140));
            bannerSub = UIKit.Text("BannerSub", cgo.transform, "", 44, new Color(0.85f, 0.9f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 175), new Vector2(1000, 70));

            // title
            titleScreen = new GameObject("Title", typeof(RectTransform)); titleScreen.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)titleScreen.transform);
            UIKit.Img("Glow", titleScreen.transform, UIKit.Glow, new Color(0.55f, 0.25f, 1f, 0.45f), new Vector2(0.5f, 1f), new Vector2(0, -420), new Vector2(1100, 700));
            UIKit.Text("T1", titleScreen.transform, "TETHER", 190, Hex("#7cf6ff"), new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(1060, 220));
            UIKit.Text("T2", titleScreen.transform, "TOWER", 190, Hex("#ff6fe0"), new Vector2(0.5f, 1f), new Vector2(0, -520), new Vector2(1060, 220));
            UIKit.Text("How1", titleScreen.transform, "HOLD  to grab a ring", 50, Color.white, new Vector2(0.5f, 0f), new Vector2(0, 520), new Vector2(1000, 70));
            UIKit.Text("How2", titleScreen.transform, "LET GO  to fly up", 50, Color.white, new Vector2(0.5f, 0f), new Vector2(0, 450), new Vector2(1000, 70));
            UIKit.Text("How3", titleScreen.transform, "Outrun the goo!", 44, Hex("#b6ff6a"), new Vector2(0.5f, 0f), new Vector2(0, 380), new Vector2(1000, 70));
            tapText = UIKit.Text("Tap", titleScreen.transform, "TAP & HOLD TO START", 60, Hex("#ffe14a"), new Vector2(0.5f, 0f), new Vector2(0, 230), new Vector2(1000, 90));
            if (best > 0) UIKit.Text("TBest", titleScreen.transform, "BEST  " + best.ToString("N0"), 42, new Color(0.8f, 0.75f, 1f, 0.9f), new Vector2(0.5f, 0f), new Vector2(0, 140), new Vector2(800, 60));

            // end
            endScreen = new GameObject("End", typeof(RectTransform)); endScreen.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)endScreen.transform);
            var panel = UIKit.Img("Panel", endScreen.transform, UIKit.Rounded, new Color(0.06f, 0.03f, 0.16f, 0.88f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(860, 900));
            UIKit.Img("PanelEdge", endScreen.transform, UIKit.Rounded, new Color(1f, 0.31f, 0.85f, 0.0f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(870, 910));
            UIKit.Text("ETitle", panel.transform, "YOU CLIMBED", 54, new Color(0.85f, 0.8f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(800, 80));
            endHeight = UIKit.Text("EHeight", panel.transform, "0 m", 170, Hex("#7cf6ff"), new Vector2(0.5f, 1f), new Vector2(0, -270), new Vector2(820, 210));
            endGems = UIKit.Text("EGems", panel.transform, "", 44, Hex("#ffe14a"), new Vector2(0.5f, 1f), new Vector2(0, -420), new Vector2(820, 70));
            endScore = UIKit.Text("EScore", panel.transform, "", 74, Color.white, new Vector2(0.5f, 1f), new Vector2(0, -540), new Vector2(820, 100));
            endBest = UIKit.Text("EBest", panel.transform, "", 50, Color.white, new Vector2(0.5f, 1f), new Vector2(0, -640), new Vector2(820, 80));
            endTap = UIKit.Text("ETap", panel.transform, "TAP TO CLIMB AGAIN", 54, Hex("#ffe14a"), new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(820, 80));
        }

        void Banner(string big, string sub, float seconds)
        {
            bannerText.text = big; bannerSub.text = sub; bannerT = seconds;
            bannerText.transform.localScale = Vector3.one * 1.4f;
        }

        void ShowChain()
        {
            chainText.text = "CHAIN x" + chain;
            chainT = 1.1f;
            chainText.transform.localScale = Vector3.one * 1.5f;
        }

        void Float(Vector3 world, string text, Color c, float size)
        {
            var t = floatPool.Count > 0 ? floatPool.Dequeue() : UIKit.Text("Float", canvas.transform, "", size, c, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500, 100));
            t.gameObject.SetActive(true);
            t.text = text; t.color = c; t.fontSize = size;
            floats.Add((t, world, 0f));
        }

        void UpdateUI(float dt)
        {
            if (state == GameState.Playing)
            {
                heightText.text = Mathf.FloorToInt(Height) + " m";
                bestText.text = best > 0 ? "BEST " + best.ToString("N0") + "   ·   SCORE " + Score.ToString("N0") : "SCORE " + Score.ToString("N0");
                gemText.text = gems.ToString();
                if (Height >= nextMilestone)
                {
                    Banner(Mathf.RoundToInt(nextMilestone) + " M!", nextMilestone >= 100 ? "the goo is speeding up" : "keep climbing", 1.4f);
                    sfx.Milestone();
                    nextMilestone += 50f;
                }
                float gap = pos.y - goo;
                float danger = Mathf.Clamp01((6f - gap) / 4f);
                var dc = dangerGlow.color; dc.a = danger * (0.45f + 0.25f * Mathf.Sin(Time.time * 12f)); dangerGlow.color = dc;
                dangerText.gameObject.SetActive(danger > 0.35f && aliveTime > 3f);
                if (dangerText.gameObject.activeSelf) dangerText.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 12f) * 0.06f);
            }
            else
            {
                var dc = dangerGlow.color; dc.a = Mathf.MoveTowards(dc.a, 0f, dt * 2f); dangerGlow.color = dc;
            }

            if (bannerT > 0f)
            {
                bannerT -= dt;
                float a = Mathf.Clamp01(bannerT / 0.3f);
                bannerText.alpha = a; bannerSub.alpha = a;
                bannerText.transform.localScale = Vector3.Lerp(bannerText.transform.localScale, Vector3.one, dt * 12f);
            }
            else { bannerText.alpha = 0; bannerSub.alpha = 0; }

            if (chainT > 0f)
            {
                chainT -= dt;
                chainText.alpha = Mathf.Clamp01(chainT / 0.3f);
                chainText.transform.localScale = Vector3.Lerp(chainText.transform.localScale, Vector3.one, dt * 12f);
            }
            else chainText.alpha = 0f;

            if (state == GameState.Title) tapText.alpha = 0.6f + 0.4f * Mathf.Sin(Time.time * 5f);
            if (state == GameState.Over) endTap.alpha = endT > 0.6f ? 0.6f + 0.4f * Mathf.Sin(Time.time * 5f) : 0.2f;

            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                f.age += dt;
                if (f.age > 0.9f) { f.t.gameObject.SetActive(false); floatPool.Enqueue(f.t); floats.RemoveAt(i); continue; }
                var sp = cam.WorldToScreenPoint(f.world + Vector3.up * f.age * 1.4f);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out var lp);
                f.t.rectTransform.anchoredPosition = lp;
                f.t.alpha = 1f - Mathf.Clamp01((f.age - 0.5f) / 0.4f);
                f.t.transform.localScale = Vector3.one * (1f + Mathf.Max(0, 0.15f - f.age) * 3f);
                floats[i] = f;
            }
        }

        // ---------- bot (playtests and filming) ----------
        public float botReleaseBias = 0.55f;
        void BotThink()
        {
            if (state == GameState.Title) { botHold = !botHold; return; }
            if (state != GameState.Playing) { botHold = false; return; }
            if (attached && anchor != null)
            {
                var a = anchor.Pos;
                bool crumbling = anchor.crumble > 0f && anchor.crumble < 0.15f;
                bool go = false;
                if (vel.y > 1.5f)
                {
                    // predict the flight after letting go and let go when it passes close to a higher ring
                    var v = vel; v.y += 2.6f; v *= 1.05f;
                    if (anchor.kind == PegKind.Boost) v.y = Mathf.Max(v.y, 0f) + 11f;
                    float lim = HalfWidth - PlayerR;
                    foreach (var p in pegs)
                    {
                        if (p.broken || p.basePos.y < a.y + 1f || p.basePos.y > a.y + 12f) continue;
                        for (float t = 0.05f; t < 1.1f; t += 0.05f)
                        {
                            var q = pos + v * t + 0.5f * Gravity * t * t * Vector3.up;
                            if (Mathf.Abs(q.x) > lim) break;
                            if ((q - p.Pos).sqrMagnitude < 1.7f * 1.7f && q.y < p.Pos.y + 0.5f) { go = true; break; }
                        }
                        if (go) break;
                    }
                    if (!go && vel.y > 3f && pos.y > a.y - ropeLen * botReleaseBias && Mathf.Abs(vel.x) > 1.5f) go = true;
                }
                botHold = !(go || crumbling);
            }
            else
            {
                FindCandidate();
                botHold = candidate != null && candidate.Pos.y > pos.y + 0.4f && vel.y < 4f;
            }
        }
    }
}
