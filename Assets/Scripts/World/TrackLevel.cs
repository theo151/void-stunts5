using System.Collections.Generic;
using UnityEngine;

namespace VoidStunts
{
    /// <summary>A driven line: arc-length samples with a banked frame. The main circuit is closed; branches are open.</summary>
    public class Track
    {
        public readonly List<Vector3> p = new(), t = new(), r = new(), u = new();
        public readonly List<float> s = new(), w = new();
        public readonly List<int> flag = new();
        public readonly List<int> cps = new();      // checkpoint sample indices (main only); cps[0] is start/finish
        public float length; public int laps = 3; public bool closed = true; public string name = "main";
        public int Count => p.Count;
        public int Wrap(int i) => closed ? ((i % Count) + Count) % Count : Mathf.Clamp(i, 0, Count - 1);
        public (Vector3 pos, float yaw) Spawn(int sample, float back = 0)
        {
            int i = Wrap(sample - Mathf.RoundToInt(back / 2f));
            var f = t[i]; return (p[i] + u[i] * .9f, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg);
        }
    }

    /// <summary>
    /// VOID LINE — a 3.6 km time-trial circuit through the dusk megacity, built to give choices:
    ///  · OVER / UNDER: right after the start the line splits — stay up and crest the overpass, or take the left fork down
    ///    through the market underpass, which ducks beneath the main deck and rejoins from the right.
    ///  · HELIX round a tower, then the BIG-AIR LANE (left-lane pad + kicker) or the plain lip over the ROOFTOP GAP.
    ///  · The PIPE: the tunnel under the megastructure is a full tube — ride the walls and the ceiling at speed.
    ///  · PLAZA SHORTCUT: a marked left lane, pad and kicker jump a 300 m detour (miss it and you just drive the detour).
    ///  · The WALL: on the long west straight a quarter-pipe rises into a building facade — ride it through the rings.
    /// Boost pads that serve a jump sit only in their own marked lane, so staying in the right lane never sends you flying.
    /// </summary>
    public class TrackLevel : Level
    {
        public override string Id => "voidline";
        public override string Name => "VOID LINE";
        public override string Blurb => "3.6 KM · FORKS · PIPE · WALL";
        public override bool IsRace => true;
        public override int Atmosphere => 5; // EMBER
        public override (string, string)[] Goals => new[] {
            ("lap", "FINISH A LAP"), ("under", "TAKE THE UNDERPASS"), ("shortcut", "LAND THE PLAZA SHORTCUT"), ("pipe_top", "RIDE THE PIPE CEILING"),
            ("wall", "WALL-RIDE THE FACADE"), ("gap", "CLEAR THE ROOFTOP GAP") };

        public const int GAP = 1, PIPE = 2, OPENL = 4, OPENR = 8, WALLR = 16, LANE = 32;
        public Track track; public readonly List<Track> paths = new();
        LevelContext C; MeshKit K;
        Material kerbR, kerbW, paint, water, signMat07, signMat239, signEmb, banner, bannerSector;
        int shortcutI = -1, rejoinI = -1, gapI = -1, airI = -1; Vector3 kicker, kickDir, airKicker;
        (int a, int b) forkA, joinA;  // main sample ranges where the underpass runs alongside
        readonly List<int> padAt = new();
        readonly Dictionary<long, List<(int path, int i)>> grid = new();
        readonly List<Vector4> keepOut = new();   // x, z, radius — billboards and special structures towers must avoid

        struct T { public Vector3 p; public string f; public T(float x, float z, float y, string f) { p = new Vector3(x, y, z); this.f = f; } }
        // main circuit: P pad · G gap after · T pipe · W wall-ride (right) · S shortcut lip · R shortcut rejoin · A big-air lane
        static readonly T[] CP = {
            new T(0f, -120f, 40f, ""), new T(0f, -60f, 40f, "P"), new T(0f, -10f, 43f, ""), new T(0f, 40f, 47f, ""), new T(0f, 95f, 44.5f, ""), new T(0f, 150f, 41f, ""),
            new T(30f, 250f, 43f, ""), new T(100f, 290f, 46f, ""), new T(170f, 290f, 49f, ""),
            new T(250f, 292f, 52f, ""), new T(291f, 309f, 55.4f, ""), new T(308f, 350f, 58.8f, ""), new T(291f, 391f, 62.2f, ""), new T(250f, 408f, 65.6f, ""), new T(209f, 391f, 69f, ""), new T(192f, 350f, 72.4f, ""), new T(209f, 309f, 75.8f, ""), new T(250f, 292f, 79.2f, ""),
            new T(310f, 292f, 82f, ""), new T(370f, 292f, 82f, "A"), new T(440f, 292f, 82f, ""), new T(470f, 292f, 83.2f, "G"), new T(500f, 292f, 77f, ""), new T(560f, 300f, 73f, ""),
            new T(620f, 340f, 67f, ""), new T(650f, 410f, 60f, ""), new T(650f, 480f, 54f, "T"), new T(640f, 560f, 50f, "T"), new T(610f, 640f, 47f, "T"), new T(560f, 690f, 45f, ""),
            new T(490f, 700f, 44f, ""), new T(430f, 670f, 43f, ""), new T(370f, 700f, 42f, ""), new T(300f, 700f, 42f, ""), new T(185f, 700f, 44f, "S"),
            new T(165f, 735f, 42f, ""), new T(145f, 785f, 38f, ""), new T(115f, 805f, 34f, ""), new T(88f, 785f, 30f, ""), new T(80f, 745f, 27f, ""), new T(72f, 708f, 25f, ""), new T(20f, 700f, 25f, "R"),
            new T(-70f, 690f, 26f, ""), new T(-150f, 650f, 27f, ""), new T(-185f, 560f, 28f, "W"), new T(-180f, 420f, 29f, "PW"), new T(-170f, 280f, 30f, "W"), new T(-160f, 140f, 32f, ""),
            new T(-150f, 10f, 33f, ""), new T(-130f, -100f, 35f, ""), new T(-90f, -170f, 37f, ""), new T(-35f, -190f, 39f, ""),
        };
        const float W = 16, STEP = 2, HW = W / 2;

        public override bool Gap(AirInfo a, Vector3 land)
        {
            if (gapI < 0) return false;
            var g = track.p[gapI]; return (a.start - g).magnitude < 60 && land.x > g.x + 22 && Mathf.Abs(land.z - g.z) < 20;
        }
        public override string Where(Vector3 pos)
        {
            if (paths.Count < 2) return null; var br = paths[1]; int m = br.Count / 2;
            return (pos - br.p[m]).sqrMagnitude < 100 ? "under" : null;
        }
        public override string Special(AirInfo a, Vector3 land)
        {
            if (shortcutI >= 0 && rejoinI >= 0 && (a.start - kicker).magnitude < 30)
                for (int k = -40; k <= 60; k += 4) { var p = track.p[track.Wrap(rejoinI + k)]; if ((land - p).magnitude < 16) return "shortcut"; }
            return null;
        }

        // ================================================================ build
        public override void Build(LevelContext c)
        {
            C = c; K = c.kit; K.chunkSize = 220; c.extent = 1100;
            kerbR = Lib.Surf(null, 1, new Color(.72f, .12f, .1f), .6f, 0, false, 0); kerbR.name = "KerbRed";
            kerbW = Lib.Surf(null, 1, new Color(.9f, .88f, .84f), .6f, 0, false, 0); kerbW.name = "KerbWhite";
            paint = Lib.Surf(null, 1, new Color(.92f, .9f, .85f), .55f, 0, false, 0); paint.name = "Paint";
            water = Lib.Surf(null, 1, new Color(.1f, .085f, .09f), .08f, .2f, false, 0); water.name = "Water";
            signMat07 = SignMat("sign_07", 1.1f); signMat239 = SignMat("sign_239", 1.1f); signEmb = SignMat("sign_emblem", .9f); banner = SignMat("banner_voidline", 1.4f); bannerSector = SignMat("banner_sector", 1.2f);
            SampleMain(); BuildUnderpass(); Index(); Checkpoints();
            foreach (var path in paths) Ribbon(path);
            Pipe(); WallRide(); Pylons(); Gantries(); Shortcut(); BigAir(); Gores(); Billboards(); Bridges(); Towers(); Mega(); Planting(); Floor(); Life();
            var (sp, yaw) = track.Spawn(track.cps[0], 8); c.spawn = sp; c.spawnYaw = yaw;
        }
        static Material SignMat(string tex, float glow)
        {
            var m = new Material(Lib.Emissive) { name = tex }; m.SetTexture("_BaseMap", Lib.Tex(tex)); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Intensity", glow); m.SetFloat("_FarDim", .35f); return m;
        }

