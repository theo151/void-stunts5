using System.Collections.Generic;
using UnityEngine;

namespace VoidStunts
{
    /// <summary>
    /// COURIER OF THE VINES — a little delivery RPG. Take jobs from the district's residents, carry cargo that reacts to how
    /// you drive, earn credits and reputation, and spend them at the VINE YARD on upgrades that open up the city
    /// (launch pads, flight fins, mag-grip). Higher reputation brings stranger clients and stranger cargo.
    /// Progress is saved (PlayerPrefs, keys vs.cr.*).
    /// </summary>
    public class CourierMode
    {
        // ------------------------------------------------------------------ data
        public class Cargo
        {
            public string id, name, quirk; public int tier; public float fragile = 1, thresh = 10, gravity = 1, drive = 1, payMul = 1;
            public bool cools, upright, balloons, stream, strict, egg;
        }
        public static readonly Cargo[] CARGO = {
            new Cargo { id = "bonsai", name = "BONSAI", quirk = "FRAGILE · LAND SOFT", tier = 1, fragile = 1.2f },
            new Cargo { id = "noodles", name = "HOT NOODLES", quirk = "COOLING · BE QUICK", tier = 1, fragile = .5f, cools = true },
            new Cargo { id = "docs", name = "LEGAL DOCUMENTS", quirk = "STRICT DEADLINE", tier = 1, fragile = .2f, strict = true },
            new Cargo { id = "balloons", name = "PARTY BALLOONS", quirk = "FLOATY · HARD LANDINGS POP THEM", tier = 2, fragile = 0, gravity = .62f, balloons = true },
            new Cargo { id = "cat", name = "SLEEPING CAT", quirk = "STAY UPRIGHT · NO FLIPS", tier = 2, fragile = .4f, upright = true },
            new Cargo { id = "rock", name = "MOON ROCK", quirk = "HEAVY · SLUGGISH · PAYS BIG", tier = 3, fragile = .15f, gravity = 1.3f, drive = .78f, payMul = 1.6f },
            new Cargo { id = "stream", name = "KIKI-CAM LIVESTREAM", quirk = "DO TRICKS · TIPS FROM CHAT", tier = 3, fragile = .3f, stream = true },
            new Cargo { id = "egg", name = "THE EGG", quirk = "EXTREMELY FRAGILE · PAYS A FORTUNE", tier = 4, fragile = 6, thresh = 6, egg = true, payMul = 2.6f },
        };
        public class Client { public string name; public int spot; public string offer, thanks, sad; public string[] cargo; }
        // spot indices refer to DistrictLevel.Spots (0 = the VINE YARD garage)
        public static readonly Client[] CLIENTS = {
            new Client { name = "NANA OKO", spot = 1, cargo = new[] { "bonsai", "noodles", "cat" }, offer = "Bring it gently. It's older than your car.", thanks = "Not a leaf out of place. Have a biscuit.", sad = "You drive like my late husband. He drove into a canal." },
            new Client { name = "SLURP DEPOT", spot = 2, cargo = new[] { "noodles", "noodles", "balloons" }, offer = "Hot in nine seconds or it's free. It's never free.", thanks = "Still steaming! You're hired. Again.", sad = "Cold noodles. The customer is writing a poem about it." },
            new Client { name = "MOCHI CAT CAFÉ", spot = 3, cargo = new[] { "cat", "cat", "bonsai" }, offer = "She's asleep. Keep her that way. Wheels down at all times.", thanks = "Still purring. You have the hands of a saint.", sad = "She's awake. She's judging all of us." },
            new Client { name = "VOIDLINE MUTUAL", spot = 4, cargo = new[] { "docs", "docs", "egg" }, offer = "Signed by noon or the premiums triple. It is not noon. Hurry.", thanks = "On time. Your premium has been lowered by 0.2%.", sad = "Late. We've raised your premium out of spite." },
            new Client { name = "LUNAR LOTS", spot = 5, cargo = new[] { "rock", "rock", "balloons" }, offer = "Genuine moon rock. Mostly genuine. Heavy, definitely.", thanks = "The buyer cried. Good tears, we think.", sad = "It's chipped. We'll call it 'weathered'." },
            new Client { name = "DR. VELL", spot = 6, cargo = new[] { "egg", "bonsai", "docs" }, offer = "Precious sample. Do NOT do a barrel roll.", thanks = "Intact! Science thanks you. Science rarely does.", sad = "That was the last one. Of anything. Ever." },
            new Client { name = "KIKI", spot = 7, cargo = new[] { "stream", "stream", "balloons" }, offer = "We're live! Do flips. Chat is watching. Chat is ALWAYS watching.", thanks = "Chat went insane. You're famous now. Sorry.", sad = "Chat fell asleep. I lost forty thousand followers." },
            new Client { name = "MARKET AUNTIES", spot = 8, cargo = new[] { "noodles", "bonsai", "balloons" }, offer = "Quick quick, the stall opens in a minute.", thanks = "Good child. Take a dumpling for the road.", sad = "Hmph. Next time we call the drone." },
            new Client { name = "THE DRUM CREW", spot = 11, cargo = new[] { "stream", "rock", "docs" }, offer = "Bring it up the wall. Yes, the wall.", thanks = "Up the wall and not a scratch. Respect.", sad = "Wall one, you zero." },
        };
        public class Job { public Client client; public Cargo cargo; public int from, to; public float pay, limit, dist; public string needs; }
        public class Upgrade { public string id, name, what; public int[] cost; }
        public static readonly Upgrade[] UPGRADES = {
            new Upgrade { id = "susp", name = "SOFT SUSPENSION", what = "LESS CARGO DAMAGE ON LANDINGS", cost = new[] { 300, 700, 1400 } },
            new Upgrade { id = "cradle", name = "CARGO CRADLE", what = "CARGO SHRUGS OFF KNOCKS", cost = new[] { 450, 1100 } },
            new Upgrade { id = "fuel", name = "FUEL CELLS", what = "BOOST AND FLIGHT LAST LONGER", cost = new[] { 350, 800, 1500 } },
            new Upgrade { id = "launch", name = "LAUNCH PASS", what = "UNLOCKS THE PINK LAUNCH PADS", cost = new[] { 600 } },
            new Upgrade { id = "grip", name = "MAG-GRIP TYRES", what = "STICK TO WALLS AND THE DRUM", cost = new[] { 900 } },
            new Upgrade { id = "fins", name = "FLIGHT FINS", what = "DOUBLE-TAP IN THE AIR TO FLY", cost = new[] { 1600, 2400 } },
        };

