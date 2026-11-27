using System.Collections.Generic;
using UnityEngine;

namespace VoidStunts
{
    /// <summary>
    /// HALO PARK — a rooftop sky circuit. Twelve overgrown towers stand in a ring round a tall spire, stepping down 104 → 20 m.
    /// Every roof is a skate spot built for a line:
    ///  · the outer half is a LANE: land, pick up speed, hit the kicker aimed across the gap at the next (lower) roof;
    ///  · the outer edge is a mag-grip QUARTER-PIPE to carve and turn on;
    ///  · the inner half is a FEATURE: a volcano bowl to drop into, a spine to transfer, or a blossom garden.
    /// The lowest roof's SKY LAUNCH pad fires you back up to the top roof, so the line never ends; the top roof's launch throws
    /// you onto the HALO, a banked grip ring round the spire 125 m up. The streets below have launch pads back up to the roofs.
    /// </summary>
    public class ParkLevel : Level
    {
        public override string Id => "halo";
        public override string Name => "HALO PARK";
        public override string Blurb => "ROOFTOP SKY CIRCUIT · FREESTYLE";
        public override int Atmosphere => 5; // EMBER
        public override (string, string)[] Goals => new[] {
            ("gap", "CLEAR A ROOFTOP GAP"), ("launch", "TAKE A SKY LAUNCH"), ("halo", "RIDE THE HALO"),
            ("bowl", "DROP INTO A ROOF BOWL"), ("double", "LAND A DOUBLE"), ("air3", "3 SECONDS OF AIR") };

        public const int N = 12; const float RING = 150, S = 22, LANE = -8.5f;
        public static readonly float[] HEIGHT = { 104, 96, 88, 80, 72, 64, 56, 48, 40, 32, 26, 20 };
        LevelContext C; MeshKit K;
        public readonly List<(Vector3 lip, Vector3 dir, float deg, int from)> kickers = new();
        readonly Vector3[] centre = new Vector3[N]; readonly Quaternion[] rot = new Quaternion[N];
        const float HALO_R = 60, HALO_Y = 125;

        /// <summary>Which roof (if any) a point sits on.</summary>
        public int RoofAt(Vector3 p)
        {
            for (int i = 0; i < N; i++)
            {
                var l = Quaternion.Inverse(rot[i]) * (p - centre[i]);
                if (Mathf.Abs(l.x) < S + 1 && Mathf.Abs(l.z) < S + 1 && Mathf.Abs(l.y - HEIGHT[i]) < 14) return i;
            }
            return -1;
        }
        public override bool Gap(AirInfo a, Vector3 land) { int f = RoofAt(a.start), t = RoofAt(land); return f >= 0 && t >= 0 && f != t; }
        public override string Special(AirInfo a, Vector3 land) => RoofAt(land) >= 0 && Game.I != null && Game.I.score != null && (Game.I.score.launchFrom - a.start).magnitude < 14 ? "launch" : null;
        public override string Where(Vector3 p) => p.y > HALO_Y - 8 && Mathf.Abs(new Vector2(p.x, p.z).magnitude - HALO_R) < 9 ? "halo" : null;

        public Vector3 Local(int i, Vector3 p) => Quaternion.Inverse(rot[i]) * (p - centre[i]);
        Vector3 L(int i, float x, float y, float z) => centre[i] + rot[i] * new Vector3(x, y, z);

        public override void Build(LevelContext c)
        {
            C = c; K = c.kit; K.chunkSize = 120; c.extent = 330;
            for (int i = 0; i < N; i++)
            {
                float th = i * 360f / N * Mathf.Deg2Rad; centre[i] = new Vector3(Mathf.Sin(th), 0, Mathf.Cos(th)) * RING;
                rot[i] = Quaternion.LookRotation(new Vector3(Mathf.Cos(th), 0, -Mathf.Sin(th)));   // forward = the ride direction round the ring
            }
            Streets();
            for (int i = 0; i < N; i++) Tower(i);
            for (int i = 0; i < N - 1; i++) Kicker(i);
            // close the loop and reach the halo
            C.AddLaunch(L(N - 1, LANE, HEIGHT[N - 1] + .04f, 10), L(0, LANE, HEIGHT[0] + .5f, -8), 9);
            var hp = new Vector3(0, HALO_Y + 1.2f, HALO_R - 1); C.AddLaunch(L(0, 9, HEIGHT[0] + .04f, -12), hp, 7);
            Spire(); Halo(); Outskirts(); Life();
            c.spawn = L(0, LANE, HEIGHT[0], -16); c.spawnYaw = rot[0].eulerAngles.y;
        }