        // ---------------------------------------------------------------- sampling
        static Vector3 CatRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t0 = 0, t1 = t0 + Mathf.Sqrt(Vector3.Distance(p0, p1)), t2 = t1 + Mathf.Sqrt(Vector3.Distance(p1, p2)), t3 = t2 + Mathf.Sqrt(Vector3.Distance(p2, p3));
            if (t1 - t0 < 1e-4f) t1 = t0 + 1e-4f; if (t2 - t1 < 1e-4f) t2 = t1 + 1e-4f; if (t3 - t2 < 1e-4f) t3 = t2 + 1e-4f;
            float tt = Mathf.Lerp(t1, t2, t);
            var A1 = (t1 - tt) / (t1 - t0) * p0 + (tt - t0) / (t1 - t0) * p1; var A2 = (t2 - tt) / (t2 - t1) * p1 + (tt - t1) / (t2 - t1) * p2; var A3 = (t3 - tt) / (t3 - t2) * p2 + (tt - t2) / (t3 - t2) * p3;
            var B1 = (t2 - tt) / (t2 - t0) * A1 + (tt - t0) / (t2 - t0) * A2; var B2 = (t3 - tt) / (t3 - t1) * A2 + (tt - t1) / (t3 - t1) * A3;
            return (t2 - tt) / (t2 - t1) * B1 + (tt - t1) / (t2 - t1) * B2;
        }
        /// <summary>Catmull–Rom through points (closed or open), resampled every 2 m. Returns positions and the control index each came from.</summary>
        public static (List<Vector3> pts, List<int> ci) Resample(IList<Vector3> cp, bool closed)
        {
            var raw = new List<Vector3>(); var rci = new List<int>(); int n = cp.Count; int segs = closed ? n : n - 1;
            Vector3 Get(int i) => closed ? cp[((i % n) + n) % n] : cp[Mathf.Clamp(i, 0, n - 1)];
            for (int i = 0; i < segs; i++) for (int k = 0; k < 40; k++) { raw.Add(CatRom(Get(i - 1), Get(i), Get(i + 1), Get(i + 2), k / 40f)); rci.Add(i); }
            if (!closed) { raw.Add(cp[n - 1]); rci.Add(n - 1); }
            var pts = new List<Vector3>(); var ci = new List<int>(); float acc = 0, next = 0; int rc = raw.Count, lim = closed ? rc : rc - 1;
            for (int i = 0; i < lim; i++)
            {
                var a = raw[i]; var b = raw[(i + 1) % rc]; float L = Vector3.Distance(a, b);
                while (next <= acc + L) { pts.Add(Vector3.Lerp(a, b, (next - acc) / Mathf.Max(1e-4f, L))); ci.Add(rci[i]); next += STEP; }
                acc += L;
            }
            return (pts, ci);
        }
        /// <summary>Tangents, auto-banking from turn rate (smoothed), right/up frames. Samples in [lockA, lockB) keep their frames.</summary>
        public static void Frames(Track tr, int lockA = -1, int lockB = -1, int lockC = -1, int lockD = -1)
        {
            int N = tr.Count; var head = new float[N]; bool locked(int i) => (i >= lockA && i < lockB) || (i >= lockC && i < lockD);
            var tt = new Vector3[N];
            for (int i = 0; i < N; i++) { var d = tr.p[tr.Wrap(i + 1)] - tr.p[tr.Wrap(i - 1)]; tt[i] = d.normalized; head[i] = Mathf.Atan2(d.x, d.z); }
            var bank = new float[N];
            for (int i = 0; i < N; i++)
            {
                float dh = Mathf.DeltaAngle(head[tr.Wrap(i - 6)] * Mathf.Rad2Deg, head[tr.Wrap(i + 6)] * Mathf.Rad2Deg) * Mathf.Deg2Rad / (12 * STEP);
                bank[i] = Mathf.Clamp(dh * 620, -13, 13);
            }
            for (int pass = 0; pass < 3; pass++) { var b2 = (float[])bank.Clone(); for (int i = 0; i < N; i++) bank[i] = (b2[tr.Wrap(i - 2)] + b2[tr.Wrap(i - 1)] + b2[i] + b2[tr.Wrap(i + 1)] + b2[tr.Wrap(i + 2)]) / 5; }
            for (int i = 0; i < N; i++)
            {
                if (locked(i) && i < tr.t.Count) continue;
                var t = tt[i]; var right = Vector3.Cross(Vector3.up, t).normalized; var up = Vector3.Cross(t, right).normalized;
                var q = Quaternion.AngleAxis(-bank[i], t);
                if (i < tr.t.Count) { tr.t[i] = t; tr.r[i] = q * right; tr.u[i] = q * up; } else { tr.t.Add(t); tr.r.Add(q * right); tr.u.Add(q * up); }
            }
        }

        void SampleMain()
        {
            track = new Track { name = "main" }; paths.Add(track);
            var cp = new List<Vector3>(); foreach (var c in CP) cp.Add(c.p);
            var (pts, ci) = Resample(cp, true); int last = -1;
            for (int i = 0; i < pts.Count; i++)
            {
                track.p.Add(pts[i]); track.s.Add(i * STEP); track.w.Add(W); string f = CP[ci[i]].f; int flag = 0;
                if (f.Contains("G")) flag |= GAP; if (f.Contains("T")) flag |= PIPE; if (f.Contains("W")) flag |= WALLR;
                track.flag.Add(flag);
                if (ci[i] != last)
                {
                    last = ci[i];
                    if (f.Contains("S") && shortcutI < 0) shortcutI = i; if (f.Contains("R") && rejoinI < 0) rejoinI = i;
                    if (f.Contains("G") && gapI < 0) gapI = i; if (f.Contains("A") && airI < 0) airI = i; if (f.Contains("P")) padAt.Add(i);
                }
            }
            track.length = track.Count * STEP; Frames(track);
            // the wall-ride runs on the right: no parapet there
            for (int i = 0; i < track.Count; i++) if ((track.flag[i] & WALLR) != 0) track.flag[i] |= OPENR;
        }

        int Nearest(Track tr, Vector3 q) { int best = 0; float bd = 1e9f; for (int i = 0; i < tr.Count; i++) { float d = (tr.p[i] - q).sqrMagnitude; if (d < bd) { bd = d; best = i; } } return best; }

