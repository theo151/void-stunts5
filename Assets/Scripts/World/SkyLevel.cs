using System.Collections.Generic;
using UnityEngine;

namespace VoidStunts
{
    /// <summary>
    /// CLOUDLINE — a Jet-Car-Stunts-style freestyle map of floating islands above a glowing pink cloud sea, in the overgrown
    /// dusk-city style: brutalist slabs with stepped undersides trailing vine curtains into the clouds, blossom trees, LED edges,
    /// ads on the spires that rise out of the clouds. Nothing to drive "on" but the sky line itself:
    ///   START → THE LEAP (pad + big kicker) → HUB (landing slope, quarter-pipe, launch home)
    ///     west: ribbon road → LOOP island → kicker → BOWL saucer → THE TWIST (barrel-roll ribbon) → GARDEN (launch home)
    ///     east: ribbon road → HALF-PIPE island → kicker → SPIRE → CORKSCREW up → SUMMIT → MEGA ramp → MEGA landing (launch home)
    /// Fall into the clouds and you're put back on your last island.
    /// </summary>
    public class SkyLevel : Level
    {
        public override string Id => "cloud";
        public override string Name => "CLOUDLINE";
        public override string Blurb => "SKY ISLANDS · FREESTYLE";
        public override int Atmosphere => 5; // EMBER
        public override float FallY => 38;
        public override float MistHeight => 46;
        public override (string, string)[] Goals => new[] {
            ("leap", "CLEAR THE LEAP"), ("loop_top", "COMPLETE THE LOOP"), ("vert", "RIDE THE HALF-PIPE WALL"),
            ("twist_top", "RIDE THE TWIST UPSIDE DOWN"), ("mega", "LAND THE MEGA RAMP"), ("double", "LAND A DOUBLE") };

        LevelContext C; MeshKit K;
        class Isl { public Vector3 c; public Vector2 h; public Quaternion q; public string name; }
        readonly Dictionary<string, Isl> isl = new();
        public readonly List<(string name, Vector3 lip, Vector3 dir, float deg, string target)> kickers = new();
        Vector3 leapLip, megaLip;