        // ------------------------------------------------------------------ state
        public int credits, rep, delivered; readonly Dictionary<string, int> up = new();
        public readonly List<Job> board = new(); public Job job; public bool carrying;
        public float condition = 1, timer, tips; float lastScore, boredT, wakeT, coolT;
        public string status = "";
        readonly Game g; readonly CarController car; readonly Scoring sc; readonly List<CourierSpot> spots; readonly LevelContext ctx;
        readonly System.Random rng = new();
        GameObject pickMark, dropMark; Material pickMat, dropMat;

        public int Tier => rep < 3 ? 1 : rep < 8 ? 2 : rep < 15 ? 3 : rep < 25 ? 4 : 5;
        public int NextTierAt => rep < 3 ? 3 : rep < 8 ? 8 : rep < 15 ? 15 : rep < 25 ? 25 : 999;
        public int Level(string id) => up.TryGetValue(id, out var v) ? v : 0;
        public bool InGarage => (car.rb.position - spots[0].pos).magnitude < 30;
        public CourierSpot Target => job == null ? null : spots[carrying ? job.to : job.from];

        public CourierMode(Game game, CarController c, Scoring s, Level level, LevelContext context)
        {
            g = game; car = c; sc = s; spots = level.Spots; ctx = context;
            credits = PlayerPrefs.GetInt("vs.cr.credits", 150); rep = PlayerPrefs.GetInt("vs.cr.rep", 0); delivered = PlayerPrefs.GetInt("vs.cr.done", 0);
            foreach (var u in UPGRADES) up[u.id] = PlayerPrefs.GetInt("vs.cr.up." + u.id, 0);
            sc.onLand += OnLand; lastScore = sc.score;
            pickMat = new Material(Lib.LedVolt); dropMat = new Material(Lib.LedPink);
            pickMark = Beacon("Pickup", pickMat); dropMark = Beacon("Drop", dropMat);
            ApplyUpgrades(); Refresh();
        }
        public void Dispose()
        {
            car.gravityScale = car.driveScale = car.fuelDrainScale = 1; car.flightEnabled = car.gripEnabled = true; Scoring.launchEnabled = true;
            if (pickMark) Object.Destroy(pickMark); if (dropMark) Object.Destroy(dropMark);
            SetPadLook(true);
        }
        void Save()
        {
            PlayerPrefs.SetInt("vs.cr.credits", credits); PlayerPrefs.SetInt("vs.cr.rep", rep); PlayerPrefs.SetInt("vs.cr.done", delivered);
            foreach (var kv in up) PlayerPrefs.SetInt("vs.cr.up." + kv.Key, kv.Value); PlayerPrefs.Save();
        }
        GameObject Beacon(string n, Material m)
        {
            var go = new GameObject(n);
            Geo.Obj("Beam", go.transform, Geo.Cylinder(.35f, .35f, 140, 8, true), m, new Vector3(0, 70, 0), default, false);
            Geo.Obj("Ring", go.transform, Geo.Torus(6, .14f, 6, 48), m, new Vector3(0, .25f, 0), new Vector3(Mathf.PI / 2, 0, 0), false);
            go.SetActive(false); return go;
        }