        /// <summary>
        /// The underpass, laid out like a real highway split. It runs edge-to-edge alongside the main deck (sharing its exact edge
        /// vertices), then eases away on smooth curves — every offset starts and ends with zero slope, so there are no kinks —
        /// dips under the overpass crest, crosses beneath it and eases back in alongside on the other side. Between the decks a
        /// hatched gore surface fills the V until a barrier nose, so there is never a hole between the two roads.
        /// </summary>
        const float FZ0 = -84, FZ1 = -50, CZ0 = 140, CZ1 = 158, GORE = 7.5f; const int TAPER = 16;
        // smootherstep: zero slope AND zero curvature at both ends, so the split eases in and out with no sudden steering change
        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * t * (t * (t * 6 - 15) + 10); }
        /// <summary>Lateral offset of the underpass centreline from the main centreline (− = left).</summary>
        static float OffX(float z) => z < FZ1 ? -W : z < -10 ? -W - 10 * SS(FZ1, -10, z) : z < 100 ? -W - 10 + 52 * SS(-10, 100, z) : z < CZ0 ? W + 10 - 10 * SS(100, CZ0, z) : W;
        /// <summary>How far the underpass sits below the main deck.</summary>
        static float Dip(float z) => 11 * (SS(-45, 48, z) - SS(52, 138, z));
        (Vector3 p, Vector3 r, Vector3 u) MainAtZ(float z)
        {
            // the main line runs straight up +z here: interpolate between the two samples that bracket z
            int i = Nearest(track, new Vector3(0, 40, z)); int j = track.p[i].z <= z ? i : i - 1; j = Mathf.Clamp(j, 0, track.Count - 2);
            float t = Mathf.InverseLerp(track.p[j].z, track.p[j + 1].z, z);
            return (Vector3.Lerp(track.p[j], track.p[j + 1], t), Vector3.Lerp(track.r[j], track.r[j + 1], t).normalized, Vector3.Lerp(track.u[j], track.u[j + 1], t).normalized);
        }
        Vector3 UnderAt(float z) { var (p, r, _) = MainAtZ(z); return p + r * OffX(z) + Vector3.down * Dip(z); }
        readonly List<(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)> goreQuads = new();
        readonly List<(Vector3 p, Vector3 t, float side)> noses = new();

        void BuildUnderpass()
        {
            forkA = (Nearest(track, new Vector3(0, 40, FZ0)), Nearest(track, new Vector3(0, 40, FZ1)));
            joinA = (Nearest(track, new Vector3(0, 41, CZ0)), Nearest(track, new Vector3(0, 41, CZ1)));
            var br = new Track { closed = false, name = "under" };
            void Alongside(int a, int b, float side)
            {
                for (int i = a; i <= b; i++) { br.p.Add(track.p[i] + track.r[i] * side * W); br.t.Add(track.t[i]); br.r.Add(track.r[i]); br.u.Add(track.u[i]); br.flag.Add(side < 0 ? OPENR : OPENL); }
            }
            Alongside(forkA.a, forkA.b, -1); int lockEnd = br.Count;
            // the middle: the offset functions, stepped by ~2 m of the branch's own length
            float z = track.p[forkA.b].z, zEnd = track.p[joinA.a].z; var prev = br.p[^1];
            while (true)
            {
                float dz = .25f, zz = z; Vector3 q = prev;
                while (zz < zEnd) { zz += dz; q = UnderAt(zz); if (Vector3.Distance(q, prev) >= STEP) break; }
                if (zz >= zEnd - 1f) break;
                z = zz; prev = q; br.p.Add(q); br.t.Add(Vector3.forward); br.r.Add(Vector3.right); br.u.Add(Vector3.up); br.flag.Add(0);
            }
            int lockStart2 = br.Count;
            Alongside(joinA.a, joinA.b, 1);
            for (int i = 0; i < br.Count; i++) { br.s.Add(i * STEP); br.w.Add(W); }
            br.length = br.Count * STEP;
            Frames(br, 0, lockEnd, lockStart2, br.Count);
            paths.Add(br);
            // where the decks are still close, the facing sides stay open and a gore surface fills between them
            for (int i = lockEnd; i < lockStart2; i++)
            {
                float gap = Mathf.Abs(OffX(br.p[i].z)) - W;
                if (gap < GORE) br.flag[i] |= OffX(br.p[i].z) < 0 ? OPENR : OPENL;
            }
            for (int i = 0; i < track.Count; i++)
            {
                float zz = track.p[i].z; if (i < forkA.a || i > joinA.b || Mathf.Abs(track.p[i].x) > 4) continue;
                float gap = Mathf.Abs(OffX(zz)) - W;
                if (zz < 40 && gap < GORE) track.flag[i] |= OPENL;
                if (zz > 40 && gap < GORE) track.flag[i] |= OPENR;
            }
            // gore surfaces, built along the branch's own samples so both edges are the decks' exact edges
            for (int i = lockEnd - 1; i < lockStart2; i++)
            {
                float z0 = br.p[i].z, z1 = br.p[i + 1].z; float g0 = Mathf.Abs(OffX(z0)) - W, g1 = Mathf.Abs(OffX(z1)) - W;
                if (g0 > GORE + .01f && g1 > GORE + .01f) continue;
                float side = OffX(z0) < 0 ? -1 : 1;
                var (m0, r0, _) = MainAtZ(z0); var (m1, r1, _) = MainAtZ(z1);
                Vector3 a0 = m0 + r0 * side * HW, a1 = m1 + r1 * side * HW, b0 = br.p[i] - br.r[i] * side * HW, b1 = br.p[i + 1] - br.r[i + 1] * side * HW;
                goreQuads.Add((a0, a1, b0, b1));
            }
            // lane-gain tapers: the extra lane widens out of the main deck before the split and narrows back in after the merge
            for (int i = forkA.a - TAPER; i < forkA.a; i++) track.flag[i] |= OPENL;
            for (int i = joinA.b + 1; i <= joinA.b + TAPER; i++) track.flag[i] |= OPENR;
            // the barrier noses where the gap reaches GORE
            for (int i = lockEnd; i < lockStart2 - 1; i++)
            {
                float g0 = Mathf.Abs(OffX(br.p[i].z)) - W, g1 = Mathf.Abs(OffX(br.p[i + 1].z)) - W;
                if ((g0 < GORE) != (g1 < GORE))
                {
                    float side = OffX(br.p[i].z) < 0 ? -1 : 1; var (m, r, _) = MainAtZ(br.p[i].z);
                    var mid = (m + r * side * HW + br.p[i] - br.r[i] * side * HW) / 2; noses.Add((mid, g1 > g0 ? Vector3.forward : Vector3.back, side));
                }
            }
        }

        // ---------------------------------------------------------------- spatial index over every path
        static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;
        void Index()
        {
            for (int k = 0; k < paths.Count; k++) for (int i = 0; i < paths[k].Count; i++)
            {
                var p = paths[k].p[i]; long key = Key(Mathf.FloorToInt(p.x / 20f), Mathf.FloorToInt(p.z / 20f));
                if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<(int, int)>(); l.Add((k, i));
            }
        }
        /// <summary>Horizontal distance to the nearest sample of any path (only samples below a height; optionally ignoring one neighbourhood).</summary>
        float Clear(float x, float z, float below = 1e9f, int ignorePath = -1, int ignoreNear = -1)
        {
            float best = 1e9f; int cx = Mathf.FloorToInt(x / 20f), cz = Mathf.FloorToInt(z / 20f);
            for (int a = -3; a <= 3; a++) for (int b = -3; b <= 3; b++)
                if (grid.TryGetValue(Key(cx + a, cz + b), out var l))
                    foreach (var (k, i) in l)
                    {
                        var q = paths[k].p[i]; if (q.y > below) continue; if (k == ignorePath && Mathf.Abs(i - ignoreNear) < 12) continue;
                        float d = new Vector2(q.x - x, q.z - z).magnitude; if (d < best) best = d;
                    }
            foreach (var ko in keepOut) { float d = new Vector2(ko.x - x, ko.y - z).magnitude - ko.z; if (d < best) best = Mathf.Max(0, d); }
            return best;
        }
        bool Busy(float x, float z, float y0, float y1, float rad)
        {
            int cx = Mathf.FloorToInt(x / 20f), cz = Mathf.FloorToInt(z / 20f);
            for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++)
                if (grid.TryGetValue(Key(cx + a, cz + b), out var l))
                    foreach (var (k, i) in l) { var q = paths[k].p[i]; if (q.y > y0 && q.y < y1 && new Vector2(q.x - x, q.z - z).magnitude < rad) return true; }
            return false;
        }

        // ---------------------------------------------------------------- checkpoints
        bool Skip(int i)
        {
            if ((track.flag[i] & GAP) != 0) return true;
            if (shortcutI >= 0 && rejoinI > shortcutI && i > shortcutI - 10 && i < rejoinI + 10) return true;
            if (gapI >= 0 && Mathf.Abs(i - gapI) < 25) return true;
            if (i > forkA.a - TAPER - 6 && i < joinA.b + TAPER + 6) return true;     // the over/under split: either way is fine
            if ((track.flag[i] & PIPE) != 0) return true;               // gates in a pipe would be ridden on the ceiling
            return false;
        }
        void Checkpoints()
        {
            int N = track.Count; var ok = new List<int>(); for (int i = 0; i < N; i++) if (i == 0 || !Skip(i)) ok.Add(i);
            for (int k = 0; k < 10; k++) track.cps.Add(ok[Mathf.RoundToInt(k * ok.Count / 10f) % ok.Count]);
        }

        // ================================================================ road ribbon (any path)
        void Ribbon(Track tr)
        {
            int N = tr.Count, segs = tr.closed ? N : N - 1; var colV = new List<Vector3>(); var colT = new List<int>(); int since = 0;
            void ColQuad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d) { int j = colV.Count; colV.Add(a); colV.Add(b); colV.Add(cc); colV.Add(d); colT.AddRange(new[] { j, j + 2, j + 1, j, j + 3, j + 2, j, j + 1, j + 2, j, j + 2, j + 3 }); }
            void Flush()
            {
                if (colT.Count == 0) return;
                var go = new GameObject("track"); go.transform.SetParent(K.colliders, false);
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(colV); m.SetTriangles(colT, 0); m.RecalculateNormals();
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = m; mc.sharedMaterial = K.worldPhys;
                var st = go.AddComponent<SurfaceTag>(); st.tagName = "track"; st.safe = true;
                colV.Clear(); colT.Clear(); since = 0;
            }
            for (int i = 0; i < segs; i++)
            {
                int j = tr.Wrap(i + 1); int fl = tr.flag[i];
                if ((fl & (GAP | PIPE)) != 0) { Flush(); continue; }
                Vector3 p0 = tr.p[i], p1 = tr.p[j], r0 = tr.r[i], r1 = tr.r[j], u0 = tr.u[i], u1 = tr.u[j];
                float s0 = tr.s[i], s1 = s0 + STEP;
                K.RawQuad(Lib.Asphalt, p0 - r0 * HW, p0 + r0 * HW, p1 + r1 * HW, p1 - r1 * HW, u0, u0, u1, u1, new Vector2(-HW, s0), new Vector2(HW, s0), new Vector2(HW, s1), new Vector2(-HW, s1));
                ColQuad(p0 - r0 * HW, p0 + r0 * HW, p1 + r1 * HW, p1 - r1 * HW);
                // centre dashes; edge lines (not where a neighbouring deck continues the surface)
                if (((int)(s0 / 4)) % 2 == 0) Line(p0, p1, r0, r1, u0, u1, 0, .12f, paint);
                if ((fl & OPENL) == 0 || (fl & WALLR) != 0) Line(p0, p1, r0, r1, u0, u1, -(HW - .9f), .1f, paint);
                if ((fl & OPENR) == 0 || (fl & WALLR) != 0) Line(p0, p1, r0, r1, u0, u1, HW - .9f, .1f, paint);
                if ((fl & (OPENL | OPENR)) != 0 && (fl & WALLR) == 0 && ((int)(s0 / 3)) % 2 == 0) Line(p0, p1, r0, r1, u0, u1, (fl & OPENL) != 0 ? -HW + .05f : HW - .05f, .12f, paint);  // dashed seam where two decks meet
                if ((fl & LANE) != 0 && ((int)(s0 / 2)) % 2 == 0) Line(p0, p1, r0, r1, u0, u1, -.05f, .16f, Lib.LedVolt);   // jump-lane divider glows
                // kerbs on the inside of tight corners
                float turn = Vector3.Dot(Vector3.Cross(tr.t[tr.Wrap(i - 4)], tr.t[tr.Wrap(i + 4)]), Vector3.up);
                if (Mathf.Abs(turn) > .09f)
                {
                    float sd = turn > 0 ? 1 : -1; var mat = ((int)(s0 / 2)) % 2 == 0 ? kerbR : kerbW;
                    if ((sd < 0 ? fl & OPENL : fl & OPENR) == 0) Line(p0, p1, r0, r1, u0, u1, sd * (HW - .75f), .75f, mat, .035f);
                }
                // parapets, deck flanks, underside, LED strip
                foreach (var sd in new[] { -1f, 1f })
                {
                    bool open = sd < 0 ? (fl & OPENL) != 0 : (fl & OPENR) != 0;
                    if (sd < 0 && tr == track && shortcutI >= 0 && i > shortcutI - 2 && i < shortcutI + 24) open = true;
                    Vector3 e0 = p0 + r0 * sd * HW, e1 = p1 + r1 * sd * HW, o0 = e0 + r0 * sd * .7f, o1 = e1 + r1 * sd * .7f;
                    bool neighbour = open && (fl & WALLR) == 0 && !(sd < 0 && tr == track && i > shortcutI - 2 && i < shortcutI + 24);
                    if (neighbour) continue;   // another deck continues here: no flank, no parapet
                    if (!open)
                    {
                        Vector3 t0 = e0 + u0 * 1.05f, t1 = e1 + u1 * 1.05f, tt0 = o0 + u0 * .9f, tt1 = o1 + u1 * .9f;
                        K.RawQuad(Lib.Concrete, e0, e1, t1, t0, -r0 * sd, -r1 * sd, -r1 * sd, -r0 * sd, new Vector2(s0, 0), new Vector2(s1, 0), new Vector2(s1, 1.05f), new Vector2(s0, 1.05f));
                        K.RawQuad(Lib.ConcreteWarm, t0, t1, tt1, tt0, u0 + r0 * sd * .5f, u1 + r1 * sd * .5f, u1 + r1 * sd * .5f, u0 + r0 * sd * .5f, new Vector2(s0, 0), new Vector2(s1, 0), new Vector2(s1, .7f), new Vector2(s0, .7f));
                        K.RawQuad(Lib.ConcreteWarm, o0 + u0 * .9f, o1 + u1 * .9f, o1 - u1 * 1.6f, o0 - u0 * 1.6f, r0 * sd, r1 * sd, r1 * sd, r0 * sd, new Vector2(s0, .9f), new Vector2(s1, .9f), new Vector2(s1, -1.6f), new Vector2(s0, -1.6f));
                        ColQuad(e0, e1, t1, t0); ColQuad(t0, t1, tt1, tt0);
                        if (((int)(s0 / 2)) % 2 == 0) K.RawQuad(Lib.LedWarm, e0 + u0 * .12f - r0 * sd * .02f, e1 + u1 * .12f - r1 * sd * .02f, e1 + u1 * .2f - r1 * sd * .02f, e0 + u0 * .2f - r0 * sd * .02f, -r0 * sd, -r1 * sd, -r1 * sd, -r0 * sd, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }
                    else if ((fl & WALLR) == 0 || sd < 0) K.RawQuad(Lib.ConcreteWarm, e0, e1, e1 - u1 * 1.6f, e0 - u0 * 1.6f, r0 * sd, r1 * sd, r1 * sd, r0 * sd, new Vector2(s0, 0), new Vector2(s1, 0), new Vector2(s1, -1.6f), new Vector2(s0, -1.6f));
                }
                // parapet end caps where a parapet starts or stops (no hollow ends)
                foreach (var sd in new[] { -1f, 1f })
                {
                    if (!Built(tr, i, sd)) continue;
                    if (!Built(tr, tr.Wrap(i - 1), sd) && (tr.closed || i > 0)) Cap(p0, r0 * sd, u0, -tr.t[i]);
                    if (!Built(tr, j, sd) && (tr.closed || j < segs)) Cap(p1, r1 * sd, u1, tr.t[i]);
                }
                // underside soffit (narrower: the deck reads chamfered from below)
                bool nbL = (fl & OPENL) != 0 && (fl & WALLR) == 0, nbR = (fl & OPENR) != 0 && (fl & WALLR) == 0;
                float wl = nbL ? HW : HW - 1, wr = nbR ? HW : HW - 1;
                Vector3 b0 = p0 - u0 * 1.6f, b1 = p1 - u1 * 1.6f;
                K.RawQuad(Lib.Dark, b0 - r0 * wl, b1 - r1 * wl, b1 + r1 * wr, b0 + r0 * wr, -u0, -u1, -u1, -u0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, .7f);
                foreach (var sd in new[] { -1f, 1f })
                {
                    if (sd < 0 ? nbL : nbR) continue;
                    K.RawQuad(Lib.Concrete, p0 + r0 * sd * (HW + .7f) - u0 * 1.6f, p1 + r1 * sd * (HW + .7f) - u1 * 1.6f, b1 + r1 * sd * (HW - 1), b0 + r0 * sd * (HW - 1), (r0 * sd - u0).normalized, (r1 * sd - u1).normalized, (r1 * sd - u1).normalized, (r0 * sd - u0).normalized, new Vector2(s0, 0), new Vector2(s1, 0), new Vector2(s1, 1), new Vector2(s0, 1), .8f);
                }
                // gap ends: a clean face and a volt lip line
                if (tr.closed && ((tr.flag[j] & GAP) != 0 || (tr.flag[tr.Wrap(i - 1)] & GAP) != 0))
                {
                    bool before = (tr.flag[j] & GAP) != 0; var pe = before ? p1 : p0; var re = before ? r1 : r0; var ue = before ? u1 : u0; var te = tr.t[i] * (before ? 1 : -1);
                    K.RawQuad(Lib.ConcreteWarm, pe - re * (HW + .7f), pe + re * (HW + .7f), pe + re * (HW + .7f) - ue * 1.6f, pe - re * (HW + .7f) - ue * 1.6f, te, te, te, te, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    K.Strip(pe - re * HW + ue * .03f, pe + re * HW + ue * .03f, ue, .5f, .02f, Lib.LedVolt);
                }
                if (++since >= 30) Flush();
            }
            Flush();
            if (tr == track)
            {
                foreach (var i in padAt) C.AddPad(track.p[i] + track.u[i] * .02f, track.t[i], 40);
            }
            else C.AddRing(tr.p[tr.Count / 2] + tr.u[tr.Count / 2] * 4.5f, tr.t[tr.Count / 2], 5.5f);   // a ring under the overpass
        }
        bool Built(Track tr, int i, float sd)
        {
            int fl = tr.flag[i]; if ((fl & (GAP | PIPE)) != 0) return false;
            bool open = sd < 0 ? (fl & OPENL) != 0 : (fl & OPENR) != 0;
            if (sd < 0 && tr == track && shortcutI >= 0 && i > shortcutI - 2 && i < shortcutI + 24) open = true;
            return !open;
        }
        void Cap(Vector3 p, Vector3 r, Vector3 u, Vector3 n)
        {
            Vector3 e = p + r * HW, top = e + u * 1.05f, cap = e + r * .7f + u * .9f, ob = e + r * .7f - u * 1.6f, ib = p + r * (HW - 1) - u * 1.6f;
            K.Tri(Lib.ConcreteWarm, e, top, cap, n, 1); K.Tri(Lib.ConcreteWarm, e, cap, ob, n, 1); K.Tri(Lib.ConcreteWarm, e, ob, ib, n, 1);
        }
        void Line(Vector3 p0, Vector3 p1, Vector3 r0, Vector3 r1, Vector3 u0, Vector3 u1, float off, float hw, Material m, float lift = .02f)
        {
            Vector3 a0 = p0 + r0 * off + u0 * lift, a1 = p1 + r1 * off + u1 * lift;
            K.RawQuad(m, a0 - r0 * hw, a0 + r0 * hw, a1 + r1 * hw, a1 - r1 * hw, u0, u0, u1, u1, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        // ================================================================ the pipe under the megastructure
        void Pipe()
        {
            int first = -1, last = -1; for (int i = 0; i < track.Count; i++) if ((track.flag[i] & PIPE) != 0) { if (first < 0) first = i; last = i; }
            if (first < 0) return; last = Mathf.Min(track.Count - 1, last + 1);
            const float R = 10.5f; const int NP = 40; float ease = 18;   // the road flows into a full tube over 18 m at either end
            var F = new List<Frame>(); var morph = new List<float>();
            for (int i = first; i <= last; i++)
            {
                F.Add(new Frame(track.p[i], track.r[i], track.u[i], track.s[i]));
                float d = Mathf.Min(track.s[i] - track.s[first], track.s[last] - track.s[i]); morph.Add(Mathf.SmoothStep(0, 1, Mathf.Clamp01(d / ease)));
            }
            // profile: angle-parametrised from the bottom centre, round clockwise (left wall → ceiling → right wall)
            IList<Vector2> Prof(int fi)
            {
                float m = morph[fi]; var o = new List<Vector2>(NP + 1);
                for (int k = 0; k <= NP; k++)
                {
                    float a = -Mathf.PI + k / (float)NP * Mathf.PI * 2;  // k 0 roof → 10 left wall → 20 floor → 30 right wall → 40 roof (normals face inside)
                    var circ = new Vector2(Mathf.Sin(a) * R, R - Mathf.Cos(a) * R);
                    // the flat road with straight walls and a flat roof at the portals (same angle mapping)
                    var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); var c0 = new Vector2(0, 4.5f);
                    float tx = Mathf.Abs(dir.x) > 1e-4f ? (HW + .7f) / Mathf.Abs(dir.x) : 1e9f, ty = dir.y < 0 ? 4.5f / -dir.y : dir.y > 0 ? 4.5f / dir.y : 1e9f;
                    var box = c0 + dir * Mathf.Min(tx, ty);
                    o.Add(Vector2.Lerp(box, circ, m));
                }
                return o;
            }
            // floor third in asphalt, the rest concrete: two sweeps over profile slices (render only) and one collider sweep
            IList<Vector2> Slice(int fi, int a, int b) { var p = Prof(fi); var o = new List<Vector2>(); for (int k = a; k <= b; k++) o.Add(p[k]); return o; }
            K.Sweep(F, fi => Slice(fi, 14, 26), Lib.Asphalt, collide: false);
            K.Sweep(F, fi => Slice(fi, 0, 14), Lib.Concrete, collide: false, uvU: .5f);
            K.Sweep(F, fi => Slice(fi, 26, NP), Lib.Concrete, collide: false, uvU: .5f);
            K.Sweep(F, Prof, Lib.Concrete, tag: "pipe", safe: true, grip: true, render: false);
            // light rings, a volt racing line along the crown, vines at the portals
            for (int fi = 0; fi < F.Count; fi += 7)
            {
                var pr = Prof(fi); var ring = new List<Vector3>(); var f = F[fi];
                foreach (int k in RingIdx(NP)) { var q = pr[k]; var nrm2 = (new Vector2(0, R) - q).normalized * .15f; ring.Add(f.p + f.r * (q.x + nrm2.x) + f.u * (q.y + nrm2.y)); }
                K.Tube(ring, .07f, 4, morph[fi] > .5f ? Lib.LedWarm : Lib.LedWhite);
            }
            for (int fi = 0; fi < F.Count - 1; fi += 2) if (morph[fi] > .9f) { var f = F[fi]; var g = F[fi + 1]; K.Strip(f.p + f.u * (2 * R - .05f), g.p + g.u * (2 * R - .05f), -f.u, .3f, .02f, Lib.LedVolt); }
            // the megastructure's base masses around the bore
            for (int i = first; i <= last; i += 12)
            {
                var p = track.p[i]; var q = Quaternion.LookRotation(new Vector3(track.t[i].x, 0, track.t[i].z), Vector3.up);
                K.ChamferBox(p + Vector3.up * 34, new Vector3(24, 12.5f, 13), q, 1.2f, Lib.FacadeDark, Lib.Moss, facade: new FacadeParams(4, 3.4f, i, 1));
                foreach (var sd in new[] { -1f, 1f }) K.ChamferBox(p + q * new Vector3(sd * 25, 0, 0) + Vector3.up * 4, new Vector3(12, 42, 13), q, 1.2f, Lib.FacadeDark, Lib.Moss, facade: new FacadeParams(4, 3.4f, i + sd, 1));
                C.Drape(p + q * new Vector3(-24, 46.6f, -13.2f), p + q * new Vector3(24, 46.6f, -13.2f), -(q * Vector3.forward), .6f);
            }
            foreach (var i in new[] { first, last })
            {
                var p = track.p[i]; var t = track.t[i] * (i == first ? 1 : -1); var r = Vector3.Cross(Vector3.up, t).normalized;
                var c = p + Vector3.up * (2 * R + 3.2f) - t * .5f;
                K.QuadUV(banner, c - r * 12 - Vector3.up * 1.5f, c + r * 12 - Vector3.up * 1.5f, c + r * 12 + Vector3.up * 1.5f, c - r * 12 + Vector3.up * 1.5f, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                C.Drape(p - r * 14 + Vector3.up * (2 * R + 1) - t * 1.2f, p + r * 14 + Vector3.up * (2 * R + 1) - t * 1.2f, -t, .9f, 2 * R - 12);
            }
        }

        static IEnumerable<int> RingIdx(int np) { for (int k = 26; k <= np; k++) yield return k; for (int k = 1; k <= 14; k++) yield return k; }   // walls and roof, never the floor

        // ================================================================ the wall: a quarter-pipe into a building facade
        void WallRide()
        {
            int N = track.Count; int a = -1;
            for (int i = 0; i <= N; i++)
            {
                bool on = i < N && (track.flag[i] & WALLR) != 0;
                if (on && a < 0) a = i;
                if (!on && a >= 0) { WallRun(a, i - 1); a = -1; }
            }
        }
        void WallRun(int a, int b)
        {
            const float QR = 7.5f, TOP = 17;
            var F = new List<Frame>(); var grow = new List<float>();
            for (int i = a; i <= b + 1 && i < track.Count; i++)
            {
                F.Add(new Frame(track.p[i], track.r[i], track.u[i], track.s[i]));
                float d = Mathf.Min(track.s[i] - track.s[a], track.s[Mathf.Min(b + 1, track.Count - 1)] - track.s[i]); grow.Add(Mathf.SmoothStep(.05f, 1, Mathf.Clamp01(d / 30)));
            }
            IList<Vector2> Prof(int fi)
            {
                float g = grow[fi]; var o = new List<Vector2> { new(HW - .01f, 0) };
                for (int k = 1; k <= 9; k++) { float th = k / 9f * Mathf.PI / 2; o.Add(new Vector2(HW + QR * g * Mathf.Sin(th), QR * g * (1 - Mathf.Cos(th)))); }
                o.Add(new Vector2(HW + QR * g, TOP * g)); o.Add(new Vector2(HW + QR * g + 1.2f, TOP * g + .01f));
                return o;
            }
            // the transition is asphalt-to-concrete; the wall above carries a volt guide line at ring height
            K.Sweep(F, Prof, Lib.ConcreteWarm, tag: "wall", safe: true, grip: true, uvU: .5f);
            for (int fi = 0; fi < F.Count - 1; fi++)
            {
                if (grow[fi] < .95f) continue; var f = F[fi]; var g = F[fi + 1];
                if (fi % 2 == 0) K.Strip(f.p + f.r * (HW + QR - .05f) + f.u * 9, g.p + g.r * (HW + QR - .05f) + g.u * 9, -f.r, .35f, .03f, Lib.LedVolt);
            }
            // the building behind the wall: storeys, windows, a cornice with vines, an ad high above the riders
            for (int i = a; i <= b; i += 15)
            {
                var p = track.p[i]; var r = track.r[i]; var t = new Vector3(track.t[i].x, 0, track.t[i].z).normalized; var q = Quaternion.LookRotation(t);
                float h = 34 + (i % 3) * 8;
                K.ChamferBox(p + r * (HW + QR + 1.2f + 9) + Vector3.up * (h / 2 - 20), new Vector3(9, h / 2 + 20, 15.5f), q, .9f, Lib.Facade, Lib.Moss, "wall", false, new FacadeParams(3.6f, 3.4f, i, 0));
                C.Drape(p + r * (HW + QR + .6f) + Vector3.up * (h + .2f) - t * 15, p + r * (HW + QR + .6f) + Vector3.up * (h + .2f) + t * 15, -r, .75f, h - TOP - 1);
                keepOut.Add(new Vector4(p.x + r.x * (HW + QR + 10), p.z + r.z * (HW + QR + 10), 20, 0));
            }
            // rings up on the wall
            for (int i = a + 30; i < b - 20; i += 45)
            {
                var f = track; var c = f.p[i] + f.r[i] * (HW + QR - 2.2f) + f.u[i] * 8.5f;
                C.AddRing(c, f.t[i], 4.2f);
            }
            int mid = (a + b) / 2; var pm = track.p[mid]; var rm = track.r[mid];
            C.Billboard(pm + rm * (HW + QR + .3f) + Vector3.up * 26, -rm, 26, 5, true);   // "CHECK THE WALLS."
        }

        // ================================================================ supports
        void Pylons()
        {
            for (int k = 0; k < paths.Count; k++)
            {
                var tr = paths[k];
                for (int i = 4; i < tr.Count - 4; i += 17)
                {
                    if ((tr.flag[i] & (GAP | PIPE)) != 0) continue; var p = tr.p[i]; if (p.y < 8) continue;
                    if (Clear(p.x, p.z, p.y - 4, k, i) < HW + 5) continue;
                    var q = Quaternion.LookRotation(new Vector3(tr.t[i].x, 0, tr.t[i].z), Vector3.up); float top = p.y - 1.6f;
                    K.ChamferBox(new Vector3(p.x, (top - 6) / 2, p.z), new Vector3(2.2f, (top + 6) / 2, 1.6f), q, .35f, Lib.Concrete, null, "pillar", false);
                    K.ChamferBox(new Vector3(p.x, top - .9f, p.z), new Vector3(HW - 1, .9f, 2.2f), q, .3f, Lib.ConcreteWarm);
                    if (C.R() < .55f) C.Drape(new Vector3(p.x, top - 1.8f, p.z) + q * new Vector3(-HW + 1, 0, 2.3f), new Vector3(p.x, top - 1.8f, p.z) + q * new Vector3(HW - 1, 0, 2.3f), q * Vector3.forward, .8f);
                }
            }
        }
        void Gantries()
        {
            for (int k = 0; k < track.cps.Count; k++)
            {
                int i = track.cps[k]; var p = track.p[i]; var t = track.t[i]; var r = track.r[i]; var u = track.u[i]; float hw = HW + 1.2f;
                var q = Quaternion.LookRotation(t, u);
                foreach (var sd in new[] { -1f, 1f }) K.ChamferBox(p + r * sd * hw + u * 4.5f, new Vector3(.45f, 4.5f, .45f), q, .12f, Lib.Dark, null, "pole", false);
                K.ChamferBox(p + u * 9.3f, new Vector3(hw + .45f, .55f, .4f), q, .12f, Lib.Dark);
                K.Strip(p + u * 8.72f - r * hw, p + u * 8.72f + r * hw, -u, .25f, .04f, k == 0 ? Lib.LedVolt : Lib.LedWhite);
                if (k == 0)
                {
                    foreach (var f in new[] { 1f, -1f })
                    {
                        var c = p + u * 11.2f - t * f * .75f; var rr = r * f;
                        K.QuadUV(banner, c - rr * hw - u * 1.3f, c + rr * hw - u * 1.3f, c + rr * hw + u * 1.3f, c - rr * hw + u * 1.3f, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                    }
                    K.ChamferBox(p + u * 11.2f, new Vector3(hw, 1.35f, .4f), q, .1f, Lib.Dark);
                    for (int a = 0; a < 16; a++) for (int b = 0; b < 2; b++)
                    {
                        var c = p + r * (-W / 2 + (a + .5f) * W / 16) + t * (b - .5f) + u * .03f;
                        if ((a + b) % 2 == 0) K.RawQuad(paint, c - r * .5f - t * .5f, c + r * .5f - t * .5f, c + r * .5f + t * .5f, c - r * .5f + t * .5f, u, u, u, u, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }
                }
                else C.Drape(p + u * 8.8f - r * hw - t * .45f, p + u * 8.8f + r * hw - t * .45f, -t, .35f, 3.5f, .45f);
            }
        }
        /// <summary>Marks the left lane between two samples as a jump lane (glowing divider) and hangs a sign before it.</summary>
        void JumpLane(int from, int to, string word)
        {
            for (int i = from; i <= to; i++) track.flag[track.Wrap(i)] |= LANE;
            var p = track.p[track.Wrap(from - 12)]; var r = track.r[track.Wrap(from - 12)];
            C.Sign(p - r * (HW + 1.6f), -r, 3, word, 0, true);
        }
        void Shortcut()
        {
            if (shortcutI < 0) return;
            var p = track.p[shortcutI]; var t = new Vector3(track.t[shortcutI].x, 0, track.t[shortcutI].z).normalized; var r = Vector3.Cross(Vector3.up, t).normalized;
            var target = new Vector3(-10, 0, 697); var aim = new Vector3(target.x - p.x, 0, target.z - p.z).normalized; kickDir = aim;
            float ay = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            var basePos = p + t * 8 - r * 4.5f + Vector3.up * .03f; kicker = basePos;
            K.Prism(CityLevel.Curve(24, 22, 8), 7, basePos, ay, Lib.Asphalt, Lib.ConcreteWarm, "shortcut");
            var ar = Vector3.Cross(Vector3.up, aim).normalized;
            K.Strip(basePos + aim * 8.95f + Vector3.up * 1.76f - ar * 3.4f, basePos + aim * 8.95f + Vector3.up * 1.76f + ar * 3.4f, Vector3.up, .4f, .03f, Lib.LedVolt);
            // the pad sits in the left lane, pointing down the road: only a car that chooses that lane gets launched
            int pi = track.Wrap(shortcutI - 14);
            C.AddPad(track.p[pi] - track.r[pi] * 4.2f + track.u[pi] * .02f, track.t[pi], 47);
            JumpLane(shortcutI - 40, shortcutI + 3, "JUMP");
            C.AddRing(basePos + aim * 57 + Vector3.up * 13, aim, 6.5f);
        }
        void BigAir()
        {
            if (airI < 0 || gapI < 0) return;
            // left lane before the rooftop gap: pad + a steep kicker = big air through a high ring; the right lane just hops the lip
            int ki = gapI - 6, pi = gapI - 30; var p = track.p[ki]; var t = track.t[ki]; var r = track.r[ki];
            float ay = Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg; airKicker = p - r * 4.2f + track.u[ki] * .03f;
            K.Prism(CityLevel.Curve(20, 17, 7), 7, airKicker, ay, Lib.Asphalt, Lib.ConcreteWarm, "kicker");
            C.AddPad(track.p[pi] - track.r[pi] * 4.2f + track.u[pi] * .02f, track.t[pi], 46);
            JumpLane(pi - 20, ki, "BIG AIR");
            C.AddRing(airKicker + t * 44 + Vector3.up * 8.5f, t, 6.5f);
        }
        /// <summary>A lane taper along main samples [a, b]: from nothing to a full lane (grow) or back, on one side, with its own parapet.</summary>
        void Taper(int a, int b, float side, bool grow)
        {
            var colV = new List<Vector3>(); var colT = new List<int>();
            float Wd(int i) { float t = (i - a) / (float)(b - a); t = t * t * (3 - 2 * t); return W * (grow ? t : 1 - t); }
            for (int i = a; i < b; i++)
            {
                int j = i + 1; Vector3 p0 = track.p[i], p1 = track.p[j], r0 = track.r[i] * side, r1 = track.r[j] * side, u0 = track.u[i], u1 = track.u[j];
                Vector3 e0 = p0 + r0 * HW, e1 = p1 + r1 * HW, o0 = e0 + r0 * Wd(i), o1 = e1 + r1 * Wd(j);
                K.RawQuad(Lib.Asphalt, e0, e1, o1, o0, u0, u1, u1, u0, new Vector2(e0.x, e0.z), new Vector2(e1.x, e1.z), new Vector2(o1.x, o1.z), new Vector2(o0.x, o0.z));
                K.RawQuad(Lib.Dark, e0 - u0 * 1.6f, o0 - u0 * 1.6f, o1 - u1 * 1.6f, e1 - u1 * 1.6f, -u0, -u0, -u1, -u1, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, .7f);
                int c = colV.Count; colV.AddRange(new[] { e0, e1, o1, o0 }); colT.AddRange(new[] { c, c + 2, c + 1, c, c + 3, c + 2, c, c + 1, c + 2, c, c + 2, c + 3 });
                // the diagonal parapet with its chamfered cap, LED strip and outer flank
                var n0 = -r0; Vector3 t0 = o0 + u0 * 1.05f, t1 = o1 + u1 * 1.05f, x0 = o0 + r0 * .7f, x1 = o1 + r1 * .7f;
                K.RawQuad(Lib.Concrete, o0, o1, t1, t0, n0, -r1, -r1, n0, new Vector2(i * 2, 0), new Vector2(j * 2, 0), new Vector2(j * 2, 1.05f), new Vector2(i * 2, 1.05f));
                K.RawQuad(Lib.ConcreteWarm, t0, t1, x1 + u1 * .9f, x0 + u0 * .9f, u0, u1, u1, u0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                K.RawQuad(Lib.ConcreteWarm, x0 + u0 * .9f, x1 + u1 * .9f, x1 - u1 * 1.6f, x0 - u0 * 1.6f, r0, r1, r1, r0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                c = colV.Count; colV.AddRange(new[] { o0, o1, t1, t0 }); colT.AddRange(new[] { c, c + 2, c + 1, c, c + 3, c + 2, c, c + 1, c + 2, c, c + 2, c + 3 });
                if (i % 2 == 0) K.Strip(o0 + u0 * .16f - r0 * .02f, o1 + u1 * .16f - r1 * .02f, -r0, .08f, .02f, Lib.LedWarm);
                Line(p0, p1, track.r[i], track.r[j], u0, u1, side * (HW + Wd(i) - .9f), .1f, paint);
            }
            var go = new GameObject("taper"); go.transform.SetParent(K.colliders, false);
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(colV); m.SetTriangles(colT, 0); m.RecalculateNormals();
            go.AddComponent<MeshCollider>().sharedMesh = m; var st = go.AddComponent<SurfaceTag>(); st.tagName = "track";
        }

        void Gores()
        {
            Taper(forkA.a - TAPER, forkA.a, -1, true); Taper(joinA.b, joinA.b + TAPER, 1, false);
            var colV = new List<Vector3>(); var colT = new List<int>(); int k = 0;
            foreach (var (a0, a1, b0, b1) in goreQuads)
            {
                var n = Vector3.Cross(a1 - a0, b0 - a0).normalized; if (n.y < 0) n = -n;
                K.RawQuad(Lib.Asphalt, a0, a1, b1, b0, n, n, n, n, new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z), new Vector2(b1.x, b1.z), new Vector2(b0.x, b0.z));
                K.RawQuad(Lib.Dark, a0 - Vector3.up * 1.6f, b0 - Vector3.up * 1.6f, b1 - Vector3.up * 1.6f, a1 - Vector3.up * 1.6f, -n, -n, -n, -n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, .7f);
                int j = colV.Count; colV.AddRange(new[] { a0, a1, b1, b0 }); colT.AddRange(new[] { j, j + 2, j + 1, j, j + 3, j + 2, j, j + 1, j + 2, j, j + 2, j + 3 });
                // white hatching across the gore: a stripe on every other strip, edge lines along both decks
                var c0 = (a0 + b0) / 2; var c1 = (a1 + b1) / 2; float w = Vector3.Distance(a0, b0);
                if (w > .8f && (k++ % 2 == 0)) { var acr = (b0 - a0).normalized; K.RawQuad(paint, a0 + acr * .4f + n * .02f, a1 + (b1 - a1).normalized * .4f + n * .02f, b1 - (b1 - a1).normalized * .4f + n * .02f, b0 - acr * .4f + n * .02f, n, n, n, n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up); }
            }
            if (colT.Count > 0)
            {
                var go = new GameObject("gore"); go.transform.SetParent(K.colliders, false);
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(colV); m.SetTriangles(colT, 0); m.RecalculateNormals();
                go.AddComponent<MeshCollider>().sharedMesh = m; var st = go.AddComponent<SurfaceTag>(); st.tagName = "track";
            }
            foreach (var (p, t, side) in noses)
            {
                var q = Quaternion.LookRotation(t);
                K.ChamferBox(p + Vector3.up * .55f + t * 2.6f, new Vector3(1.4f, .55f, 2.6f), q, .5f, Lib.ConcreteWarm, Lib.Volt, "wall", false);
                var r = Vector3.Cross(Vector3.up, t);
                K.QuadUV(Lib.LedVolt, p - r * 1.2f + Vector3.up * .25f - t * .02f, p + r * 1.2f + Vector3.up * .25f - t * .02f, p + r * 1.2f + Vector3.up * .95f - t * .02f, p - r * 1.2f + Vector3.up * .95f - t * .02f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            var a = track.p[forkA.a]; C.Sign(a + track.r[forkA.a] * (HW + 1.6f), track.r[forkA.a], 3, "OVER", 0, true);
            C.Sign(a - track.r[forkA.a] * (W + HW + 1.6f), -track.r[forkA.a], 3, "UNDER", 0, true);
        }

        // ================================================================ city
        void Billboards()
        {
            // giant animated ads facing oncoming drivers, on steel stilts beside the line, about every 280 m
            int N = track.Count, ad = 0;
            for (int i = 30; i < N; i += 140)
            {
                if (Skip(i) && (track.flag[i] & PIPE) != 0) continue;
                float sd = ((i / 140) % 2 == 0) ? 1 : -1; if ((track.flag[i] & WALLR) != 0) sd = -1;
                var p = track.p[i]; var t = new Vector3(track.t[i].x, 0, track.t[i].z).normalized; var r = Vector3.Cross(Vector3.up, t).normalized;
                var c = p + r * sd * (HW + 16) + Vector3.up * C.R(16, 24); float w = C.R(22, 30);
                if (Clear(c.x, c.z, 1e9f) < HW + 10 || Busy(c.x, c.z, c.y - w * .35f, c.y + w * .35f, w * .6f)) continue;
                var face = (-t * 2 - r * sd).normalized; C.Billboard(c, face, w, ad++, true);
                var fr = Vector3.Cross(Vector3.up, face).normalized;
                foreach (var e in new[] { -1f, 1f })
                {
                    var leg = c + fr * e * w * .32f - face * .8f; float bottom = c.y - w / 4 - .6f;
                    if (Clear(leg.x, leg.z, bottom) > HW + 3) K.ChamferBox(new Vector3(leg.x, (bottom - 4) / 2, leg.z), new Vector3(.7f, (bottom + 4) / 2, .7f), Quaternion.LookRotation(face), .15f, Lib.Dark, null, "pole", false);
                }
                keepOut.Add(new Vector4(c.x, c.z, w * .6f, 0));
            }
        }
        void Bridges()
        {
            int N = track.Count;
            foreach (var frac in new[] { .03f, .2f, .5f, .7f, .86f })
            {
                int i = Mathf.RoundToInt(frac * N) % N; if (Skip(i) && (track.flag[i] & PIPE) != 0) continue;
                var p = track.p[i]; var t = new Vector3(track.t[i].x, 0, track.t[i].z).normalized; var r = Vector3.Cross(Vector3.up, t).normalized;
                float y = p.y + C.R(12, 16), L = 150, w = C.R(7, 12); var q = Quaternion.LookRotation(r);
                bool blocked = false;
                for (float a = -L / 2; a < L / 2 && !blocked; a += 5) { var c = p + r * a; if (Busy(c.x, c.z, y - 10, y + 9, 15)) blocked = true; }
                if (blocked) continue;
                for (float a = -L / 2; a < L / 2; a += 10)
                {
                    var c = p + r * (a + 5); c.y = y;
                    K.Box(c, new Vector3(w / 2, .6f, 5.05f), q, Lib.Concrete, Lib.Asphalt, Lib.Dark);
                    foreach (var sd in new[] { -1f, 1f }) K.ChamferBox(c + t * sd * (w / 2 - .25f) + Vector3.up * 1.1f, new Vector3(.25f, .55f, 5.02f), q, .08f, Lib.ConcreteWarm);
                    K.Strip(c - t * (w / 2 - .4f) + r * -5 + Vector3.down * .62f, c - t * (w / 2 - .4f) + r * 5 + Vector3.down * .62f, Vector3.down, .2f, .03f, Lib.LedWarm);
                    // curtains off both fascias: short over the road, long elsewhere
                    float drop = Mathf.Abs(a + 5) < HW + 4 ? y - p.y - 7 : 60;
                    foreach (var sd in new[] { -1f, 1f }) C.Drape(c + t * sd * (w / 2 + .1f) - r * 5 + Vector3.down * .5f, c + t * sd * (w / 2 + .1f) + r * 5 + Vector3.down * .5f, t * sd, .65f, drop, .8f);
                    if (Mathf.Abs(a) > 25 && ((int)(a / 10)) % 3 == 0 && Clear(c.x, c.z) > HW + 6) K.ChamferBox(new Vector3(c.x, (y - 1.2f - 6) / 2, c.z), new Vector3(1.6f, (y + 4.8f) / 2, 1.6f), q, .25f, Lib.Concrete, null, "pillar", false);
                }
                var fc = p + Vector3.up * (y - p.y - .2f) - t * (w / 2 + .35f);
                K.QuadUV(bannerSector, fc + r * 12 - Vector3.up * 1.2f, fc - r * 12 - Vector3.up * 1.2f, fc - r * 12 + Vector3.up * .9f, fc + r * 12 + Vector3.up * .9f, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
            }
        }

        void Towers()
        {
            Tower(new Vector3(250, 0, 350), 44, 44, 128, 0, true);
            C.Billboard(new Vector3(250, 108, 350 - 22 - .6f), Vector3.back, 36, 0, true);    // GRAVITY · NOW OPTIONAL, above the helix
            for (float x = -420; x <= 860; x += 54) for (float z = -400; z <= 1000; z += 54)
            {
                float px = x + C.R(-16, 16), pz = z + C.R(-16, 16); float w = C.R(16, 28), d = C.R(14, 24);
                float clear = Clear(px, pz); float need = Mathf.Sqrt(w * w + d * d) / 2 + HW + 7;
                if (clear < need) continue;
                if (new Vector2(px - 250, pz - 350).magnitude < 60) continue;
                bool near = clear < 110; if (!near && C.R() < .3f) continue;
                float h = near ? C.R(55, 135) : C.R(80, 210);
                Tower(new Vector3(px, 0, pz), w, d, h, C.R(-.4f, .4f) + (C.R() < .5f ? 0 : 90), near);
            }
        }
        void Tower(Vector3 b, float w, float d, float h, float yawDeg, bool detail)
        {
            var q = Quaternion.Euler(0, yawDeg, 0); float seed = C.R(0, 99);
            float z = -4; int tiers = h > 110 ? 3 : h > 70 ? 2 : 1; float tw = w, td = d; var mat = C.R() < .3f ? Lib.FacadeDark : Lib.Facade;
            for (int k = 0; k < tiers; k++)
            {
                float th = k == tiers - 1 ? h - z : (h - z) * .55f;
                var c = b + Vector3.up * (z + th / 2);
                K.ChamferBox(c, new Vector3(tw / 2 - .5f, th / 2, td / 2 - .5f), q, .9f, mat, Lib.Moss, "wall", false, new FacadeParams(3.6f, 3.4f, seed + k, 1));
                int floors = Mathf.FloorToInt(th / 3.4f);
                for (int f = 1; f <= floors; f++)
                {
                    float y = z + f * 3.4f; if (y < 4) continue;
                    bool corn = f % 6 == 0; if (!detail && !corn) continue;
                    K.Box(b + Vector3.up * (y - .55f), new Vector3(tw / 2 + (corn ? .7f : .3f), corn ? .6f : .5f, td / 2 + (corn ? .7f : .3f)), q, corn ? Lib.ConcreteWarm : Lib.Concrete, Lib.Moss);
                    // vine curtains spill off the heavy cornices (never lower than the ground floor)
                    if (corn && (detail ? C.R() < .7f : C.R() < .15f))
                    {
                        float cov = detail ? .6f : .35f; int first = C.rng.Next(4), count = detail ? 1 + C.rng.Next(2) : 1;
                        for (int sk = 0; sk < count; sk++)
                        {
                            int side = (first + sk * 2) % 4;
                            var n = q * (side == 0 ? Vector3.forward : side == 1 ? Vector3.back : side == 2 ? Vector3.right : Vector3.left);
                            float hx = side < 2 ? tw / 2 + .7f : td / 2 + .7f, hl = side < 2 ? td / 2 + .7f : tw / 2 + .7f;
                            var along = Vector3.Cross(Vector3.up, n).normalized; var e = b + n * hx + Vector3.up * (y - .2f);
                            C.Drape(e - along * hl, e + along * hl, n, cov, y - 4, C.R(.8f, 1.15f));
                        }
                    }
                    if (detail && C.R() < .05f) K.Box(b + q * new Vector3(C.R(-tw / 3, tw / 3), y + 1.6f, (C.R() < .5f ? -1 : 1) * (td / 2 + .75f)), new Vector3(C.R(1.6f, 3), .12f, .9f), q, Lib.ConcreteWarm);
                }
                if (detail)
                {
                    int bays = Mathf.Max(2, Mathf.RoundToInt(tw / 7.2f));
                    for (int f = 0; f <= bays; f++) foreach (var sd in new[] { -1f, 1f }) K.Box(b + q * new Vector3(-tw / 2 + f * tw / bays, z + th / 2, sd * (td / 2 + .15f)), new Vector3(.18f, th / 2, .3f), q, Lib.Concrete);
                    for (int a = 0; a < th / 14; a++) if (C.R() < .5f)
                    {
                        float yy = z + C.R(4, th); float sd = C.R() < .5f ? -1 : 1; float bw = C.R(3, 7), bh = C.R(3, 6.8f), bd = C.R(1.5f, 3);
                        var pc = b + q * new Vector3(C.R(-tw / 2.6f, tw / 2.6f), yy, sd * (td / 2 + bd / 2)); K.ChamferBox(pc, new Vector3(bw / 2, bh / 2, bd / 2), q, .15f, C.R() < .5f ? Lib.ConcreteWarm : Lib.Concrete, Lib.Moss);
                        if (C.R() < .55f) K.Box(pc + q * new Vector3(0, 0, sd * (bd / 2 + .02f)), new Vector3(bw * .3f, bh * .2f, .02f), q, Lib.LedWarm);
                        if (C.R() < .5f) C.Drape(pc + q * new Vector3(-bw / 2, bh / 2, sd * (bd / 2 + .1f)), pc + q * new Vector3(bw / 2, bh / 2, sd * (bd / 2 + .1f)), q * new Vector3(0, 0, sd), .9f, yy - 4, .7f);
                    }
                }
                z += th; tw *= .8f; td *= .8f;
            }
            var top = b + Vector3.up * h;
            K.ChamferBox(top + Vector3.up * .6f, new Vector3(tw / 2 / .8f * .9f, .6f, td / 2 / .8f * .9f), q, .3f, Lib.ConcreteWarm, Lib.Moss);
            for (int k = 0; k < C.rng.Next(1, 3); k++) { var pc = top + q * new Vector3(C.R(-tw / 3, tw / 3), 0, C.R(-td / 3, td / 3)); K.Cylinder(pc + Vector3.up * 1.2f, 2.2f, pc.y + 5.6f, pc.y + 1.2f, 14, Lib.Dark, Lib.Steel); }
            for (int k = 0; k < C.rng.Next(1, 4); k++) { var pc = top + q * new Vector3(C.R(-tw / 2.5f, tw / 2.5f), 0, C.R(-td / 2.5f, td / 2.5f)); float hh = C.R(8, 24); K.Cylinder(pc, .14f, pc.y + hh, pc.y + 1.2f, 6, Lib.Steel, null); K.Box(pc + Vector3.up * (hh + .2f), new Vector3(.35f, .35f, .35f), Quaternion.identity, C.R() < .5f ? Lib.Beacon : Lib.Beacon2); }
            if (detail && C.R() < .45f) C.veg.Add(Vegetation.Kind.Blossom, top + Vector3.up * 1.2f + q * new Vector3(C.R(-tw / 4, tw / 4), 0, C.R(-td / 4, td / 4)), C.R(.7f, 1.0f));
            if (detail && C.R() < .3f)
            {
                var mat2 = C.R() < .4f ? signMat07 : C.R() < .6f ? signMat239 : signEmb; float sh = C.R(14, 22), sw = sh * (mat2 == signEmb ? 1 : .5f);
                int face = C.rng.Next(4); var nrm = q * (face == 0 ? Vector3.back : face == 1 ? Vector3.forward : face == 2 ? Vector3.left : Vector3.right);
                float half = face < 2 ? d / 2 : w / 2; var rr = Vector3.Cross(Vector3.up, nrm).normalized;
                var cc = b + nrm * (half + 1.3f) + Vector3.up * C.R(20, Mathf.Max(24, h * .6f));
                K.QuadUV(mat2, cc + rr * sw / 2 - Vector3.up * sh / 2, cc - rr * sw / 2 - Vector3.up * sh / 2, cc - rr * sw / 2 + Vector3.up * sh / 2, cc + rr * sw / 2 + Vector3.up * sh / 2, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                K.Box(cc - nrm * .75f, new Vector3(sw / 2 + .2f, sh / 2 + .2f, .25f), Quaternion.LookRotation(nrm), Lib.Dark);
                C.Drape(cc - rr * sw / 2 + Vector3.up * sh / 2 + nrm * .2f, cc + rr * sw / 2 + Vector3.up * sh / 2 + nrm * .2f, nrm, .7f, sh * .7f, .6f);
            }
            else if (detail && C.R() < .2f)
            {
                // or an animated ad on the facade
                int face = C.rng.Next(4); var nrm = q * (face == 0 ? Vector3.back : face == 1 ? Vector3.forward : face == 2 ? Vector3.left : Vector3.right);
                float half = face < 2 ? d / 2 : w / 2, span = face < 2 ? w : d;
                C.Billboard(b + nrm * (half + 1.6f) + Vector3.up * C.R(24, Mathf.Max(28, h * .55f)), nrm, Mathf.Min(span * .8f, 26), C.rng.Next(8), true);
            }
        }

        void Mega()
        {
            var m = new Vector3(260, 0, 1250);
            for (int i = 0; i < 16; i++)
            {
                float a = C.R(0, 6.28f), r = C.R(0, 60), hh = C.R(200, 460) * (1 - r / 130); var p = m + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); float ww = C.R(18, 36);
                K.ChamferBox(p + Vector3.up * (hh / 2 - 10), new Vector3(ww / 2, hh / 2 + 10, ww / 2), Quaternion.Euler(0, C.R(0, 90), 0), 2, Lib.FacadeDark, Lib.Dark, facade: new FacadeParams(5, 4, i, 3));
                K.Cylinder(p + Vector3.up * hh, ww * .35f, hh + C.R(40, 90), hh, 4, Lib.Dark, null);
                K.Box(p + Vector3.up * (hh + 92), new Vector3(.8f, .8f, .8f), Quaternion.identity, i % 2 == 0 ? Lib.Beacon : Lib.Beacon2);
            }
            K.ChamferBox(m + Vector3.up * 270, new Vector3(36, 290, 36), Quaternion.identity, 3, Lib.FacadeDark, Lib.Dark, facade: new FacadeParams(5, 4, 99, 3));
            K.QuadUV(signEmb, m + new Vector3(-30, 310, -36.3f), m + new Vector3(30, 310, -36.3f), m + new Vector3(30, 370, -36.3f), m + new Vector3(-30, 370, -36.3f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
            C.Billboard(m + new Vector3(0, 220, -36.8f), Vector3.back, 64, 6, false);   // the moon ad, huge on the megastructure
            Vector3 prev = default;
            for (int i = 0; i <= 64; i++)
            {
                float a = i / 64f * Mathf.PI * 2; var p = m + new Vector3(Mathf.Cos(a) * 190, 250 + Mathf.Sin(a) * 30, Mathf.Sin(a) * 170);
                if (i > 0)
                {
                    var c = (p + prev) / 2; var d = p - prev;
                    K.Box(c, new Vector3(8, 1.2f, d.magnitude / 2 + .2f), Quaternion.LookRotation(d), Lib.ConcreteWarm, Lib.Asphalt, Lib.Dark);
                    K.Strip(c - Quaternion.LookRotation(d) * new Vector3(0, 1.25f, d.magnitude / 2), c + Quaternion.LookRotation(d) * new Vector3(0, -1.25f, d.magnitude / 2), Vector3.down, 2, .1f, Lib.LedWarm);
                    if (i % 6 == 0) K.ChamferBox(new Vector3(c.x, c.y / 2 - 10, c.z), new Vector3(3, c.y / 2 + 10, 3), Quaternion.identity, .5f, Lib.FacadeDark);
                }
                prev = p;
            }
            for (int i = 0; i < 70; i++)
            {
                float a = C.R(0, 6.28f), r = C.R(1150, 1600); var p = new Vector3(220 + Mathf.Cos(a) * r, 0, 300 + Mathf.Sin(a) * r); float hh = C.R(120, 380), ww = C.R(30, 60);
                K.ChamferBox(p + Vector3.up * (hh / 2 - 10), new Vector3(ww / 2, hh / 2 + 10, ww / 2), Quaternion.Euler(0, C.R(0, 90), 0), 2, Lib.FacadeDark, Lib.Dark, facade: new FacadeParams(5, 4, i, 2));
            }
        }

        void Planting()
        {
            int N = track.Count;
            for (int i = 0; i < N; i += 9)
            {
                if ((track.flag[i] & (GAP | PIPE | WALLR)) != 0) continue; bool plaza = track.p[i].z > 640 && track.p[i].x > 200 && track.p[i].x < 600;
                if (!plaza && C.R() > .3f) continue;
                float sd = C.R() < .5f ? -1 : 1;
                if ((sd < 0 ? track.flag[i] & OPENL : track.flag[i] & OPENR) != 0) sd = -sd;
                var p = track.p[i] + track.r[i] * sd * (HW + 5.5f);
                if (Clear(p.x, p.z, p.y + 3, 0, i) < HW + 2) continue;
                var q = Quaternion.LookRotation(new Vector3(track.t[i].x, 0, track.t[i].z));
                K.ChamferBox(p + Vector3.down * .4f, new Vector3(4.2f, .9f, 4.2f), q, .25f, Lib.ConcreteWarm, Lib.Moss);
                C.veg.Add(C.R() < (plaza ? .8f : .5f) ? Vegetation.Kind.Blossom : Vegetation.Kind.Broadleaf, p + Vector3.up * .5f, C.R(.75f, 1.05f));
                for (int k = 0; k < 3; k++) C.veg.Add(Vegetation.Kind.Shrub, p + new Vector3(C.R(-3, 3), .5f, C.R(-3, 3)), C.R(.6f, 1.1f));
                // the planter spills over the outside edge of the deck
                C.Drape(p - q * Vector3.forward * 4 + track.r[i] * sd * 4.4f + Vector3.down * 1.2f, p + q * Vector3.forward * 4 + track.r[i] * sd * 4.4f + Vector3.down * 1.2f, track.r[i] * sd, .9f, Mathf.Max(4, p.y - 6));
            }
            // and the deck edges themselves trail vines here and there
            for (int k = 0; k < paths.Count; k++)
            {
                var tr = paths[k];
                for (int i = 0; i < tr.Count - 10; i += 23)
                {
                    if ((tr.flag[i] & (GAP | PIPE)) != 0 || C.R() < .45f) continue;
                    foreach (var sd in new[] { -1f, 1f })
                    {
                        if ((sd < 0 ? tr.flag[i] & OPENL : tr.flag[i] & OPENR) != 0) continue;
                        var a = tr.p[i] + tr.r[i] * sd * (HW + .75f) - tr.u[i] * 1.6f; var b = tr.p[i + 8] + tr.r[i + 8] * sd * (HW + .75f) - tr.u[i + 8] * 1.6f;
                        float below = tr.p[i].y - 4; float drop = Busy(a.x, a.z, 0, tr.p[i].y - 5, 14) ? 6 : below;
                        C.Drape(a, b, tr.r[i] * sd, .8f, drop);
                    }
                }
            }
        }

        void Floor()
        {
            for (float x = -1400; x < 1900; x += 400) for (float z = -1300; z < 2000; z += 400)
            { K.Region(new Vector3(x + 200, 0, z + 200)); K.Quad(water, new Vector3(x, 0, z), new Vector3(x + 400, 0, z), new Vector3(x + 400, 0, z + 400), new Vector3(x, 0, z + 400), Vector3.up, 1); }
            K.Box(new Vector3(250, -2, 350), new Vector3(1700, 2, 1700), Quaternion.identity, water, tag: "water", safe: false, render: false);
        }

        void Life()
        {
            if (C.amb == null) return;
            // traffic lanes flown above the line (the corridor is clear of towers), in both directions and three heights
            foreach (var (lift, n, sp, lat) in new[] { (58f, 16, 34f, 7f), (58f, 14, -30f, -7f), (78f, 12, 40f, 6f), (101f, 18, -44f, 0f) })
            {
                var lane = new List<Vector3>();
                for (int i = 0; i < track.Count; i += 10) { var p = track.p[i]; p.y = Mathf.Max(p.y, 40) + lift; lane.Add(p); }
                C.amb.AddLane(lane, n, sp, lat);
            }
            for (int k = 0; k < 3; k++)
            {
                var lane = new List<Vector3>(); float y = 190 + k * 35, rx = 700 + k * 120, rz = 640 + k * 90;
                for (int i = 0; i < 64; i++) { float a = i / 64f * Mathf.PI * 2; lane.Add(new Vector3(230 + Mathf.Cos(a) * rx, y + Mathf.Sin(a * 3) * 8, 330 + Mathf.Sin(a) * rz)); }
                C.amb.AddLane(lane, 22, k % 2 == 0 ? 52 : -48);
            }
            foreach (var c in new[] { new Vector3(120, 120, 120), new Vector3(420, 140, 500), new Vector3(-60, 110, 480), new Vector3(250, 160, 350), new Vector3(560, 120, 820) })
                C.amb.AddFlock(c, C.R(30, 60), C.rng.Next(10, 18));
            C.amb.petals = true;
        }
    }
}
