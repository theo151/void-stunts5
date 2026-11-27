using System.Collections.Generic;
using UnityEngine;

namespace VoidStunts
{
    /// <summary>
    /// THE LANTERN QUARTER — the courier career's district. A dense square mile of the dusk city: six by six blocks split by a
    /// canal, lantern wires over the streets, an elevated SKYWAY round three sides, and twelve stops that each take a different
    /// skill to reach — street stops, a roof garden up a spiral ramp, rooftops only a launch pad or flight fins can reach, and
    /// THE DRUM, a vine-hung wall-of-death silo with a banked spiral up to a crow's-nest platform.
    /// </summary>
    public class DistrictLevel : Level
    {
        public override string Id => "lantern";
        public override string Name => "LANTERN QUARTER";
        public override string Blurb => "COURIER CAREER · DISTRICT";
        public override int Atmosphere => 5;
        public override (string, string)[] Goals => new[] {
            ("drum", "RIDE UP THE DRUM"), ("flip", "LAND A FLIP OR ROLL"), ("double", "LAND A DOUBLE"), ("air3", "3 SECONDS OF AIR"), ("combo", "HIT A ×4 COMBO"), ("rings", "FLY THROUGH 5 RINGS") };

        readonly List<CourierSpot> spots = new();
        public override List<CourierSpot> Spots => spots;
        LevelContext C; MeshKit K;
        static readonly float[] B = { -260, -156, -52, 52, 156, 260 };
        const float BH = 40, E = 364, CANAL = 12;
        readonly HashSet<(int, int)> special = new();
        Vector3 drumC = new(-260, 0, -52);

        public override string Where(Vector3 p) => new Vector2(p.x - drumC.x, p.z - drumC.z).magnitude < 34 && p.y > 12 ? "drum" : null;

        void Spot(string name, Vector3 pos, string how = "", float radius = 9, bool garage = false) => spots.Add(new CourierSpot { name = name, pos = pos, how = how, radius = radius, garage = garage });

        public override void Build(LevelContext c)
        {
            C = c; K = c.kit; K.chunkSize = 130; c.extent = E + 6;
            Ground(); Canal();
            // the twelve stops (order matters: CourierMode's clients refer to these indices)
            Garage(-52, -52); NanaOko(156, -156); Slurp(-156, 52); CatCafe(52, 156); Voidline(260, 52); LunarLots(-260, -260);
            Vell(-156, 260); Kiki(260, 260); Market(52, -52);
            Spot("BLOSSOM BRIDGE", new Vector3(104, 0, 0));
            Skyway();
            Drum();
            // everything else is city
            for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) if (!special.Contains((i, j))) Block(i, j);
            Wires(); Stunts(); Life();
            c.spawn = new Vector3(-52, .4f, -78); c.spawnYaw = 0;
        }
        int Bi(float v) { for (int i = 0; i < 6; i++) if (Mathf.Abs(B[i] - v) < 1) return i; return -1; }
        void Mark(float x, float z) => special.Add((Bi(x), Bi(z)));