        // ------------------------------------------------------------------ upgrades
        public void ApplyUpgrades()
        {
            Scoring.launchEnabled = Level("launch") > 0; car.flightEnabled = Level("fins") > 0; car.gripEnabled = Level("grip") > 0;
            car.fuelDrainScale = new[] { 1f, .8f, .65f, .5f }[Level("fuel")] * (Level("fins") > 1 ? .7f : 1);
            SetPadLook(Scoring.launchEnabled);
        }
        void SetPadLook(bool on) { foreach (var p in ctx.pads) if (p.target.HasValue && p.mr) p.mr.sharedMaterial.SetFloat("_Intensity", on ? 3f : .35f); }
        public string Buy(string id)
        {
            var u = System.Array.Find(UPGRADES, x => x.id == id); int lv = Level(id);
            if (lv >= u.cost.Length) return "ALREADY MAXED";
            if (credits < u.cost[lv]) return "NOT ENOUGH CREDITS";
            credits -= u.cost[lv]; up[id] = lv + 1; ApplyUpgrades(); Save(); return null;
        }

        // ------------------------------------------------------------------ jobs
        public void Refresh()
        {
            board.Clear(); int guard = 0;
            while (board.Count < 3 && guard++ < 60)
            {
                var cl = CLIENTS[rng.Next(CLIENTS.Length)]; var cg = System.Array.Find(CARGO, c => c.id == cl.cargo[rng.Next(cl.cargo.Length)]);
                if (cg.tier > Tier) continue; if (board.Exists(j => j.client == cl)) continue;
                // half the time the client sends something out, half the time they're waiting for it
                int other = 1 + rng.Next(spots.Count - 1); if (other == cl.spot) continue;
                bool outbound = rng.Next(2) == 0; int from = outbound ? cl.spot : other, to = outbound ? other : cl.spot;
                // don't offer rooftop jobs you can't reach yet
                bool canFly = Level("launch") > 0 || Level("fins") > 0;
                if (!canFly && (spots[from].how.Contains("LAUNCH") || spots[to].how.Contains("LAUNCH"))) continue;
                float d = Vector3.Distance(spots[from].pos, spots[to].pos) + Vector3.Distance(car.rb.position, spots[from].pos) * .3f;
                var jb = new Job { client = cl, cargo = cg, from = from, to = to, dist = d };
                jb.pay = Mathf.Round((90 + d * .55f) * (1 + .25f * (cg.tier - 1)) * cg.payMul / 5) * 5;
                jb.limit = Mathf.Round(d / (cg.strict ? 21 : 17) + 25);
                var needs = new List<string>(); foreach (var i in new[] { from, to }) if (!string.IsNullOrEmpty(spots[i].how)) needs.Add(spots[i].how);
                jb.needs = string.Join(" · ", needs);
                board.Add(jb);
            }
        }
        public void Accept(Job j)
        {
            job = j; carrying = false; condition = 1; tips = 0; timer = 0; boredT = 0; wakeT = 0; coolT = 0; lastScore = sc.score;
            Say(j.client.name + ": " + j.client.offer);
        }
        public void Abandon() { if (job == null) return; job = null; carrying = false; rep = Mathf.Max(0, rep - 1); Save(); ResetCargo(); Refresh(); Say("JOB DROPPED · REPUTATION −1"); }
        void ResetCargo() { car.gravityScale = car.driveScale = 1; }
        void Say(string s) => g.ui.Toast(s);