        public string IslandAt(Vector3 p)
        {
            foreach (var kv in isl)
            {
                var l = Quaternion.Inverse(kv.Value.q) * (p - kv.Value.c);
                if (Mathf.Abs(l.x) < kv.Value.h.x + .5f && Mathf.Abs(l.z) < kv.Value.h.y + .5f && l.y > -3 && l.y < 30) return kv.Key;
            }
            return null;
        }
        /// <summary>Approximate drivable height under a point (island tops and the two landing slopes), for jump checks.</summary>
        public float SurfaceY(Vector3 p)
        {
            var n = IslandAt(p); if (n == null) return float.NegativeInfinity; var i = isl[n]; var l = Quaternion.Inverse(i.q) * (p - i.c);
            float SS(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
            if (n == "HUB" && l.z < 9) return i.c.y + 10 * (1 - SS((l.z + 61) / 70));
            if (n == "MEGA" && l.x < 5) return i.c.y + 14 * (1 - SS((l.x + 75) / 80));
            return i.c.y;
        }
        public override string Special(AirInfo a, Vector3 land)
        {
            var to = IslandAt(land);
            if (to == "HUB" && (a.start - leapLip).magnitude < 30) return "leap";
            if (to == "MEGA" && (a.start - megaLip).magnitude < 30) return "mega";
            return null;
        }
        public override bool Gap(AirInfo a, Vector3 land) { var f = IslandAt(a.start); var t = IslandAt(land); return f != null && t != null && f != t; }

        public override void Build(LevelContext c)
        {
            C = c; K = c.kit; K.chunkSize = 160; c.extent = 900;
            // ---- islands
            Island("START", new Vector3(0, 140, 0), new Vector2(35, 55), 0);
            Island("HUB", new Vector3(0, 110, 212), new Vector2(42, 62), 0);
            Island("LOOP", new Vector3(-190, 96, 360), new Vector2(26, 90), 0);
            Island("PIPE", new Vector3(190, 96, 360), new Vector2(35, 90), 0, sunk: true);
            Island("BOWL", new Vector3(-195, 80, 585), new Vector2(50, 50), 0, octagon: true);
            Island("SPIRE", new Vector3(190, 70, 550), new Vector2(34, 34), 0);
            Island("SUMMIT", new Vector3(240, 176, 576), new Vector2(30, 22), 0);
            Island("MEGA", new Vector3(495, 105, 576), new Vector2(75, 26), 0);
            Island("GARDEN", new Vector3(0, 88, 560), new Vector2(40, 40), 0);

            Start(); Hub(); LoopIsland(); PipeIsland(); BowlIsland(); Spire(); Mega(); Garden();
            // ---- ribbon roads between islands
            Ribbon(new[] { new Vector3(-42, 110, 248), new Vector3(-60, 110, 248), new Vector3(-110, 107, 244), new Vector3(-160, 102, 236), new Vector3(-186, 98.5f, 250), new Vector3(-190, 96, 268), new Vector3(-190, 96, 270) }, 14, "HUB→LOOP");
            Ribbon(new[] { new Vector3(42, 110, 248), new Vector3(60, 110, 248), new Vector3(110, 107, 244), new Vector3(160, 102, 236), new Vector3(186, 98.5f, 250), new Vector3(190, 96, 268), new Vector3(190, 96, 270) }, 14, "HUB→PIPE");
            Twist(new Vector3(-145, 80, 585), new Vector3(-40, 88, 565));
            Clouds(); Skyline(); Life();
            c.spawn = new Vector3(0, 140, -44); c.spawnYaw = 0;
        }

        // ================================================================ island kit
        void Island(string name, Vector3 c, Vector2 h, float yaw, bool sunk = false, bool octagon = false)
        {
            var q = Quaternion.Euler(0, yaw, 0); isl[name] = new Isl { c = c, h = h, q = q, name = name };
            float ch = octagon ? Mathf.Min(h.x, h.y) * .3f : .05f;
            // the deck: flat top (tiny chamfer so ribbon roads meet it flush); 'sunk' when a swept surface covers it
            K.ChamferBox(c + Vector3.down * (2 + (sunk ? .3f : 0)), new Vector3(h.x, 2, h.y), q, ch, Lib.ConcreteWarm, Lib.ConcreteWarm, "island", true, null, null, false);
            // a stepped, overgrown underside narrowing into the clouds, with a glowing lift core at the bottom
            float y = c.y - 4; Vector2 s = h;
            for (int k = 0; k < 3; k++)
            {
                float dh = 5 + k * 4; s *= .78f;
                K.ChamferBox(new Vector3(c.x, y - dh / 2, c.z), new Vector3(s.x, dh / 2, s.y), q, Mathf.Min(s.x, s.y) * (octagon ? .3f : .12f), k == 2 ? Lib.Moss : Lib.Concrete, null, null, false, null, null, true);
                y -= dh;
            }
            K.Cylinder(new Vector3(c.x, y, c.z), Mathf.Min(s.x, s.y) * .45f, y, y - 2.5f, 16, Lib.Dark, null);
            K.Cylinder(new Vector3(c.x, y - 2.5f, c.z), Mathf.Min(s.x, s.y) * .32f, y - 2.5f, y - 2.6f, 16, Lib.LedPink, Lib.LedPink);
            // vine curtains spilling off every edge, long enough to trail into the clouds
            for (int f = 0; f < 4; f++)
            {
                var n = q * (f == 0 ? Vector3.forward : f == 1 ? Vector3.back : f == 2 ? Vector3.right : Vector3.left); var al = Vector3.Cross(Vector3.up, n);
                float hn = f < 2 ? h.y : h.x, ha = f < 2 ? h.x : h.y;
                C.Drape(c + n * (hn + .5f) + Vector3.down * 3.6f - al * ha * .9f, c + n * (hn + .5f) + Vector3.down * 3.6f + al * ha * .9f, n, .7f, 60, C.R(1f, 1.3f));
                // a warm LED line along the deck edge
                K.Strip(c + n * (hn - .02f) + Vector3.down * .25f - al * ha, c + n * (hn - .02f) + Vector3.down * .25f + al * ha, n, .12f, .02f, f < 2 ? Lib.LedWarm : Lib.LedPink);
            }
        }
        Vector3 At(string island, float x, float z, float up = 0) { var i = isl[island]; return i.c + i.q * new Vector3(x, up, z); }
        void Tree(Vector3 p, bool blossom = true)
        {
            K.ChamferBox(p + Vector3.up * .45f, new Vector3(3.2f, .45f, 3.2f), Quaternion.Euler(0, C.R(0, 90), 0), .2f, Lib.ConcreteWarm, Lib.Moss, "planter", true);
            C.veg.Add(blossom ? Vegetation.Kind.Blossom : Vegetation.Kind.Broadleaf, p + Vector3.up * .9f, C.R(.8f, 1.1f));
            for (int s = 0; s < 2; s++) C.veg.Add(Vegetation.Kind.Shrub, p + new Vector3(C.R(-2, 2), .9f, C.R(-2, 2)), C.R(.6f, 1));
        }
        void Kick(string name, Vector3 start, Vector3 dir, float r, float deg, float width, string target)
        {
            dir.y = 0; dir.Normalize(); var top = CityLevel.Curve(r, deg, 8);
            K.Prism(top, width, start + Vector3.up * .05f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, Lib.Volt, Lib.ConcreteWarm, "kicker");
            var e = top[^1]; var lip = start + dir * e.x + Vector3.up * (e.y + .05f); kickers.Add((name, lip, dir, deg, target));
            // a ring at the peak of a typical launch
            float v = 40, vy = v * Mathf.Sin(deg * Mathf.Deg2Rad), vx = v * Mathf.Cos(deg * Mathf.Deg2Rad), tp = vy / CarController.G;
            C.AddRing(lip + dir * (vx * tp) + Vector3.up * (vy * tp / 2), dir, 7.5f);
        }

        // ================================================================ the islands' features
        void Start()
        {
            C.AddPad(At("START", 0, -12), Vector3.forward, 44);
            Kick("LEAP", At("START", 0, 38), Vector3.forward, 30, 24, 14, "HUB"); leapLip = kickers[^1].lip;
            C.Sign(At("START", -9, 34), Vector3.left, 3.2f, "LEAP", 0, true);
            foreach (var x in new[] { -27f, 27f }) foreach (var z in new[] { -45f, -20f, 8f }) Tree(At("START", x, z));
            C.Billboard(At("START", 0, -60, 16), Vector3.forward, 26, 0, true);
            K.ChamferBox(At("START", 0, -60.8f, 8), new Vector3(.6f, 8, .6f), Quaternion.identity, .1f, Lib.Dark, null, "pole", false);
        }
        void Hub()
        {
            // a long landing slope that catches the Leap, then a hub with a big quarter-pipe and the two road exits
            var land = new List<Vector2>(); for (int k = 0; k <= 14; k++) { float t = k / 14f; land.Add(new Vector2(t * 70, 10 * (1 - t * t * (3 - 2 * t)))); }
            K.Prism(land, 60, At("HUB", 0, -61, .04f), 0, Lib.Asphalt, Lib.ConcreteWarm, "landing", true, true);
            var F = new List<Frame>(); for (int k = 0; k <= 40; k++) { float x = -40 + k * 2; F.Add(new Frame(At("HUB", x, 52.5f, .03f), Vector3.forward, Vector3.up, x)); }
            var qp = new List<Vector2> { new(-.01f, 0) }; for (int k = 1; k <= 9; k++) { float t = k / 9f * Mathf.PI / 2; qp.Add(new Vector2(8 * Mathf.Sin(t), 8 * (1 - Mathf.Cos(t)))); }
            qp.Add(new Vector2(8, 10)); qp.Add(new Vector2(9.4f, 10.01f)); qp.Add(new Vector2(9.4f, 0));
            K.Sweep(F, _ => qp, Lib.Pink, tag: "qp", safe: true, grip: true, uvU: .5f);
            K.Tube(F.ConvertAll(f => f.p + Vector3.forward * 7.9f + Vector3.up * 9.85f), .15f, 6, Lib.Alu);
            C.AddLaunch(At("HUB", 0, 30, .04f), At("START", 0, -30, 1), 30);
            C.Sign(At("HUB", 7, 24), Vector3.right, 2.6f, "HOME", 0, true);
            foreach (var x in new[] { -32f, 32f }) Tree(At("HUB", x, 25));
            C.Billboard(At("HUB", 0, 64, 26), Vector3.back, 30, 1, true);
        }
        void LoopIsland()
        {
            Loop(At("LOOP", 0, -10, 1.2f), Vector3.forward, Vector3.right);
            C.AddPad(At("LOOP", 0, -84), Vector3.forward, 42);
            Kick("LOOP→BOWL", At("LOOP", 0, 70), Vector3.forward, 26, 18, 12, "BOWL");
            foreach (var z in new[] { -60f, 0f, 50f }) Tree(At("LOOP", 19, z));
            foreach (var z in new[] { 60f, 80f }) Tree(At("LOOP", -19, z));
            C.Billboard(At("LOOP", 24, -30, 18), Vector3.left, 22, 4, true); K.ChamferBox(At("LOOP", 24.8f, -30, 9), new Vector3(.5f, 9, .5f), Quaternion.identity, .1f, Lib.Dark, null, "pole", false);
        }
        /// <summary>A vertical loop with a side-step, on a raised stage, along <paramref name="fwd"/>; it steps toward <paramref name="side"/>.</summary>
        void Loop(Vector3 o, Vector3 fwd, Vector3 side)
        {
            const float R = 13, L = 12, HWD = 4.5f; var pts = new List<Vector3>();
            for (float x = -60; x < 0; x += 2) pts.Add(o + fwd * x + Vector3.up * (Mathf.Lerp(.06f, 1.2f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-60, -46, x))) - 1.2f));
            for (int k = 0; k <= 104; k++) { float th = k / 104f * Mathf.PI * 2; pts.Add(o + fwd * (R * Mathf.Sin(th)) + Vector3.up * (R * (1 - Mathf.Cos(th))) - side * (L * th / (Mathf.PI * 2))); }
            for (float x = 2; x <= 50; x += 2) pts.Add(o + fwd * x - side * L + Vector3.up * (Mathf.Lerp(1.2f, .06f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(36, 50, x))) - 1.2f));
            var F = new List<Frame>(); float s = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var t = (pts[Mathf.Min(pts.Count - 1, i + 1)] - pts[Mathf.Max(0, i - 1)]).normalized;
                var r = (side - t * Vector3.Dot(side, t)).normalized; var u = Vector3.Cross(t, r).normalized;
                if (i > 0) s += Vector3.Distance(pts[i], pts[i - 1]); F.Add(new Frame(pts[i], r, u, s));
            }
            var road = new List<Vector2> { new(-HWD - .6f, .45f), new(-HWD, 0), new(HWD, 0), new(HWD + .6f, .45f) };
            var under = new List<Vector2> { new(-HWD - .6f, .45f), new(-HWD - .6f, -.45f), new(HWD + .6f, -.45f), new(HWD + .6f, .45f) };
            K.Sweep(F, _ => road, Lib.Asphalt, tag: "loop", safe: true, grip: true);
            K.Sweep(F, _ => under, Lib.Pink, flip: true, collide: false);
            var e1 = new List<Vector3>(); var e2 = new List<Vector3>();
            for (int i = 0; i < F.Count; i += 2) { e1.Add(F[i].p + F[i].r * (HWD + .62f) + F[i].u * .5f); e2.Add(F[i].p - F[i].r * (HWD + .62f) + F[i].u * .5f); }
            K.Tube(e1, .07f, 4, Lib.LedVolt); K.Tube(e2, .07f, 4, Lib.LedVolt);
            float top = o.y + 2 * R + 3.5f;
            foreach (var z in new[] { 7.5f, -L - 7.5f }) K.ChamferBox(new Vector3(o.x, 0, o.z) + side * -z * -1 + Vector3.up * ((top + o.y - 1.2f) / 2), new Vector3(.8f, (top - o.y + 1.2f) / 2, .8f), Quaternion.identity, .2f, Lib.Dark, null, "pole", false);
            K.ChamferBox(new Vector3(o.x, top + .6f, o.z) - side * (L / 2), new Vector3(L / 2 + 8.5f, .6f, .9f), Quaternion.LookRotation(fwd), .2f, Lib.Dark, Lib.LedVolt);
            for (int i = 0; i < F.Count; i += 5) if (F[i].u.y > .9f && F[i].p.y - (o.y - 1.2f) > .6f) K.Box(new Vector3(F[i].p.x, (F[i].p.y - .45f + o.y - 1.2f) / 2, F[i].p.z), new Vector3(HWD, (F[i].p.y - .45f - (o.y - 1.2f)) / 2, .4f), Quaternion.LookRotation(Vector3.Cross(F[i].r, Vector3.up)), Lib.Dark);
            C.Sign(o - fwd * 50 + side * (HWD + 2.5f) - Vector3.up * 1.2f, side, 3, "LOOP", 0, true);
        }
        void PipeIsland()
        {
            // a vert half-pipe the full length of the island: its decks and floor ARE the island's top
            const float F2 = 8, T = 9, V = 3, H = T + V, DK = 35 - F2 - T;
            var prof = new List<Vector2> { new(-35, -.3f), new(-35, H), new(-F2 - T, H), new(-F2 - T, T) };
            for (int k = 1; k <= 9; k++) { float th = (90 - k * 10) * Mathf.Deg2Rad; prof.Add(new Vector2(-F2 - Mathf.Sin(th) * T, T - Mathf.Cos(th) * T)); }
            prof.Add(new Vector2(F2, 0));
            for (int k = 1; k <= 9; k++) { float th = k * 10 * Mathf.Deg2Rad; prof.Add(new Vector2(F2 + Mathf.Sin(th) * T, T - Mathf.Cos(th) * T)); }
            prof.AddRange(new[] { new Vector2(F2 + T, H), new Vector2(35, H), new Vector2(35, -.3f) });
            var F = new List<Frame>(); for (int k = 0; k <= 90; k++) { float z = -90 + k * 2; F.Add(new Frame(At("PIPE", 0, z), Vector3.right, Vector3.up, z)); }
            K.Sweep(F, _ => prof, Lib.ConcreteWarm, tag: "vert", safe: true, grip: true, uvU: .4f);
            int iL = prof.FindIndex(p => p == new Vector2(-F2, 0)), iR = prof.FindIndex(p => p == new Vector2(F2, 0));
            foreach (var (f, o) in new[] { (F[0], Vector3.back), (F[^1], Vector3.forward) })
                foreach (var poly in new[] { prof.GetRange(0, iL + 1), prof.GetRange(iR, prof.Count - iR) })
                {
                    var tris = MeshKit.Triangulate(poly);
                    for (int k = 0; k < tris.Count; k += 3) K.Tri(Lib.Concrete, f.p + f.r * poly[tris[k]].x + f.u * poly[tris[k]].y, f.p + f.r * poly[tris[k + 1]].x + f.u * poly[tris[k + 1]].y, f.p + f.r * poly[tris[k + 2]].x + f.u * poly[tris[k + 2]].y, o, 1);
                }
            foreach (var sd in new[] { -1f, 1f })
            {
                K.Tube(new List<Vector3> { At("PIPE", sd * (F2 + T - .12f), -90, H - .14f), At("PIPE", sd * (F2 + T - .12f), 90, H - .14f) }, .16f, 8, Lib.Alu);
                K.Strip(At("PIPE", sd * (F2 + T - .03f), -90, H - 1.4f), At("PIPE", sd * (F2 + T - .03f), 90, H - 1.4f), new Vector3(-sd, 0, 0), .2f, .02f, Lib.LedVolt);
                for (int z = -70; z <= 70; z += 35) Tree(At("PIPE", sd * 28, z, H));
            }
            C.AddPad(At("PIPE", 0, -60), Vector3.forward, 42);
            Kick("PIPE→SPIRE", At("PIPE", 0, 70), Vector3.forward, 26, 18, 12, "SPIRE");
            for (int k = 0; k < 3; k++) C.AddRing(At("PIPE", (k % 2 == 0 ? -1 : 1) * 12, -45 + k * 40, H + 6), Vector3.forward, 5);
        }
        void BowlIsland()
        {
            var c = At("BOWL", -10, 22, .3f); const int NF = 72; var F = new List<Frame>();   // set back so every LOOP kicker landing finds flat apron first
            for (int k = 0; k < NF; k++) { float a = k / (float)NF * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); F.Add(new Frame(c, d, Vector3.up, a * 12)); }
            var prof = new List<Vector2> { new(0, 0), new(4, 0), new(8, 0) };
            for (int k = 1; k <= 9; k++) { float t = k / 9f * 82 * Mathf.Deg2Rad; prof.Add(new Vector2(8 + 8 * Mathf.Sin(t), 8 * (1 - Mathf.Cos(t)))); }
            prof.Add(new Vector2(16.3f, 7.9f)); prof.Add(new Vector2(17, 7.6f));
            for (int k = 1; k <= 7; k++) { float t = k / 7f; prof.Add(new Vector2(17 + t * 9, 7.6f * (1 - t * t * (3 - 2 * t)) - .27f * t)); }
            K.Sweep(F, _ => prof, Lib.Pink, true, "bowl", true, true, uvU: .5f);
            var rim = new List<Vector3>(); for (int k = 0; k <= NF; k++) { var f = F[k % NF]; rim.Add(f.p + f.r * 16.35f + Vector3.up * 7.95f); }
            K.Tube(rim, .14f, 6, Lib.Alu);
            C.AddRing(c + Vector3.up * 15, Vector3.right, 7);
            foreach (var a in new[] { 30f, 150f, 210f, 300f }) { var d = Quaternion.Euler(0, a, 0) * Vector3.forward; Tree(At("BOWL", 0, 0) + d * 40); }
        }
        void Spire()
        {
            // a spire column with a corkscrew road wound round it from the SPIRE deck up to the SUMMIT
            var axis = new Vector3(190, 0, 610); const float R = 34, Y0 = 70.06f, Y1 = 176; const int TURNS = 3;
            K.ChamferBox(new Vector3(axis.x, (Y1 + 60) / 2 - 10, axis.z), new Vector3(15, (Y1 + 60) / 2 + 10 - 30, 15), Quaternion.Euler(0, 45, 0), 1.2f, Lib.FacadeDark, Lib.Dark, "wall", false, new FacadeParams(4, 4, 11, 3));
            var cp = new List<Vector3>(); int n = TURNS * 24;
            for (int k = 0; k <= n; k++) { float a = k / 24f * Mathf.PI * 2; cp.Add(axis + new Vector3(Mathf.Sin(a) * R, Mathf.Lerp(Y0, Y1, k / (float)n), -Mathf.Cos(a) * R)); }
            cp.Add(cp[^1] + Vector3.right * 14); cp.Add(cp[^1] + Vector3.right * 6);
            var rib = Road(cp, 12, "track", false, out _);
            foreach (var y in new[] { 100f, 130f, 160f }) C.Drape(axis + new Vector3(-15.5f, y, -10), axis + new Vector3(-15.5f, y, 10), Vector3.left, .8f, 26, 1);
            C.Billboard(axis + new Vector3(0, 150, -16.2f), Vector3.back, 24, 6, false);
            C.Sign(At("SPIRE", 10, -20), Vector3.right, 2.6f, "CLIMB", 0, true);
        }
        void Mega()
        {
            // off the SUMMIT's east edge: roll-in drop 50 m, kicker, a 70 m gap, a long landing on the MEGA island
            var roll = new List<Vector2>();
            for (int k = 0; k <= 16; k++) { float t = k / 16f; roll.Add(new Vector2(t * 70, 50 * (1 - t * t * (3 - 2 * t)))); }
            for (int k = 1; k <= 8; k++) { float th = k * 3.1f * Mathf.Deg2Rad; roll.Add(new Vector2(70 + 30 * Mathf.Sin(th), 30 * (1 - Mathf.Cos(th)))); }
            var w0 = At("SUMMIT", 30, 0) + Vector3.down * 50; K.Prism(roll, 14, w0, 90, Lib.Asphalt, Lib.ConcreteWarm, "mega", false, false);
            var e = roll[^1]; megaLip = w0 + Vector3.right * e.x + Vector3.up * e.y; kickers.Add(("MEGA", megaLip, Vector3.right, 24.8f, "MEGA"));
            C.Sign(At("SUMMIT", 26, -14), Vector3.back, 3, "MEGA", 0, true);
            C.AddPad(At("SUMMIT", 10, 0), Vector3.right, 30);
            var land = new List<Vector2>(); for (int k = 0; k <= 14; k++) { float t = k / 14f; land.Add(new Vector2(t * 80, 14 * (1 - t * t * (3 - 2 * t)))); }
            K.Prism(land, 40, At("MEGA", -75, 0, .04f), 90, Lib.Asphalt, Lib.ConcreteWarm, "landing", true, true);
            C.AddRing(megaLip + Vector3.right * 40 + Vector3.up * 14, Vector3.right, 9);
            C.AddLaunch(At("MEGA", 55, 0, .04f), At("SPIRE", -20, -20, 1), 40);
            C.Sign(At("MEGA", 55, -10), Vector3.back, 2.6f, "AGAIN", 0, true);
            foreach (var x in new[] { 20f, 40f }) foreach (var z in new[] { -18f, 18f }) Tree(At("MEGA", x, z));
            // the summit itself
            Tree(At("SUMMIT", -20, 14)); Tree(At("SUMMIT", -20, -14));
        }
        void Garden()
        {
            for (int k = 0; k < 8; k++) { float a = k / 8f * Mathf.PI * 2; Tree(At("GARDEN", Mathf.Cos(a) * 26, Mathf.Sin(a) * 26)); }
            C.AddLaunch(At("GARDEN", 8, 0, .04f), At("HUB", 0, 0, 1), 35);
            K.Prism(CityLevel.Curve(16, 20, 6), 10, At("GARDEN", -14, 14, .05f), 0, Lib.Volt, Lib.ConcreteWarm, "kicker");
            C.Billboard(At("GARDEN", 0, -41, 18), Vector3.back, 24, 7, true);
        }

        // ================================================================ ribbon roads
        /// <summary>A floating road through control points: banked automatically, curbed, with a pink underside and LED edges.</summary>
        List<Frame> Road(IList<Vector3> cp, float width, string tag, bool grip, out Track tr, System.Func<int, int, float> roll = null)
        {
            tr = new Track { closed = false }; var (pts, _) = TrackLevel.Resample(cp, false);
            for (int i = 0; i < pts.Count; i++) { tr.p.Add(pts[i]); tr.s.Add(i * 2); tr.w.Add(width); tr.flag.Add(0); }
            TrackLevel.Frames(tr);
            var F = new List<Frame>();
            for (int i = 0; i < tr.Count; i++)
            {
                Vector3 r = tr.r[i], u = tr.u[i];
                if (roll != null) { var q = Quaternion.AngleAxis(roll(i, tr.Count), tr.t[i]); r = q * r; u = q * u; }
                F.Add(new Frame(tr.p[i], r, u, tr.s[i]));
            }
            float hw = width / 2;
            var road = new List<Vector2> { new(-hw - .5f, .5f), new(-hw, 0), new(hw, 0), new(hw + .5f, .5f) };
            var under = new List<Vector2> { new(-hw - .5f, .5f), new(-hw - .5f, -1.2f), new(hw + .5f, -1.2f), new(hw + .5f, .5f) };
            K.Sweep(F, _ => road, Lib.Asphalt, tag: tag, safe: true, grip: grip);
            K.Sweep(F, _ => under, Lib.Pink, flip: true, collide: false);
            for (int i = 0; i + 2 < F.Count; i += 2)
            {
                foreach (var sd in new[] { -1f, 1f }) K.Strip(F[i].p + F[i].r * sd * (hw + .52f) + F[i].u * .52f, F[i + 2].p + F[i + 2].r * sd * (hw + .52f) + F[i + 2].u * .52f, F[i].u, .12f, .02f, sd < 0 ? Lib.LedWarm : Lib.LedPink);
                if (i % 4 == 0) K.Strip(F[i].p + F[i].u * .02f, F[i + 1].p + F[i + 1].u * .02f, F[i].u, .2f, .01f, Lib.LedVolt);
            }
            for (int i = 6; i < F.Count - 6; i += 9) if (F[i].u.y > .7f) C.Drape(F[i].p - Vector3.Cross(Vector3.up, F[i].r) * 4 - F[i].u * 1.2f, F[i].p + Vector3.Cross(Vector3.up, F[i].r) * 4 - F[i].u * 1.2f, F[i].r, .6f, 40, .9f);
            return F;
        }
        void Ribbon(Vector3[] cp, float width, string name) => Road(cp, width, "track", false, out _);
        void Twist(Vector3 from, Vector3 to)
        {
            // THE TWIST: a mag-grip ribbon that rolls a full 360° along its middle — hold your speed and ride it upside down
            var cp = new List<Vector3> { from, from + Vector3.right * 6 };
            for (int k = 1; k < 6; k++) cp.Add(Vector3.Lerp(from, to, k / 6f) + Vector3.up * Mathf.Sin(k / 6f * Mathf.PI) * 10);
            cp.Add(to - (to - from).normalized * 6); cp.Add(to);
            Road(cp, 12, "twist", true, out _, (i, n) => { float t = Mathf.InverseLerp(n * .22f, n * .78f, i); return 360 * t * t * t * (t * (t * 6 - 15) + 10); });
            C.AddPad(At("BOWL", 38, 0, .04f) + Vector3.forward * 0, Vector3.right, 40);
            C.Sign(from + Vector3.forward * 9 + Vector3.up * .2f, Vector3.forward, 3, "TWIST", 0, true);
        }

        // ================================================================ the world around
        void Clouds()
        {
            // a dark still sea under a glowing mist bank (the level raises the mist into a cloud sea)
            var mat = Lib.Surf(null, 1, new Color(.32f, .2f, .26f), .7f, 0, false, 0); mat.name = "CloudSea";
            for (float x = -1800; x < 2200; x += 500) for (float z = -1600; z < 2600; z += 500)
            { K.Region(new Vector3(x + 250, 20, z + 250)); K.Quad(mat, new Vector3(x, 20, z), new Vector3(x + 500, 20, z), new Vector3(x + 500, 20, z + 500), new Vector3(x, 20, z + 500), Vector3.up, 1); }
        }
        void Skyline()
        {
            // spires rising out of the clouds all round, hung with vines and ads, beacons on top
            var ctr = new Vector3(150, 0, 330);
            for (int k = 0; k < 46; k++)
            {
                float a = k / 46f * Mathf.PI * 2 + C.R(-.04f, .04f), r = C.R(620, 1100); var p = ctr + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r; var n = (ctr - p); n.y = 0; n.Normalize();
                float w = C.R(30, 52), h = C.R(150, 380); var q = Quaternion.LookRotation(n);
                K.ChamferBox(p + Vector3.up * (h / 2), new Vector3(w / 2, h / 2, w * .4f), q, 1.5f, k % 3 == 0 ? Lib.FacadeDark : Lib.Facade, Lib.Moss, null, false, new FacadeParams(4, 3.6f, k * 7, k % 4));
                var face = p + n * (w * .4f + .2f); var al = Vector3.Cross(Vector3.up, n);
                for (float y = 60; y < h - 10; y += C.R(28, 45)) C.Drape(face - al * (w / 2) + Vector3.up * y, face + al * (w / 2) + Vector3.up * y, n, .45f, 40, 1.2f);
                if (k % 3 == 0) C.Billboard(face + n * 1.4f + Vector3.up * C.R(90, Mathf.Max(100, h * .7f)), n, Mathf.Min(w * .8f, 40), k, true);
                K.Cylinder(p + Vector3.up * h, .3f, h + C.R(14, 30), h, 6, Lib.Steel, null); K.Box(p + Vector3.up * (h + 31), Vector3.one * .6f, Quaternion.identity, k % 2 == 0 ? Lib.Beacon : Lib.Beacon2);
            }
        }
        void Life()
        {
            if (C.amb == null) return;
            var ctr = new Vector3(150, 0, 330);
            foreach (var (r, y, n, sp) in new[] { (380f, 150f, 16, 40f), (420f, 190f, 14, -36f), (520f, 120f, 18, 44f), (300f, 215f, 10, -30f) })
            {
                var lane = new List<Vector3>(); for (int i = 0; i < 56; i++) { float a = i / 56f * Mathf.PI * 2; lane.Add(ctr + new Vector3(Mathf.Sin(a) * r, y + Mathf.Sin(a * 3) * 6, Mathf.Cos(a) * r * .8f)); }
                C.amb.AddLane(lane, n, sp);
            }
            foreach (var c in new[] { new Vector3(0, 160, 120), new Vector3(-150, 120, 450), new Vector3(300, 140, 420), new Vector3(100, 200, 650) }) C.amb.AddFlock(c, C.R(30, 50), C.rng.Next(12, 18));
            C.amb.petals = true;
        }
    }
}