        // ================================================================ ground, canal, plinths
        void Ground()
        {
            foreach (var (z0, z1) in new[] { (-E, -CANAL), (CANAL, E) })
            {
                float th = (z1 - z0) / 8;
                for (float x = -E; x < E - .1f; x += 52) for (float z = z0; z < z1 - .1f; z += th)
                {
                    K.Region(new Vector3(x + 26, 0, z + th / 2));
                    K.Quad(Lib.Asphalt, new Vector3(x, 0, z), new Vector3(x + 52, 0, z), new Vector3(x + 52, 0, z + th), new Vector3(x, 0, z + th), Vector3.up, 1);
                    K.Box(new Vector3(x + 26, -.5f, z + th / 2), new Vector3(26, .5f, th / 2), Quaternion.identity, Lib.Asphalt, tag: "street", safe: true, render: false);
                }
            }
            // block plinths (a kerb-high sidewalk slab) and street lane marks
            foreach (var x in B) foreach (var z in B) K.ChamferBox(new Vector3(x, .1f, z), new Vector3(BH, .1f, BH), Quaternion.identity, .1f, Lib.ConcreteWarm, Lib.ConcreteWarm, "plinth", true);
            foreach (var s in new[] { -312f, -208f, -104f, 0f, 104f, 208f, 312f })
                for (float t = -E + 4; t < E - 4; t += 8)
                {
                    if (Mathf.Abs(t) < CANAL + 2) continue;
                    K.Strip(new Vector3(s, 0, t), new Vector3(s, 0, t + 3.5f), Vector3.up, .18f, .03f, Lib.LedWarm);
                    if (Mathf.Abs(s) < 1 || Mathf.Abs(t) > 300) continue;
                    K.Strip(new Vector3(t, 0, s), new Vector3(t + 3.5f, 0, s), Vector3.up, .18f, .03f, Lib.LedWarm);
                }
        }
        void Canal()
        {
            var water = Lib.Surf(null, 1, new Color(.1f, .09f, .1f), .05f, .3f, false, 0); water.name = "CanalWater";
            K.Box(new Vector3(0, -5.5f, 0), new Vector3(E, .5f, CANAL), Quaternion.identity, water, water, water, "water", false);
            foreach (var sd in new[] { -1f, 1f })
            {
                K.Box(new Vector3(0, -2.5f, sd * (CANAL + .4f)), new Vector3(E, 2.5f, .4f), Quaternion.identity, Lib.Concrete, Lib.ConcreteWarm, null, "wall", false);
                C.Drape(new Vector3(-E, -.2f, sd * (CANAL - .1f)), new Vector3(E, -.2f, sd * (CANAL - .1f)), new Vector3(0, 0, -sd), .55f, 4.5f, .6f);
                for (float x = -E + 10; x < E; x += 18) K.Box(new Vector3(x, .6f, sd * (CANAL + .5f)), new Vector3(.12f, .6f, .12f), Quaternion.identity, Lib.Dark);
            }
            // bridges at every street
            foreach (var x in new[] { -312f, -208f, -104f, 0f, 104f, 208f, 312f })
            {
                K.Box(new Vector3(x, -.4f, 0), new Vector3(12, .4f, CANAL), Quaternion.identity, Lib.Concrete, Lib.Asphalt, Lib.Dark, "street", true);
                foreach (var sd in new[] { -1f, 1f }) { K.ChamferBox(new Vector3(x + sd * 12.4f, .5f, 0), new Vector3(.4f, .5f, CANAL), Quaternion.identity, .1f, Lib.ConcreteWarm, Lib.Moss, "wall", false); K.Strip(new Vector3(x + sd * 12.4f, 1.02f, -CANAL), new Vector3(x + sd * 12.4f, 1.02f, CANAL), Vector3.up, .2f, .02f, Lib.LedWarm); }
                if (Mathf.Abs(x - 104) < 1) foreach (var zz in new[] { -8f, 8f }) foreach (var sd in new[] { -1f, 1f }) C.veg.Add(Vegetation.Kind.Blossom, new Vector3(x + sd * 14.5f, .2f, zz), 1);
            }
        }