        // ================================================================ towers and roofs
        void Tower(int i)
        {
            float H = HEIGHT[i]; var q = rot[i]; var b = centre[i];
            var mat = i % 3 == 1 ? Lib.FacadeDark : Lib.Facade;
            K.ChamferBox(b + Vector3.up * (H / 2), new Vector3(S, H / 2, S), q, .15f, mat, Lib.ConcreteWarm, "roof", true, new FacadeParams(3.6f, 3.4f, i * 7, i % 3));
            // storeys bands + vine curtains off the cornices on every face
            for (float y = 3.4f * 6; y < H - 4; y += 3.4f * 6)
            {
                K.Box(b + Vector3.up * (y - .5f), new Vector3(S + .7f, .55f, S + .7f), q, Lib.ConcreteWarm, Lib.Moss);
                for (int f = 0; f < 4; f++)
                {
                    if (C.R() > .6f) continue;
                    var n = q * (f == 0 ? Vector3.forward : f == 1 ? Vector3.back : f == 2 ? Vector3.right : Vector3.left); var al = Vector3.Cross(Vector3.up, n);
                    var e = b + n * (S + 1.2f) + Vector3.up * (y - .1f); C.Drape(e - al * S, e + al * S, n, .6f, y - 2, C.R(.8f, 1.15f));
                }
            }
            // roof rim LEDs and a lip of vines spilling off the roof edge
            for (int f = 0; f < 4; f++)
            {
                var n = q * (f == 0 ? Vector3.forward : f == 1 ? Vector3.back : f == 2 ? Vector3.right : Vector3.left); var al = Vector3.Cross(Vector3.up, n);
                var e = b + n * (S + .02f) + Vector3.up * (H - .35f); K.Strip(e - al * S, e + al * S, n, .14f, .02f, f < 2 ? Lib.LedWarm : Lib.LedPink);
                C.Drape(b + n * (S + .6f) + Vector3.up * (H - .1f) - al * S, b + n * (S + .6f) + Vector3.up * (H - .1f) + al * S, n, .45f, H - 6, .9f);
            }
            // outer edge: a mag-grip quarter-pipe the length of the roof
            var F = new List<Frame>();
            for (int k = 0; k <= 22; k++) { float z = -S + k * 2; F.Add(new Frame(L(i, -S + 7.2f, H + .03f, z), q * Vector3.left, Vector3.up, z)); }
            var qp = new List<Vector2> { new(-.01f, 0) };
            for (int k = 1; k <= 8; k++) { float t = k / 8f * Mathf.PI / 2; qp.Add(new Vector2(6 * Mathf.Sin(t), 6 * (1 - Mathf.Cos(t)))); }
            qp.Add(new Vector2(6, 7.5f)); qp.Add(new Vector2(7.2f, 7.51f)); qp.Add(new Vector2(7.2f, 0));
            K.Sweep(F, _ => qp, Lib.Pink, tag: "edge", safe: true, grip: true, uvU: .5f);
            foreach (var (f, o) in new[] { (F[0], q * Vector3.back), (F[^1], q * Vector3.forward) })
            {
                var poly = new List<Vector2>(qp); var tris = MeshKit.Triangulate(poly);
                for (int k = 0; k < tris.Count; k += 3) K.Tri(Lib.ConcreteWarm, f.p + f.r * poly[tris[k]].x + f.u * poly[tris[k]].y, f.p + f.r * poly[tris[k + 1]].x + f.u * poly[tris[k + 1]].y, f.p + f.r * poly[tris[k + 2]].x + f.u * poly[tris[k + 2]].y, o, 1);
            }
            K.Tube(F.ConvertAll(f => f.p + f.r * 5.9f + Vector3.up * 7.4f), .13f, 6, Lib.Alu);
            // lane markings: a glowing guide down the lane to the kicker
            for (float z = -S + 2; z < S - 8; z += 4) K.Strip(L(i, LANE, H, z), L(i, LANE, H, z + 2), Vector3.up, .25f, .04f, Lib.LedVolt);
            // inner-edge parapet with planters
            K.ChamferBox(L(i, S - .4f, H + .5f, 0), new Vector3(.4f, .5f, S), q, .1f, Lib.ConcreteWarm, Lib.Moss, "wall", false);
            // the inner-half feature
            int kind = i % 4;
            if (kind == 1 || kind == 3 && i < N - 1) Volcano(L(i, 10.5f, H, 3), H);
            else if (kind == 2) Spine(i, H);
            else Garden(i, H);
            if (i % 2 == 0 && i < N - 1) C.AddPad(L(i, LANE, H + .04f, -2), q * Vector3.forward, 34);
        }
        void Volcano(Vector3 c, float H)
        {
            // a bowl you can ride in and out of: floor → steep transition to a rim 5 m up → a long slope back down to the roof
            const int NF = 64; var F = new List<Frame>();
            for (int k = 0; k < NF; k++) { float a = k / (float)NF * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); F.Add(new Frame(c + Vector3.up * .3f, d, Vector3.up, a * 6)); }
            var prof = new List<Vector2> { new(0, 0), new(2, 0), new(3.5f, 0) };
            for (int k = 1; k <= 8; k++) { float t = k / 8f * 80 * Mathf.Deg2Rad; prof.Add(new Vector2(3.5f + 4.7f * Mathf.Sin(t), 4.7f * (1 - Mathf.Cos(t)))); }
            prof.Add(new Vector2(8.6f, 4.9f)); prof.Add(new Vector2(9.2f, 4.7f));
            for (int k = 1; k <= 5; k++) { float t = k / 5f; prof.Add(new Vector2(9.2f + t * 1.6f, 4.7f * (1 - t * t * (3 - 2 * t)) - .27f * t)); }
            K.Sweep(F, _ => prof, Lib.Pink, true, "bowl", true, true, uvU: .5f);
            var rim = new List<Vector3>(); for (int k = 0; k <= NF; k++) { var f = F[k % NF]; rim.Add(f.p + f.r * 8.65f + Vector3.up * 4.95f); }
            K.Tube(rim, .12f, 6, Lib.Alu);
        }
        void Spine(int i, float H)
        {
            var prof = new List<Vector2>();
            for (int k = 0; k <= 6; k++) { float t = k * 12 * Mathf.Deg2Rad; prof.Add(new Vector2(-9 + 6 * Mathf.Sin(t), 6 - 6 * Mathf.Cos(t))); }
            prof.Add(new Vector2(-.3f, 5.5f)); prof.Add(new Vector2(0, 5.7f)); prof.Add(new Vector2(.3f, 5.5f));
            for (int k = 6; k >= 0; k--) { float t = k * 12 * Mathf.Deg2Rad; prof.Add(new Vector2(9 - 6 * Mathf.Sin(t), 6 - 6 * Mathf.Cos(t))); }
            // runs across the roof (inner half), so you can transfer it lane-side ↔ garden-side
            var F = new List<Frame>(); var q = rot[i];
            for (int k = 0; k <= 10; k++) { float z = -16 + k * 3.2f; F.Add(new Frame(L(i, 11, H + .03f, z), q * Vector3.right, Vector3.up, z)); }
            K.Sweep(F, _ => prof, Lib.Pink, tag: "spine", safe: true, grip: true, uvU: .5f);
            var tris = MeshKit.Triangulate(prof);
            foreach (var (f, o) in new[] { (F[0], q * Vector3.back), (F[^1], q * Vector3.forward) })
                for (int k = 0; k < tris.Count; k += 3) K.Tri(Lib.ConcreteWarm, f.p + f.r * prof[tris[k]].x + f.u * prof[tris[k]].y, f.p + f.r * prof[tris[k + 1]].x + f.u * prof[tris[k + 1]].y, f.p + f.r * prof[tris[k + 2]].x + f.u * prof[tris[k + 2]].y, o, 1);
            K.Tube(new List<Vector3> { F[0].p + Vector3.up * 5.7f, F[^1].p + Vector3.up * 5.7f }, .15f, 6, Lib.Alu);
        }
        void Garden(int i, float H)
        {
            for (int k = i == 0 ? 2 : 0; k < 4; k++)   // roof 0 keeps its back corner clear for the halo launch pad
            {
                var p = L(i, C.R(6, 17), H, -16 + k * 10.5f);
                K.ChamferBox(p + Vector3.up * .45f, new Vector3(3.2f, .45f, 3.2f), rot[i], .2f, Lib.ConcreteWarm, Lib.Moss, "planter", true);
                C.veg.Add(C.R() < .75f ? Vegetation.Kind.Blossom : Vegetation.Kind.Broadleaf, p + Vector3.up * .9f, C.R(.7f, 1));
                for (int s = 0; s < 2; s++) C.veg.Add(Vegetation.Kind.Shrub, p + new Vector3(C.R(-2, 2), .9f, C.R(-2, 2)), C.R(.6f, 1));
            }
            // a small kicker in the garden aimed at the quarter-pipe across the lane: kick-to-wall tricks
            K.Prism(CityLevel.Curve(10, 16, 5), 6, L(i, 2.5f, H + .05f, 4), rot[i].eulerAngles.y - 90, Lib.Volt, Lib.ConcreteWarm, "kicker");
        }
        void Kicker(int i)
        {
            float H = HEIGHT[i]; var start = L(i, LANE, H + .05f, S - 9.5f);
            var target = L(i + 1, LANE, HEIGHT[i + 1], -2); var aim = target - start; aim.y = 0; aim.Normalize();
            float yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            var top = CityLevel.Curve(20, 19, 7); K.Prism(top, 9, start, yaw, Lib.Volt, Lib.ConcreteWarm, "kicker");
            var e = top[^1]; var lip = start + aim * e.x + Vector3.up * e.y; kickers.Add((lip, aim, 19, i));
            // a ring at the arc's peak for a 32 m/s launch
            float v = 32, vy = v * Mathf.Sin(19 * Mathf.Deg2Rad), vx = v * Mathf.Cos(19 * Mathf.Deg2Rad), tp = vy / CarController.G;
            C.AddRing(lip + aim * (vx * tp) + Vector3.up * (vy * tp / 2), aim, 6);
        }

