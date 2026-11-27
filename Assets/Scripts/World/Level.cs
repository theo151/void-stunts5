using System.Collections.Generic;
using UnityEngine;

namespace VoidStunts
{
    public class Ring { public Vector3 c, n; public float r; public bool active = true; public float cool, flash, side = float.NaN; public Transform t; public Material led; }
    public class Pad { public Vector3 c, d; public float w = 6, l = 11, v = 30, cool; public MeshRenderer mr; public float ok = 1; public Vector3? target; public float apex = 8; }
    /// <summary>A courier stop: where a client lives or a parcel waits. 'how' tells the player how to get there.</summary>
    public class CourierSpot { public string name, how; public Vector3 pos; public float radius = 9; public bool garage; }
    public class AirInfo { public float t, pitch, yaw, roll, maxY; public Vector3 start; public bool crashed; public int rings; }

    /// <summary>Everything a level hands to the game: geometry kit, vegetation, rings, pads, spawn, goals.</summary>
    public class LevelContext
    {
        public MeshKit kit; public Vegetation veg; public Transform root; public Ambience amb;
        public readonly List<Ring> rings = new(); public readonly List<Pad> pads = new();
        public Vector3 spawn; public float spawnYaw; public float extent = 600;
        public System.Random rng;
        public float R() => (float)rng.NextDouble();
        public float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        static Texture2D chevron;
        static readonly Dictionary<string, Material> signMats = new();

        public void AddRing(Vector3 c, Vector3 n, float r = 5)
        {
            var ring = new Ring { c = c, n = n.normalized, r = r };
            var go = new GameObject("Ring"); go.transform.SetParent(root, false); go.transform.position = c; go.transform.rotation = Quaternion.FromToRotation(Vector3.forward, ring.n); go.transform.localScale = Vector3.one * r;
            Geo.Obj("Torus", go.transform, Geo.Torus(1, .07f, 14, 96), Lib.Steel, Vector3.zero);
            ring.led = new Material(Lib.LedVolt);
            var arc = Geo.Torus(1, .028f, 6, 12, Mathf.PI * 2 / 8 * .72f);
            for (int i = 0; i < 8; i++) foreach (var z in new[] { .07f, -.07f }) Geo.Obj("Arc", go.transform, arc, ring.led, new Vector3(0, 0, z), new Vector3(0, 0, i / 8f * Mathf.PI * 2), false);
            ring.t = go.transform; rings.Add(ring);
        }