        // ================================================================ buildings
        void Tower(Vector3 b, float w, float d, float h, Quaternion q, int seed, bool ad = true)
        {
            var mat = seed % 3 == 1 ? Lib.FacadeDark : Lib.Facade;
            K.ChamferBox(b + Vector3.up * (h / 2 + .2f), new Vector3(w / 2, h / 2, d / 2), q, .6f, mat, Lib.Moss, "roof", true, new FacadeParams(3.6f, 3.4f, seed, seed % 3));
            for (float y = 3.4f * 4; y < h - 2; y += 3.4f * 4)
            {
                K.Box(b + Vector3.up * (y - .4f), new Vector3(w / 2 + .5f, .45f, d / 2 + .5f), q, Lib.ConcreteWarm, Lib.Moss);
                int f = seed % 4; if (C.R() < .55f)
                {
                    var n = q * (f == 0 ? Vector3.forward : f == 1 ? Vector3.back : f == 2 ? Vector3.right : Vector3.left); var al = Vector3.Cross(Vector3.up, n);
                    float hn = f < 2 ? d / 2 : w / 2, ha = f < 2 ? w / 2 : d / 2;
                    C.Drape(b + n * (hn + .9f) + Vector3.up * (y - .2f) - al * ha, b + n * (hn + .9f) + Vector3.up * (y - .2f) + al * ha, n, .6f, y - 3, C.R(.75f, 1.05f));
                }
            }
            if (ad && C.R() < .35f && h > 24)
            {
                int f = C.rng.Next(4); var n = q * (f == 0 ? Vector3.forward : f == 1 ? Vector3.back : f == 2 ? Vector3.right : Vector3.left);
                float hn = f < 2 ? d / 2 : w / 2, span = f < 2 ? w : d;
                C.Billboard(b + n * (hn + 1.4f) + Vector3.up * C.R(14, Mathf.Max(16, h * .7f)), n, Mathf.Min(span * .8f, 22), C.rng.Next(8), true);
            }
            var top = b + Vector3.up * (h + .2f);
            for (int k = 0; k < C.rng.Next(1, 3); k++) { var pc = top + q * new Vector3(C.R(-w / 3, w / 3), 0, C.R(-d / 3, d / 3)); float hh = C.R(5, 14); K.Cylinder(pc, .12f, pc.y + hh, pc.y, 6, Lib.Steel, null); K.Box(pc + Vector3.up * (hh + .2f), Vector3.one * .3f, Quaternion.identity, C.R() < .5f ? Lib.Beacon : Lib.Beacon2); }
            if (C.R() < .4f) C.veg.Add(Vegetation.Kind.Blossom, top + q * new Vector3(C.R(-w / 4, w / 4), 0, C.R(-d / 4, d / 4)), C.R(.6f, .9f));
        }
        void Block(int i, int j)
        {
            var c = new Vector3(B[i], 0, B[j]); int seed = i * 7 + j * 13; var q = Quaternion.identity;
            int kind = (i * 3 + j * 5) % 4;
            if (kind == 0) Tower(c, 64, 64, C.R(20, 46), q, seed);
            else if (kind == 1) { Tower(c + new Vector3(-18, 0, -18), 34, 34, C.R(40, 92), q, seed); Tower(c + new Vector3(18, 0, 18), 30, 30, C.R(14, 30), q, seed + 1); Planter(c + new Vector3(20, 0, -22)); Planter(c + new Vector3(-22, 0, 20)); }
            else if (kind == 2) { for (int k = 0; k < 4; k++) Tower(c + new Vector3((k % 2 == 0 ? -1 : 1) * 19, 0, (k < 2 ? -1 : 1) * 19), 30, 30, C.R(12, 60), q, seed + k, k == 0); }
            else { Tower(c + new Vector3(0, 0, 12), 72, 44, C.R(18, 34), q, seed); for (int k = -1; k <= 1; k++) Planter(c + new Vector3(k * 24, 0, -28)); }
        }
        void Planter(Vector3 p)
        {
            K.ChamferBox(p + Vector3.up * .6f, new Vector3(3, .4f, 3), Quaternion.identity, .2f, Lib.ConcreteWarm, Lib.Moss, "planter", true);
            C.veg.Add(C.R() < .7f ? Vegetation.Kind.Blossom : Vegetation.Kind.Broadleaf, p + Vector3.up * 1f, C.R(.7f, 1));
        }