        // ------------------------------------------------------------------ per frame
        public void Tick(float dt)
        {
            var pos = car.rb.position;
            pickMark.SetActive(job != null && !carrying); dropMark.SetActive(job != null && carrying);
            if (job != null) { pickMark.transform.position = spots[job.from].pos; dropMark.transform.position = spots[job.to].pos; }
            if (job == null) { status = ""; return; }
            timer += dt; var tg = Target; float dist = Vector3.Distance(pos, tg.pos);
            float speed = car.rb.linearVelocity.magnitude;
            // arrive: inside the ring, wheels down, under 14 m/s
            if (dist < tg.radius && car.grounded > 0 && speed < 14)
            {
                if (!carrying) { carrying = true; timer = 0; car.gravityScale = job.cargo.gravity; car.driveScale = job.cargo.drive; Say("PICKED UP · " + job.cargo.name + " · " + job.cargo.quirk); g.sound.Sfx("mode"); }
                else { Deliver(); return; }
            }
            if (carrying) CargoTick(dt);
            string where = Bearing(tg.pos);
            status = (carrying ? "DELIVER TO " : "PICK UP AT ") + tg.name + " · " + Mathf.RoundToInt(dist) + " M " + where;
        }
        string Bearing(Vector3 p)
        {
            var d = p - car.rb.position; float up = d.y; d.y = 0; var f = car.transform.forward; f.y = 0;
            float a = Vector3.SignedAngle(f, d, Vector3.up); string s = Mathf.Abs(a) < 30 ? "AHEAD" : Mathf.Abs(a) > 140 ? "BEHIND" : a > 0 ? "RIGHT" : "LEFT";
            if (up > 8) s += " · " + Mathf.RoundToInt(up) + " M UP"; return s;
        }
        void CargoTick(float dt)
        {
            var cg = job.cargo; float cm = CradleMul();
            if (car.impact > 7 && cg.fragile > 0) Hurt((car.impact - 7) * .012f * cg.fragile * cm, "KNOCK");
            if (cg.cools) { coolT += dt; if (coolT > 16) condition = Mathf.Max(.15f, condition - dt * .02f); }
            if (cg.upright)
            {
                wakeT -= dt;
                if (car.transform.up.y < .25f && wakeT <= 0) { wakeT = 3; Hurt(.3f, null); Say("THE CAT IS AWAKE. THE CAT IS DISAPPOINTED."); }
            }
            if (cg.stream)
            {
                float d = sc.score - lastScore; lastScore = sc.score;
                if (d > 0) { tips += d * .04f; boredT = 0; } else boredT += dt;
                if (boredT > 14) { condition = Mathf.Max(.2f, condition - dt * .03f); if (boredT % 6 < dt) Say("CHAT IS BORED. DO A FLIP."); }
            }
            if (cg.strict && timer > job.limit) condition = 0;
        }
        void OnLand(float impact, Vector3 p, Vector3 n)
        {
            if (job == null || !carrying) return; var cg = job.cargo;
            float susp = new[] { 1f, .75f, .55f, .4f }[Level("susp")];
            if (cg.balloons && impact > 11) { condition = Mathf.Max(0, condition - .12f); Say("POP! · " + Mathf.RoundToInt(condition * 100) + "% OF THE BALLOONS LEFT"); return; }
            if (impact > cg.thresh && cg.fragile > 0) Hurt((impact - cg.thresh) * .03f * cg.fragile * susp * CradleMul(), cg.egg ? "CRACK" : "THUD");
        }
        float CradleMul() => new[] { 1f, .8f, .6f }[Level("cradle")];
        void Hurt(float a, string what)
        {
            if (a <= 0) return; float before = condition; condition = Mathf.Clamp01(condition - a);
            if (what != null && before - condition > .04f) Say(what + " · " + job.cargo.name + " " + Mathf.RoundToInt(condition * 100) + "%");
        }
        void Deliver()
        {
            var j = job; var cg = j.cargo;
            float late = Mathf.Max(0, timer - j.limit), timeMul = cg.strict && late > 0 ? 0 : Mathf.Clamp(1 - late / j.limit, .5f, 1);
            float speedBonus = Mathf.Max(0, j.limit - timer) * 2;
            int pay = Mathf.RoundToInt(j.pay * condition * timeMul + speedBonus + tips);
            bool good = condition > .6f && timeMul > .9f;
            int oldTier = Tier;
            credits += pay; delivered++; rep += good ? (condition > .95f ? 2 : 1) : 0; Save();
            g.ui.Bank("+₵ " + pay.ToString("N0"), j.client.name + " · " + cg.name + " " + Mathf.RoundToInt(condition * 100) + "%" + (speedBonus > 0 ? " · FAST +" + Mathf.RoundToInt(speedBonus) : "") + (tips > 1 ? " · TIPS +" + Mathf.RoundToInt(tips) : "") + (Tier > oldTier ? " · TIER " + Tier + "! NEW CLIENTS" : ""), !good);
            Say(j.client.name + ": " + (good ? j.client.thanks : j.client.sad));
            g.sound.Sfx(good ? "goal" : "bail"); Haptics.Play(good ? Haptics.Kind.Success : Haptics.Kind.Error);
            job = null; carrying = false; ResetCargo(); Refresh();
        }
    }
}