        static readonly float[] CurtainLen = { 8, 14, 22, 5, 26 }, CurtainW = { 6, 10, 4, 8, 12 };
        /// <summary>
        /// Hangs vine curtains along an edge from a to b (a ledge, a cornice, a deck edge), facing <paramref name="outN"/>.
        /// <paramref name="maxDrop"/> limits how far they may hang (so they never reach a road below); coverage 0…1.
        /// </summary>
        public void Drape(Vector3 a, Vector3 b, Vector3 outN, float coverage = .7f, float maxDrop = 1e6f, float scale = 1)
        {
            if (veg == null) return; outN.y = 0; if (outN.sqrMagnitude < 1e-4f) return; outN.Normalize();
            float L = Vector3.Distance(a, b), yaw = Mathf.Atan2(outN.x, outN.z) * Mathf.Rad2Deg; var dir = (b - a) / Mathf.Max(.01f, L);
            for (float s = R(0, 3); s < L;)
            {
                int k = rng.Next(5); int guard = 0; while (CurtainLen[k] * scale > maxDrop && guard++ < 8) k = rng.Next(5);
                if (CurtainLen[k] * scale > maxDrop) { s += 4; continue; }
                float w = CurtainW[k] * scale;
                if (R() < coverage) veg.AddCurtain(k, a + dir * Mathf.Min(L, s + w / 2) + outN * .4f, yaw + R(-8, 8), scale * R(.85f, 1.1f));
                s += w * R(.7f, 1.05f);
            }
        }
        /// <summary>A giant animated billboard: LED wall in a dark steel frame, a light bar above, vines on the frame corners.</summary>
        public void Billboard(Vector3 centre, Vector3 facing, float width, int ad, bool vines = true)
        {
            facing.y = 0; facing.Normalize(); var r = Vector3.Cross(Vector3.up, facing).normalized; float h = width / 2; var q = Quaternion.LookRotation(facing);
            kit.Box(centre - facing * .5f, new Vector3(width / 2 + .6f, h / 2 + .6f, .45f), q, Lib.Dark, Lib.Dark, Lib.Dark);
            var c = centre + facing * .3f;   // 30 cm proud of the frame: no depth fighting at range
            kit.QuadUV(Lib.Ad(ad), c + r * width / 2 - Vector3.up * h / 2, c - r * width / 2 - Vector3.up * h / 2, c - r * width / 2 + Vector3.up * h / 2, c + r * width / 2 + Vector3.up * h / 2,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
            kit.Strip(centre + Vector3.up * (h / 2 + .7f) - r * (width / 2 + .6f) + facing * .1f, centre + Vector3.up * (h / 2 + .7f) + r * (width / 2 + .6f) + facing * .1f, facing, .25f, .1f, Lib.LedWarm);
            if (vines) foreach (var sd in new[] { -1f, 1f }) if (R() < .75f) veg.AddCurtain(rng.Next(2) == 0 ? 3 : 0, centre + Vector3.up * (h / 2 + .6f) + r * sd * (width / 2 - R(0, 3)) + facing * .7f, Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg, R(.6f, .9f));
        }

        public void AddPad(Vector3 c, Vector3 dir, float v = 30)
        {
            var pad = new Pad { c = c, d = new Vector3(dir.x, 0, dir.z).normalized, v = v };
            if (chevron == null)
            {
                chevron = new Texture2D(64, 128, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
                var px = new Color32[64 * 128];
                for (int y = 0; y < 128; y++) for (int x = 0; x < 64; x++)
                {
                    float u = x / 63f, v2 = y / 127f, ax = Mathf.Abs(u - .5f), vv = Mathf.Repeat(v2 * 3, 1);
                    bool chev = Mathf.Abs(vv - .5f + ax * .9f - .2f) < .07f && ax < .38f, edge = ax > .46f;
                    byte k = (byte)(chev ? 255 : edge ? 150 : 14); px[y * 64 + x] = new Color32(k, k, k, 255);
                }
                chevron.SetPixels32(px); chevron.Apply(true);
            }
            var m = new Material(Lib.LedVolt); m.SetTexture("_BaseMap", chevron); m.SetFloat("_Intensity", 2.4f);
            var go = Geo.Obj("Pad", root, QuadMesh(pad.w, pad.l), m, c + Vector3.up * .04f, default, false);
            go.transform.rotation = Quaternion.LookRotation(pad.d, Vector3.up);
            pad.mr = go.GetComponent<MeshRenderer>(); pads.Add(pad);
        }
        /// <summary>A sky-launch pad: fires the car on a ballistic arc that lands on <paramref name="target"/> (peaking <paramref name="apex"/> m above the higher end).</summary>
        public void AddLaunch(Vector3 c, Vector3 target, float apex = 8)
        {
            var d = target - c; d.y = 0; AddPad(c, d, 0); var p = pads[^1]; p.target = target; p.apex = apex; p.w = 8; p.l = 8;
            p.mr.sharedMaterial.SetColor("_BaseColor", new Color(1f, .45f, .75f)); p.mr.sharedMaterial.SetFloat("_Intensity", 3f);
            p.mr.transform.localScale = new Vector3(8 / 6f, 1, 8 / 11f);
        }
        static Mesh QuadMesh(float w, float l)
        {
            var m = new Geo.M();
            m.v.AddRange(new[] { new Vector3(-w / 2, 0, -l / 2), new Vector3(w / 2, 0, -l / 2), new Vector3(w / 2, 0, l / 2), new Vector3(-w / 2, 0, l / 2) });
            for (int i = 0; i < 4; i++) m.n.Add(Vector3.up);
            m.uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            m.t.AddRange(new[] { 0, 2, 1, 0, 3, 2 }); return Geo.Finish(m);
        }

        /// <summary>A dot-matrix blade sign sticking out of a facade (readable from both sides), or flat on it.</summary>
        public void Sign(Vector3 basePos, Vector3 wallNormal, float y, string word, int theme, bool blade = true)
        {
            string key = word + "|" + theme;
            if (!signMats.TryGetValue(key, out var mat))
            {
                Color[] fg = { new(.83f, 1, 0), new(1, .56f, .72f), new(.96f, .95f, .92f), new(1, .76f, .48f), new(.5f, .91f, .85f) };
                var tex = DotMatrix.Render(word, 12, fg[theme % fg.Length], new Color(.05f, .05f, .055f, 1), true, word.Length > 2, 10);
                tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Trilinear;
                mat = new Material(Lib.Emissive) { name = "Sign" }; mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white); mat.SetFloat("_Intensity", 2.2f); mat.SetFloat("_FarDim", .6f);
                signMats[key] = mat;
            }
            var tx = (Texture2D)mat.GetTexture("_BaseMap"); float aspect = tx.width / (float)tx.height;
            float h = word.Length > 2 ? word.Length * 1.35f : 2.2f, w = h * aspect;
            var n = wallNormal.normalized;
            var right = Vector3.Cross(Vector3.up, n).normalized;
            var center = basePos + Vector3.up * y + (blade ? n * (w / 2 + .5f) : n * .45f);
            var face = blade ? right : n; // blade signs face along the street
            // each face sits just outside the sign's dark body (±0.08 m), never inside it or flush with a wall
            SignFace(mat, center + (blade ? face * .3f : Vector3.zero), Quaternion.LookRotation(-face, Vector3.up), w, h);
            if (blade)
            {
                SignFace(mat, center - face * .3f, Quaternion.LookRotation(face, Vector3.up), w, h);
                kit.Box(center, new Vector3(.08f, h / 2 + .15f, w / 2 + .15f), Quaternion.LookRotation(n, Vector3.up), Lib.Dark);
                kit.Box(basePos + Vector3.up * (y + h / 2 - .2f) + n * .3f, new Vector3(.06f, .06f, .3f), Quaternion.LookRotation(n), Lib.Steel);
            }
        }
        /// <summary>One readable face of a sign: viewer on the face's −z side looking +z, texture +u to the viewer's right.</summary>
        void SignFace(Material mat, Vector3 c, Quaternion q, float w, float h)
        {
            var r = q * Vector3.right * (w / 2); var u = q * Vector3.up * (h / 2);
            kit.QuadUV(mat, c - r - u, c + r - u, c + r + u, c - r + u, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        }
        static Mesh QuadMeshV(float w, float h)
        {
            var m = new Geo.M();
            m.v.AddRange(new[] { new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(w / 2, h / 2, 0), new Vector3(-w / 2, h / 2, 0) });
            for (int i = 0; i < 4; i++) m.n.Add(Vector3.back);
            m.uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }); // viewer on −z looking +z: +x is to the right
            m.t.AddRange(new[] { 0, 1, 2, 0, 2, 3 }); return Geo.Finish(m);
        }

