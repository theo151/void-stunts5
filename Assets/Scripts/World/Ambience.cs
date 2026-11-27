using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VoidStunts
{
    /// <summary>
    /// The city breathing: lanes of hover traffic with head/tail lights, drifting blossom petals around the camera, flocks of
    /// birds wheeling between towers, and blinking aircraft beacons. Everything is GPU-instanced and costs a handful of draws.
    /// </summary>
    public class Ambience : MonoBehaviour
    {
        class Lane { public Vector3[] p; public float[] cum; public float len; public float[] s; public float[] v; public float lateral; }
        class Flock { public Vector3 c; public float r, w, h, phase; public int n; }
        readonly List<Lane> lanes = new(); readonly List<Flock> flocks = new();
        public Camera cam; public bool petals;
        Mesh body, tail, head, petal, bird;
        readonly Matrix4x4[] bufB = new Matrix4x4[1023], bufT = new Matrix4x4[1023];
        Vector3[] pp, pv; const int PETALS = 220, RAIN = 700; Vector3[] rp; Mesh streak; static Material rainMat; float boltT = 6, bolt; System.Random rng = new(99);
        float R() => (float)rng.NextDouble();

        public void Init(Camera c)
        {
            cam = c;
            body = Box(new[] { (new Vector3(0, 0, 0), new Vector3(.95f, .32f, 2.2f)), (new Vector3(0, .38f, -.3f), new Vector3(.6f, .18f, 1.1f)), (new Vector3(0, -.36f, 0), new Vector3(.7f, .05f, 1.6f)) });
            tail = Box(new[] { (new Vector3(0, .05f, -2.21f), new Vector3(.85f, .05f, .02f)) });
            head = Box(new[] { (new Vector3(-.6f, .02f, 2.21f), new Vector3(.18f, .05f, .02f)), (new Vector3(.6f, .02f, 2.21f), new Vector3(.18f, .05f, .02f)), (new Vector3(0, -.4f, 0), new Vector3(.55f, .02f, 1.3f)) });
            petal = Quad(.16f, .12f); bird = Bird();
            pp = new Vector3[PETALS]; pv = new Vector3[PETALS]; rp = new Vector3[RAIN]; streak = Quad(.018f, 1.15f);
            if (rainMat == null) { rainMat = new Material(Lib.Emissive) { name = "Rain", enableInstancing = true }; rainMat.SetColor("_BaseColor", new Color(.62f, .68f, .76f)); rainMat.SetFloat("_Intensity", .75f); rainMat.SetFloat("_FarDim", 0); }
        }

        /// <summary>A traffic lane: a closed polyline flown at a steady speed by <paramref name="cars"/> hover cars (negative speed flies it backwards).</summary>
        public void AddLane(IList<Vector3> loop, int cars, float speed, float lateral = 0)
        {
            var L = new Lane { p = new Vector3[loop.Count + 1], cum = new float[loop.Count + 1], lateral = lateral };
            for (int i = 0; i < loop.Count; i++) L.p[i] = loop[i]; L.p[loop.Count] = loop[0];
            for (int i = 1; i < L.p.Length; i++) L.cum[i] = L.cum[i - 1] + Vector3.Distance(L.p[i - 1], L.p[i]);
            L.len = L.cum[^1]; L.s = new float[cars]; L.v = new float[cars];
            for (int k = 0; k < cars; k++) { L.s[k] = R() * L.len; L.v[k] = speed * (.85f + R() * .3f); }
            lanes.Add(L);
        }
        public void AddFlock(Vector3 centre, float radius, int n) => flocks.Add(new Flock { c = centre, r = radius, n = n, w = (R() < .5f ? -1 : 1) * (.18f + R() * .12f), h = R() * 6, phase = R() * 6 });

        (Vector3 p, Vector3 d) At(Lane L, float s)
        {
            s = Mathf.Repeat(s, L.len); int lo = 0, hi = L.cum.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (L.cum[mid] <= s) lo = mid; else hi = mid; }
            float f = (s - L.cum[lo]) / Mathf.Max(.001f, L.cum[hi] - L.cum[lo]); var d = (L.p[hi] - L.p[lo]).normalized;
            return (Vector3.Lerp(L.p[lo], L.p[hi], f), d);
        }

        void LateUpdate()
        {
            if (cam == null) return; float dt = Time.deltaTime, t = Time.time; var cp = cam.transform.position;
            var big = new Bounds(cp, Vector3.one * 6000);
            // traffic
            int n = 0;
            foreach (var L in lanes)
                for (int k = 0; k < L.s.Length && n < 1023; k++)
                {
                    L.s[k] += L.v[k] * dt; var (p, d) = At(L, L.s[k]); if (L.v[k] < 0) d = -d;
                    var side = Vector3.Cross(Vector3.up, d).normalized; p += side * L.lateral + Vector3.up * Mathf.Sin(t * .7f + k) * .6f;
                    if ((p - cp).sqrMagnitude > 1400 * 1400) continue;
                    bufB[n++] = Matrix4x4.TRS(p, Quaternion.LookRotation(d) * Quaternion.Euler(0, 0, Mathf.Sin(t + k * 1.7f) * 4), Vector3.one * 1.6f);
                }
            if (n > 0)
            {
                Graphics.RenderMeshInstanced(new RenderParams(Lib.Dark) { worldBounds = big, shadowCastingMode = ShadowCastingMode.Off }, body, 0, bufB, n);
                Graphics.RenderMeshInstanced(new RenderParams(Lib.LedRed) { worldBounds = big, shadowCastingMode = ShadowCastingMode.Off }, tail, 0, bufB, n);
                Graphics.RenderMeshInstanced(new RenderParams(Lib.LedWarm) { worldBounds = big, shadowCastingMode = ShadowCastingMode.Off }, head, 0, bufB, n);
            }
            // birds: each flock wheels round its centre, wings flapping by squashing the mesh
            n = 0;
            foreach (var F in flocks)
                for (int k = 0; k < F.n && n < 1023; k++)
                {
                    float a = t * F.w + k * .23f + F.phase, rr = F.r * (1 + Mathf.Sin(k * 2.1f) * .15f);
                    var p = F.c + new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(t * .4f + k) * 3 + F.h, Mathf.Sin(a) * rr);
                    var d = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * Mathf.Sign(F.w);
                    float flap = .35f + .65f * Mathf.Abs(Mathf.Sin(t * 9 + k * 1.3f));
                    bufT[n++] = Matrix4x4.TRS(p, Quaternion.LookRotation(d), new Vector3(1, flap, 1) * 1.1f);
                }
            if (n > 0) Graphics.RenderMeshInstanced(new RenderParams(Lib.Ink) { worldBounds = big, shadowCastingMode = ShadowCastingMode.Off }, bird, 0, bufT, n);
            // petals: a drifting box of them around the camera, wrapped so the air is always full
            if (petals && Atmos.Rain < .5f)
            {
                var wind = new Vector3(1.4f + Mathf.Sin(t * .3f) * .8f, -.9f, .6f);
                for (int i = 0; i < PETALS; i++)
                {
                    var rel = pp[i] - cp;
                    if (pv[i] == Vector3.zero || Mathf.Abs(rel.x) > 30 || Mathf.Abs(rel.y) > 18 || Mathf.Abs(rel.z) > 30)
                    { pp[i] = cp + new Vector3(R() * 60 - 30, R() * 36 - 12, R() * 60 - 30); pv[i] = new Vector3(R() - .5f, R() * .3f, R() - .5f); }
                    pp[i] += (wind + pv[i] + new Vector3(Mathf.Sin(t * 2 + i), 0, Mathf.Cos(t * 1.7f + i)) * .6f) * dt;
                    bufT[i] = Matrix4x4.TRS(pp[i], Quaternion.Euler(t * 90 + i * 37, t * 60 + i * 11, i * 23), Vector3.one);
                }
                Graphics.RenderMeshInstanced(new RenderParams(Lib.Petal) { worldBounds = big, shadowCastingMode = ShadowCastingMode.Off }, petal, 0, bufT, PETALS);
            }
            // rain: streaks falling past the camera with a slant of wind; now and then a distant double flash of lightning
            if (Atmos.Rain > 0)
            {
                var wind = new Vector3(3.5f, -30, 1.5f); var fl = cam.transform.forward; fl.y = 0; var face = fl.sqrMagnitude > .01f ? Quaternion.LookRotation(fl.normalized) : Quaternion.identity;
                var tilt = Quaternion.FromToRotation(Vector3.down, wind.normalized);
                int nr = Mathf.RoundToInt(RAIN * Atmos.Rain);
                for (int i = 0; i < nr; i++)
                {
                    var rel = rp[i] - cp;
                    if (rp[i] == Vector3.zero || rel.y < -14 || Mathf.Abs(rel.x) > 26 || Mathf.Abs(rel.z) > 26) rp[i] = cp + new Vector3(R() * 52 - 26, R() * 32 - 6, R() * 52 - 26);
                    rp[i] += wind * dt;
                    bufT[i % 1023] = Matrix4x4.TRS(rp[i], tilt * face, Vector3.one);
                    if (i % 1023 == 1022 || i == nr - 1) Graphics.RenderMeshInstanced(new RenderParams(rainMat) { worldBounds = big, shadowCastingMode = ShadowCastingMode.Off }, streak, 0, bufT, i % 1023 + 1);
                }
                boltT -= dt; if (boltT <= 0) { boltT = 7 + R() * 14; bolt = 1; }
                bolt = Mathf.Max(0, bolt - dt * 3.2f);
                float env = bolt > .7f ? 1 : bolt > .55f ? .15f : bolt > .3f ? .8f : bolt * 2;
                Shader.SetGlobalFloat("_VS_Lightning", env * Atmos.Rain);
            }
            else Shader.SetGlobalFloat("_VS_Lightning", 0);
            // aircraft beacons on the antennas: a slow shared blink in two phases
            float b1 = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Sin(t * 2.2f) * 3)), b2 = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Sin(t * 2.2f + 2.4f) * 3));
            Lib.Beacon.SetFloat("_Intensity", .2f + 3.6f * b1); Lib.Beacon2.SetFloat("_Intensity", .2f + 3.6f * b2);
        }

        // ---------- meshes ----------
        static Mesh Box((Vector3 c, Vector3 h)[] boxes)
        {
            var v = new List<Vector3>(); var nn = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            foreach (var (c, h) in boxes)
                for (int f = 0; f < 6; f++)
                {
                    var n = f switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.up, 3 => Vector3.down, 4 => Vector3.forward, _ => Vector3.back };
                    var a = Mathf.Abs(n.y) > .5f ? Vector3.right : Vector3.up; var bb = Vector3.Cross(n, a);
                    int i0 = v.Count;
                    foreach (var (sa, sb) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    { v.Add(c + Vector3.Scale(n + a * sa + bb * sb, h)); nn.Add(n); uv.Add(new Vector2(sa, sb)); }
                    t.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
                }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(nn); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            var cols = new Color[v.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; m.colors = cols;
            m.RecalculateTangents(); m.RecalculateBounds(); return m;
        }
        static Mesh Quad(float w, float h)
        {
            var m = new Mesh();
            m.SetVertices(new List<Vector3> { new(-w / 2, -h / 2, 0), new(w / 2, -h / 2, 0), new(w / 2, h / 2, 0), new(-w / 2, h / 2, 0) });
            m.SetNormals(new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            // the middle of a blossom cluster in the atlas reads as a single petal at this size
            m.SetUVs(0, new List<Vector2> { new(.2f, .7f), new(.26f, .7f), new(.26f, .76f), new(.2f, .76f) });
            m.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            m.SetTangents(new List<Vector4> { new(1, 0, 0, 1), new(1, 0, 0, 1), new(1, 0, 0, 1), new(1, 0, 0, 1) });
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }, 0); m.RecalculateBounds(); return m;
        }
        static Mesh Bird()
        {
            var m = new Mesh();
            m.SetVertices(new List<Vector3> { new(0, 0, .3f), new(-.9f, .35f, -.1f), new(0, 0, -.3f), new(.9f, .35f, -.1f) });
            m.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            m.SetUVs(0, new List<Vector2> { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero }); m.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            m.SetTangents(new List<Vector4> { new(1, 0, 0, 1), new(1, 0, 0, 1), new(1, 0, 0, 1), new(1, 0, 0, 1) });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 1, 0, 2, 3, 0, 3, 2 }, 0); m.RecalculateBounds(); return m;
        }
    }
}