        // ================================================================ the stops
        void Garage(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z);
            // the VINE YARD: an open workshop shed at the back, a forecourt with the shop sign, vines everywhere
            K.ChamferBox(c + new Vector3(0, 4.2f, 24), new Vector3(30, 4, 12), Quaternion.identity, .4f, Lib.FacadeDark, Lib.Moss, "roof", true);
            K.Box(c + new Vector3(0, 4.2f, 11.7f), new Vector3(20, 3.2f, .3f), Quaternion.identity, Lib.Dark);
            K.Strip(c + new Vector3(-20, 7.8f, 11.5f), c + new Vector3(20, 7.8f, 11.5f), Vector3.back, .3f, .1f, Lib.LedVolt);
            C.Drape(c + new Vector3(-30, 8.2f, 11.6f), c + new Vector3(30, 8.2f, 11.6f), Vector3.back, .9f, 5.5f, .8f);
            C.Sign(c + new Vector3(-14, 0, 11), Vector3.back, 7, "VINE YARD", 0, false);
            foreach (var px in new[] { -32f, 32f }) Planter(c + new Vector3(px, 0, -30));
            C.Billboard(c + new Vector3(0, 22, 36.5f), Vector3.back, 26, 5, true);
            Spot("THE VINE YARD", c + new Vector3(0, .2f, -8), "", 12, true);
        }
        void NanaOko(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z); const float H = 30, R = 30;
            K.Cylinder(c + Vector3.up * .2f, 20, H, .2f, 24, Lib.Facade, null, "wall", false);
            K.Cylinder(c, 25, H, H - .6f, 32, Lib.ConcreteWarm, Lib.Moss, "roof", true);
            for (float y = 7; y < H - 2; y += 7) C.Drape(c + new Vector3(-12, y, -20.6f), c + new Vector3(12, y, -20.6f), Vector3.back, .7f, y - 1, .8f);
            for (int k = 0; k < 5; k++) { var a = k / 5f * Mathf.PI * 2; C.veg.Add(k == 0 ? Vegetation.Kind.Broadleaf : Vegetation.Kind.Blossom, c + new Vector3(Mathf.Cos(a) * 13, H, Mathf.Sin(a) * 13), C.R(.6f, .85f)); for (int s = 0; s < 3; s++) C.veg.Add(Vegetation.Kind.Shrub, c + new Vector3(Mathf.Cos(a) * 15 + C.R(-2, 2), H, Mathf.Sin(a) * 15 + C.R(-2, 2)), C.R(.6f, 1)); }
            // the spiral: 1¼ turns from the plinth to the roof rim; it flattens at the top and the inner wall opens onto the garden
            var cp = new List<Vector3>(); int n = 40;
            for (int k = 0; k <= n; k++) { float a = Mathf.PI + k / (float)n * 2.5f * Mathf.PI, t = k / (float)n; cp.Add(c + new Vector3(Mathf.Cos(a) * R, Mathf.Lerp(.26f, H, Mathf.SmoothStep(0, 1, Mathf.Min(1, t * 1.06f))), Mathf.Sin(a) * R)); }
            Road(cp, 10, (i, cnt, sd) => sd < 0 && i > cnt - 14 ? 0 : 1f, null, "ramp", false);   // inner (left) wall opens onto the garden
            Spot("NANA OKO'S ROOF GARDEN", c + Vector3.up * H, "SPIRAL RAMP", 11);
        }
        void Slurp(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z);
            for (int k = 0; k < 6; k++)
            {
                var p = c + new Vector3(-25 + (k % 3) * 25, 0, (k < 3 ? -1 : 1) * 22);
                K.ChamferBox(p + Vector3.up * 1.4f, new Vector3(5, 1.2f, 3), Quaternion.identity, .2f, Lib.ConcreteWarm, Lib.Dark, "stall", true);
                K.Box(p + new Vector3(0, 3.4f, -1), new Vector3(6, .1f, 4), Quaternion.Euler(-12, 0, 0), k % 2 == 0 ? Lib.Pink : Lib.Volt);
                K.Box(p + new Vector3(0, 2.8f, -3.1f), new Vector3(4, .25f, .05f), Quaternion.identity, Lib.LedWarm);
            }
            Tower(c + new Vector3(0, 0, 0), 22, 16, 18, Quaternion.identity, 41, false);
            C.Billboard(c + new Vector3(0, 13, -8.6f), Vector3.back, 16, 1, true);
            Spot("SLURP DRONE DEPOT", c + new Vector3(0, .2f, -32));
        }
        void CatCafe(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z);
            Tower(c + new Vector3(0, 0, 14), 50, 30, 12, Quaternion.identity, 23, false);
            K.Box(c + new Vector3(0, 6, -1.4f), new Vector3(18, .15f, 2.5f), Quaternion.Euler(-10, 0, 0), Lib.Pink);
            C.Sign(c + new Vector3(-10, 0, -1), Vector3.back, 4, "MOCHI", 0, false);
            foreach (var px in new[] { -26f, 26f }) Planter(c + new Vector3(px, 0, -14));
            Spot("MOCHI CAT CAFÉ", c + new Vector3(0, .2f, -16));
        }
        void Voidline(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z);
            Tower(c + new Vector3(0, 0, 16), 44, 40, 76, Quaternion.identity, 55, false);
            C.Billboard(c + new Vector3(0, 40, -4.6f), Vector3.back, 30, 2, false);
            Spot("VOIDLINE MUTUAL", c + new Vector3(0, .2f, -18));
        }
        void LunarLots(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z);
            Tower(c + new Vector3(0, 0, 14), 60, 34, 10, Quaternion.identity, 61, false);
            C.Billboard(c + new Vector3(0, 22, 31.6f), Vector3.back, 34, 6, false);
            K.ChamferBox(c + new Vector3(0, 11, 31), new Vector3(.8f, 11, .8f), Quaternion.identity, .1f, Lib.Dark, null, "pole", false);
            Spot("LUNAR LOTS SHOWROOM", c + new Vector3(0, .2f, -16));
        }
        void Vell(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z); const float H = 40;
            Tower(c, 56, 56, H, Quaternion.identity, 71, false);
            K.Cylinder(c + Vector3.up * (H + .2f) + new Vector3(14, 0, 14), 5, H + 6, H + .2f, 16, Lib.Steel, Lib.LedTeal);
            C.AddLaunch(new Vector3(-104, .04f, 260), c + Vector3.up * (H + 1.2f), 10);
            C.Sign(new Vector3(-104, 0, 248), Vector3.back, 2.6f, "LAB", 0, true);
            Spot("DR. VELL'S LAB", c + Vector3.up * (H + .2f), "ROOF · LAUNCH PAD OR FLIGHT FINS", 12);
        }
        void Kiki(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z); const float H = 64;
            Tower(c, 40, 40, H, Quaternion.identity, 83, false);
            C.Billboard(c + new Vector3(0, H - 12, -21.4f), Vector3.back, 30, 4, false);
            for (int k = 0; k < 3; k++) C.veg.Add(Vegetation.Kind.Blossom, c + new Vector3(-12 + k * 12, H + .2f, 12), .8f);
            C.AddLaunch(new Vector3(208, .04f, 260), c + Vector3.up * (H + 1.2f), 12);
            C.Sign(new Vector3(208, 0, 248), Vector3.back, 2.6f, "KIKI", 0, true);
            Spot("KIKI'S PENTHOUSE", c + Vector3.up * (H + .2f), "ROOF · LAUNCH PAD OR FLIGHT FINS", 12);
        }
        void Market(float x, float z)
        {
            Mark(x, z); var c = new Vector3(x, 0, z);
            for (int k = 0; k < 8; k++)
            {
                var p = c + new Vector3(-30 + (k % 4) * 20, 0, k < 4 ? 26 : 6);
                K.ChamferBox(p + Vector3.up * 1.3f, new Vector3(4, 1.1f, 2.5f), Quaternion.identity, .2f, Lib.ConcreteWarm, Lib.Dark, "stall", true);
                K.Box(p + new Vector3(0, 3.2f, -.8f), new Vector3(5, .1f, 3.5f), Quaternion.Euler(-12, 0, 0), k % 3 == 0 ? Lib.Pink : k % 3 == 1 ? Lib.Volt : Lib.ConcreteWarm);
            }
            Spot("CANAL MARKET", c + new Vector3(0, .2f, 34));
        }

        // ================================================================ skyway
        /// <summary>A floating road: walls of height wallH(i, n, side) (0 = open), optional frame adjustment, LED edges.</summary>
        List<Frame> Road(IList<Vector3> cp, float width, System.Func<int, int, float, float> wallH, System.Func<int, int, Frame, Frame> adjust, string tag, bool grip)
        {
            var tr = new Track { closed = false }; var (pts, _) = TrackLevel.Resample(cp, false);
            for (int i = 0; i < pts.Count; i++) { tr.p.Add(pts[i]); tr.s.Add(i * 2); tr.w.Add(width); tr.flag.Add(0); }
            TrackLevel.Frames(tr);
            var F = new List<Frame>(); int n = tr.Count;
            for (int i = 0; i < n; i++) { var f = new Frame(tr.p[i], tr.r[i], tr.u[i], tr.s[i]); F.Add(adjust != null ? adjust(i, n, f) : f); }
            float hw = width / 2;
            IList<Vector2> Prof(int i)
            {
                float l = wallH(i, n, -1), r = wallH(i, n, 1);
                return new List<Vector2> { new(-hw - .6f, l + .05f), new(-hw, l), new(-hw, 0), new(hw, 0), new(hw, r), new(hw + .6f, r + .05f) };
            }
            K.Sweep(F, Prof, Lib.Asphalt, tag: tag, safe: true, grip: grip);
            K.Sweep(F, i => { var p = Prof(i); return new List<Vector2> { p[0], new(-hw - .6f, -1.3f), new(hw + .6f, -1.3f), p[5] }; }, Lib.ConcreteWarm, flip: true, collide: false);
            for (int i = 0; i + 2 < n; i += 2)
                foreach (var sd in new[] { -1f, 1f })
                {
                    float wh = wallH(i, n, sd); if (wh < .1f) continue;
                    K.Strip(F[i].p + F[i].r * sd * (hw - .02f) + F[i].u * .2f, F[i + 2].p + F[i + 2].r * sd * (hw - .02f) + F[i + 2].u * .2f, -F[i].r * sd, .1f, .02f, Lib.LedWarm);
                }
            return F;
        }
        void Skyway()
        {
            // up from the south end of street x = 0, round the west side and back down the north end of the same street
            const float Y = 18, O = 334;
            var cp = new List<Vector3> { new(0, .06f, -226), new(0, 1.5f, -246), new(0, 8, -276), new(0, 15, -302), new(-10, Y, -324), new(-40, Y, -O), new(-120, Y, -O), new(-220, Y, -O), new(-300, Y, -O), new(-324, Y, -324),
                new(-O, Y, -300), new(-O, Y, -156), new(-O, Y, 0), new(-O, Y, 156), new(-O, Y, 300), new(-324, Y, 324), new(-300, Y, O), new(-220, Y, O), new(-120, Y, O), new(-40, Y, O), new(-10, Y, 324), new(0, 15, 302), new(0, 8, 276), new(0, 1.5f, 246), new(0, .06f, 226) };
            var F = Road(cp, 16, (i, n, sd) => 1.05f, null, "skyway", false);
            for (int i = 6; i < F.Count - 6; i += 15)
            {
                var f = F[i]; if (f.p.y < 8 || Mathf.Abs(f.p.z) < CANAL + 3) continue;
                K.ChamferBox(new Vector3(f.p.x, (f.p.y - 1.3f) / 2, f.p.z), new Vector3(1.8f, (f.p.y - 1.3f) / 2, 1.8f), Quaternion.LookRotation(Vector3.Cross(f.r, Vector3.up)), .3f, Lib.Concrete, null, "pillar", false);
                if (i % 30 == 6) C.Drape(f.p - f.r * 8.6f - Vector3.up * 1.2f - Vector3.Cross(Vector3.up, f.r) * 5, f.p - f.r * 8.6f - Vector3.up * 1.2f + Vector3.Cross(Vector3.up, f.r) * 5, -f.r, .8f, f.p.y - 3, .8f);
            }
            Spot("OVERPASS PARK", new Vector3(-O, Y, -156), "SKYWAY", 10);
            for (int k = 0; k < 4; k++) C.veg.Add(Vegetation.Kind.Blossom, new Vector3(-O - 12, 0, -170 + k * 9), 1.1f);
        }

        // ================================================================ THE DRUM
        void Drum()
        {
            Mark(drumC.x, drumC.z); var c = drumC; const float RW = 34, R = 27, TOP = 30, BANK = 55;
            // the silo: a ring wall with a doorway low on its south-east, open to the sky, hung with vines and an ad
            float door0 = -48 * Mathf.Deg2Rad, door1 = -22 * Mathf.Deg2Rad;
            for (int part = 0; part < 2; part++)
            {
                var F = new List<Frame>(); int N = 96;
                for (int k = 0; k <= N; k++)
                {
                    float a = k / (float)N * Mathf.PI * 2; if (part == 0 && a > door0 + Mathf.PI * 2 - .001f) break;
                    float aa = part == 0 ? door1 + k / (float)N * (Mathf.PI * 2 - (door1 - door0)) : a; var d = new Vector3(Mathf.Cos(aa), 0, Mathf.Sin(aa));
                    F.Add(new Frame(c + d * RW, d, Vector3.up, aa * RW));
                }
                float y0 = part == 0 ? .2f : 9, y1 = part == 0 ? 9 : 36;
                var prof = new List<Vector2> { new(0, y0), new(0, y1), new(1.2f, y1), new(1.2f, y0) };
                K.Sweep(F, _ => prof, Lib.Facade, tag: "wall", safe: false, uvU: .4f);
            }
            for (int k = 0; k < 10; k++) { float a = k / 10f * Mathf.PI * 2 + .3f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var al = Vector3.Cross(Vector3.up, d); C.Drape(c + d * (RW + 1.6f) + Vector3.up * 35.6f - al * 9, c + d * (RW + 1.6f) + Vector3.up * 35.6f + al * 9, d, .9f, 30, 1); }
            C.Billboard(c + new Vector3(-RW - 1.8f, 24, 0), Vector3.left, 22, 3, true);
            // the banked spiral: in through the door, three turns up the wall at 55°, levelling out onto the crow's nest
            var cp = new List<Vector3> { c + new Vector3(R, .26f, -52), c + new Vector3(R, .3f, -36) };   // from the street to the south, through the door
            int n = 3 * 32;
            for (int k = 0; k <= n; k++) { float a = k / 32f * Mathf.PI * 2; cp.Add(c + new Vector3(Mathf.Cos(a) * R, .3f + (TOP - .3f) * Mathf.SmoothStep(0, 1, k / (float)n), Mathf.Sin(a) * R)); }
            Road(cp, 10, (i, cnt, sd) => sd < 0 && i > cnt - 18 ? 0 : (sd < 0 ? .4f : 1.2f), (i, cnt, f) =>
            {
                // bank toward the centre, easing in after the door and out before the platform
                float ease = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(14, 34, i)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(cnt - 34, cnt - 10, i)));
                var inward = c - f.p; inward.y = 0; inward.Normalize(); var t = Vector3.Cross(f.r, f.u);
                var u = (Vector3.up * Mathf.Cos(BANK * Mathf.Deg2Rad * ease) + inward * Mathf.Sin(BANK * Mathf.Deg2Rad * ease)); u = (u - t * Vector3.Dot(u, t)).normalized;
                var r = Vector3.Cross(u, t).normalized; if (Vector3.Dot(r, f.r) < 0) r = -r;
                return new Frame(f.p, r, u, f.s);
            }, "drum", true);
            // the crow's nest: a disc platform on a column in the middle, flush with the spiral's end
            K.Cylinder(c, R - 5, TOP, TOP - .8f, 32, Lib.ConcreteWarm, Lib.ConcreteWarm, "nest", true);
            K.Cylinder(c, 3, TOP - .8f, .2f, 12, Lib.Dark, null, "pillar", false);
            for (int k = 0; k < 6; k++) { float a = k / 6f * Mathf.PI * 2; C.veg.Add(Vegetation.Kind.Shrub, c + new Vector3(Mathf.Cos(a) * 14, TOP, Mathf.Sin(a) * 14), 1); }
            C.AddRing(c + Vector3.up * 20, Vector3.right, 6);
            Spot("THE DRUM", c + Vector3.up * TOP, "UP THE DRUM WALL", 11);
        }

        // ================================================================ details, stunts, life
        void Wires()
        {
            // lantern wires strung across the streets between facing blocks
            for (int k = 0; k < 40; k++)
            {
                float s = new[] { -208f, -104f, 104f, 208f }[k % 4], t = B[(k / 4) % 6] + C.R(-26, 26); bool alongX = k % 2 == 0;
                if (!alongX && Mathf.Abs(t) < CANAL + 4) continue;
                var a = alongX ? new Vector3(s - 12.5f, 7.5f, t) : new Vector3(t, 7.5f, s - 12.5f); var b = alongX ? new Vector3(s + 12.5f, 7.5f, t) : new Vector3(t, 7.5f, s + 12.5f);
                if (Mathf.Abs(a.z) < CANAL + 2 || Mathf.Abs(b.z) < CANAL + 2) continue;
                C.Wire(a, b, 1.2f, true);
            }
        }
        void Stunts()
        {
            // canal jumps on the outer streets, a kicker or two on the long avenues, rings over them
            foreach (var x in new[] { -312f, 312f }) foreach (var sd in new[] { -1f, 1f })
            {
                var start = new Vector3(x, .05f, sd * (CANAL + 34)); var dir = new Vector3(0, 0, -sd);
                K.Prism(CityLevel.Curve(16, 17, 6), 10, start, sd > 0 ? 180 : 0, Lib.Volt, Lib.ConcreteWarm, "kicker");
            }
            C.AddRing(new Vector3(-312, 9, 0), Vector3.forward, 6); C.AddRing(new Vector3(312, 9, 0), Vector3.forward, 6);
            K.Prism(CityLevel.Curve(20, 20, 7), 10, new Vector3(-104, .05f, -150), 0, Lib.Volt, Lib.ConcreteWarm, "kicker"); C.AddRing(new Vector3(-104, 11, -110), Vector3.forward, 6);
            K.Prism(CityLevel.Curve(20, 20, 7), 10, new Vector3(208, .05f, 150), 180, Lib.Volt, Lib.ConcreteWarm, "kicker"); C.AddRing(new Vector3(208, 11, 110), Vector3.back, 6);
            C.AddPad(new Vector3(-104, .04f, -190), Vector3.forward, 36); C.AddPad(new Vector3(208, .04f, 190), Vector3.back, 36);
        }
        void Life()
        {
            if (C.amb == null) return;
            foreach (var (r, y, n, sp) in new[] { (220f, 110f, 14, 34f), (300f, 140f, 16, -38f), (160f, 160f, 10, 30f) })
            {
                var lane = new List<Vector3>(); for (int i = 0; i < 48; i++) { float a = i / 48f * Mathf.PI * 2; lane.Add(new Vector3(Mathf.Sin(a) * r, y + Mathf.Sin(a * 3) * 5, Mathf.Cos(a) * r)); }
                C.amb.AddLane(lane, n, sp);
            }
            foreach (var c in new[] { new Vector3(-100, 80, 100), new Vector3(150, 95, -80), new Vector3(0, 120, 250) }) C.amb.AddFlock(c, C.R(25, 40), C.rng.Next(10, 16));
            C.amb.petals = true;
        }
    }
}