        /// <summary>A sagging cable between two points, optionally hung with warm lanterns.</summary>
        public void Wire(Vector3 a, Vector3 b, float sag, bool lanterns = false)
        {
            var pts = new List<Vector3>(); for (int k = 0; k <= 12; k++) { float t = k / 12f; pts.Add(Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4 * t * (1 - t))); }
            kit.Tube(pts, .035f, 4, Lib.Dark);
            if (lanterns) for (int k = 2; k < 12; k += 2) kit.Box(pts[k] + Vector3.down * .35f, new Vector3(.18f, .24f, .18f), Quaternion.identity, Lib.LedWarm);
        }
    }

    public abstract class Level
    {
        public abstract string Id { get; }
        public abstract string Name { get; }
        public abstract string Blurb { get; }
        public virtual int Look => 0;
        /// <summary>Time-trial circuit (laps + checkpoints) rather than a freestyle sandbox.</summary>
        public virtual bool IsRace => false;
        /// <summary>Default atmosphere preset for this level (-1 = keep the player's choice).</summary>
        public virtual int Atmosphere => -1;
        /// <summary>Below this height the car is put back on its last safe spot (sky levels).</summary>
        public virtual float FallY => -1e9f;
        /// <summary>Overrides the atmosphere's low-mist height (a cloud sea), 0 = keep.</summary>
        public virtual float MistHeight => 0;
        /// <summary>Courier career levels list their stops (spot 0 is the garage).</summary>
        public virtual List<CourierSpot> Spots => null;
        public bool IsCourier => Spots != null;
        public abstract (string id, string text)[] Goals { get; }
        public virtual bool Gap(AirInfo a, Vector3 landPos) => false;
        /// <summary>A named landing (e.g. a race shortcut): returns a goal id or null.</summary>
        public virtual string Special(AirInfo a, Vector3 landPos) => null;
        /// <summary>Called every frame with the car's position: returns a goal id when the car is somewhere special.</summary>
        public virtual string Where(Vector3 carPos) => null;
        /// <summary>Lets a level refine the surface tag a landing reports (e.g. terrain on a mesa top).</summary>
        public virtual string LandTag(string tag, Vector3 p) => tag;
        public abstract void Build(LevelContext c);
        public virtual void Tick(float dt) { }
    }
}