        // ================================================================ spire and halo
        void Spire()
        {
            K.ChamferBox(new Vector3(0, 100, 0), new Vector3(16, 100, 16), Quaternion.Euler(0, 45, 0), 1.5f, Lib.FacadeDark, Lib.Dark, "wall", false, new FacadeParams(4, 4, 3, 3));
            K.Cylinder(new Vector3(0, 200, 0), 6, 250, 200, 8, Lib.Dark, Lib.Steel); K.Box(new Vector3(0, 251, 0), new Vector3(1, 1, 1), Quaternion.identity, Lib.Beacon);
            for (int k = 0; k < 4; k++)
            {
                var n = Quaternion.Euler(0, 45 + k * 90, 0) * Vector3.forward;
                C.Billboard(n * 16.8f + Vector3.up * (150 + (k % 2) * 18), n, 24, k * 2 + 1, false);
                for (float y = 30; y < 190; y += 24) C.Drape(n * 16.8f + Vector3.up * y - Vector3.Cross(Vector3.up, n) * 15, n * 16.8f + Vector3.up * y + Vector3.Cross(Vector3.up, n) * 15, n, .5f, 22, 1);
            }
        }
        void Halo()
        {
            // a banked mag-grip ring round the spire: ride it like a velodrome wall, high above the roofs
            const int NF = 120; const float W2 = 8, BANK = 32; var F = new List<Frame>();
            for (int k = 0; k < NF; k++) { float a = k / (float)NF * Mathf.PI * 2; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); F.Add(new Frame(d * HALO_R + Vector3.up * HALO_Y, d, Vector3.up, a * HALO_R)); }
            float tb = Mathf.Tan(BANK * Mathf.Deg2Rad);
            var road = new List<Vector2> { new(-W2 - .6f, -W2 * tb + .5f), new(-W2, -W2 * tb), new(W2, W2 * tb), new(W2 + 1.2f, W2 * tb + 1.4f), new(W2 + 1.5f, W2 * tb + 1.42f) };
            var under = new List<Vector2> { new(-W2 - .6f, -W2 * tb + .5f), new(-W2 - .6f, -W2 * tb - .8f), new(W2 + 1.5f, W2 * tb - .8f), new(W2 + 1.5f, W2 * tb + 1.42f) };
            K.Sweep(F, _ => road, Lib.Asphalt, true, "halo", true, true, uvU: .6f);
            K.Sweep(F, _ => under, Lib.Pink, true, flip: true, collide: false);
            var e1 = new List<Vector3>(); var e2 = new List<Vector3>();
            for (int k = 0; k <= NF; k++) { var f = F[k % NF]; e1.Add(f.p + f.r * (-W2 - .62f) + Vector3.up * (-W2 * tb + .52f)); e2.Add(f.p + f.r * (W2 + 1.52f) + Vector3.up * (W2 * tb + 1.45f)); }
            K.Tube(e1, .1f, 5, Lib.LedPink); K.Tube(e2, .1f, 5, Lib.LedVolt);
            for (int k = 0; k < NF; k += 15)
            {
                var f = F[k]; var a = f.r * 16.5f + Vector3.up * (HALO_Y - 18); var bb = f.p + Vector3.down * (W2 * tb + .8f);
                var mid = (a + bb) / 2; var d = bb - a; K.Box(mid, new Vector3(.5f, .5f, d.magnitude / 2), Quaternion.LookRotation(d), Lib.Dark);
                C.Drape(f.p - f.r * W2 + Vector3.down * 4 - Vector3.Cross(Vector3.up, f.r) * 4, f.p - f.r * W2 + Vector3.down * 4 + Vector3.Cross(Vector3.up, f.r) * 4, -f.r, .8f, 16, .8f);
            }
            C.AddRing(new Vector3(0, HALO_Y + 6, -HALO_R), Vector3.left, 6); C.AddRing(new Vector3(0, HALO_Y + 6, HALO_R), Vector3.right, 6);
        }

        // ================================================================ streets, outskirts, life
        void Streets()
        {
            const float T = 40, E = 280;
            for (float x = -E; x < E - .1f; x += T) for (float z = -E; z < E - .1f; z += T)
            {
                float cx = x + T / 2, cz = z + T / 2; K.Region(new Vector3(cx, 0, cz));
                var mat = Lib.Asphalt;
                K.Quad(mat, new Vector3(x, 0, z), new Vector3(x + T, 0, z), new Vector3(x + T, 0, z + T), new Vector3(x, 0, z + T), Vector3.up, 1);
                K.Box(new Vector3(cx, -.5f, cz), new Vector3(T / 2, .5f, T / 2), Quaternion.identity, mat, tag: "street", safe: true, render: false);
            }
            // glowing street grid, blossom avenue round the ring, a canal inside it
            for (float a = 0; a < 360; a += 2.5f)
            {
                float r = a * Mathf.Deg2Rad, r2 = (a + 2.5f) * Mathf.Deg2Rad;
                foreach (var rad in new[] { 100f, 205f })
                    K.Strip(new Vector3(Mathf.Sin(r), 0, Mathf.Cos(r)) * rad, new Vector3(Mathf.Sin(r2), 0, Mathf.Cos(r2)) * rad, Vector3.up, .3f, .05f, rad < 150 ? Lib.LedPink : Lib.LedWarm);
                if (((int)a) % 15 == 0) { var p = new Vector3(Mathf.Sin(r), 0, Mathf.Cos(r)) * 112; K.ChamferBox(p + Vector3.up * .45f, new Vector3(3, .45f, 3), Quaternion.Euler(0, a, 0), .2f, Lib.ConcreteWarm, Lib.Moss, "planter", true); C.veg.Add(Vegetation.Kind.Blossom, p + Vector3.up * .9f, C.R(.8f, 1.1f)); }
            }
            // street launch pads back up to four roofs
            foreach (var i in new[] { 2, 5, 8, 10 })
            {
                var outward = (centre[i]).normalized; var pad = centre[i] + outward * 42 + Vector3.up * .04f;
                C.AddLaunch(pad, L(i, LANE, HEIGHT[i] + .5f, -4), 7);
                C.Sign(pad + Vector3.Cross(Vector3.up, outward) * 7, outward, 2.5f, "LAUNCH", 0, true);
            }
        }
        void Outskirts()
        {
            // a ring of taller towers closing every view, hung with vines and ads that face the park
            for (int k = 0; k < 30; k++)
            {
                float a = k / 30f * Mathf.PI * 2 + C.R(-.05f, .05f), r = C.R(268, 300); var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r; var n = -p.normalized;
                float w = C.R(28, 40), h = C.R(90, 230); var q = Quaternion.LookRotation(n);
                K.ChamferBox(p + Vector3.up * (h / 2), new Vector3(w / 2, h / 2, 14), q, .9f, k % 3 == 0 ? Lib.FacadeDark : Lib.Facade, Lib.Moss, "wall", false, new FacadeParams(3.6f, 3.4f, k * 13, k % 4));
                var face = p + n * 14.2f; var al = Vector3.Cross(Vector3.up, n);
                for (float y = 20; y < h - 4; y += 20.4f) C.Drape(face - al * (w / 2) + Vector3.up * y, face + al * (w / 2) + Vector3.up * y, n, .55f, y - 3, C.R(.9f, 1.2f));
                if (k % 2 == 0) C.Billboard(face + n * 1.2f + Vector3.up * C.R(45, Mathf.Max(50, h * .6f)), n, Mathf.Min(w * .8f, 30), k / 2, true);
                for (int j = 0; j < 2; j++) { var pc = p + q * new Vector3(C.R(-w / 3, w / 3), h, C.R(-8, 8)); K.Cylinder(pc, .14f, pc.y + 14, pc.y, 6, Lib.Steel, null); K.Box(pc + Vector3.up * 14.2f, new Vector3(.35f, .35f, .35f), Quaternion.identity, j == 0 ? Lib.Beacon : Lib.Beacon2); }
            }
            K.ChamferBox(new Vector3(0, 2, 0), new Vector3(19, 2, 19), Quaternion.Euler(0, 45, 0), .5f, Lib.ConcreteWarm, Lib.Moss);   // spire plinth
        }
        void Life()
        {
            if (C.amb == null) return;
            foreach (var (r, y, n, sp) in new[] { (100f, 145f, 12, 30f), (100f, 160f, 10, -26f), (225f, 115f, 16, 38f), (230f, 135f, 14, -34f) })
            {
                var lane = new List<Vector3>(); for (int i = 0; i < 48; i++) { float a = i / 48f * Mathf.PI * 2; lane.Add(new Vector3(Mathf.Sin(a) * r, y + Mathf.Sin(a * 3) * 4, Mathf.Cos(a) * r)); }
                C.amb.AddLane(lane, n, sp);
            }
            foreach (var c in new[] { new Vector3(80, 130, 40), new Vector3(-120, 110, -60), new Vector3(40, 150, -150), new Vector3(-60, 95, 160) }) C.amb.AddFlock(c, C.R(25, 45), C.rng.Next(10, 16));
            C.amb.petals = true;
        }
    }
}
