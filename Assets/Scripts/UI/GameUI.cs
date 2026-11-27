using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VoidStunts
{
    /// <summary>
    /// The interface, built in code. One calm system everywhere:
    /// paper cards (#F2F1ED) with ink type, a soft-grey field for secondary controls, ink for the one primary action,
    /// dark glass capsules over the 3D view, volt only as a small signal (fuel, combo, selected dot), red only for the record dot and bails.
    /// Nothing sits over the car: the HUD lives in the top band, hints sit by the thumb they refer to.
    /// The menu and sheets are rebuilt when the device rotates (portrait = bottom card, landscape = right column).
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public Game game; public bool free;

        // palette
        static readonly Color PaperC = new(.949f, .945f, .929f, .96f), Field = new(.886f, .882f, .867f, 1), Ink = new(.067f, .07f, .075f, 1),
            Ink60 = new(.067f, .07f, .075f, .6f), Ink35 = new(.067f, .07f, .075f, .35f), Ink10 = new(.067f, .07f, .075f, .1f), GlassC = new(.06f, .062f, .068f, .52f),
            White = new(.97f, .965f, .95f, 1), White70 = new(.97f, .965f, .95f, .72f), Volt = new(.831f, 1, 0, 1), Red = new(1, .16f, .12f, 1);

        RectTransform safe, menu, sheet, hud, pause, end, loading;
        int sheetKind = -1; bool portrait, built;

        // hud parts
        Text score, mult, speed, timer, toast, bankPts, bankWhat, countT, coachT, deltaT, jobT; bool raceHud, courierHud; Button jobBtn, shopBtn; RectTransform courierPanel; string courierMsg = "";
        RectTransform bank, toastBox, coachBox, countBox, fuelFill; CanvasGroup bankG, toastG, countG, coachG; Image bankBg;
        float bankT, toastT, countT0 = -1; string countS = "";
        readonly List<Image> thumbDots = new();
        // pause / end
        Text endHead, pauseGoals, endScore, endBest, endStats, endGoals; Text loadingT; 

        // ================================================================ building blocks
        static RectTransform R(string n, Transform p) => UIKit.Rect(n, p);
        static RectTransform At(string n, Transform p, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size) => UIKit.Box(n, p, anchor, pivot, pos, size);
        static void Stretch(RectTransform r, float l, float b, float rt, float t) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rt, -t); }
        static void TopStrip(RectTransform r, float y, float h, float l = 0, float rt = 0) { r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(.5f, 1); r.offsetMin = new Vector2(l, -y - h); r.offsetMax = new Vector2(-rt, -y); }
        static Image Fill(RectTransform r, Color c, Sprite s = null) { var i = r.gameObject.AddComponent<Image>(); i.sprite = s ?? UIKit.CardSprite; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 1.4f; i.color = c; return i; } // ≈8-unit corners: fit every control, never squashed
        static Text T(Transform p, string s, int size, Color c, TextAnchor a, Font f = null) { var t = UIKit.Label(p, s, size, c, a, f ?? UIKit.Mono); t.horizontalOverflow = HorizontalWrapMode.Overflow; return t; }

        /// <summary>A button: shape (pill/card), background, label colour. Haptic tick on press.</summary>
        static Button Btn(Transform p, string label, Color bg, Color fg, int size, System.Action act, Font f = null, bool card = false)
        {
            var r = R("Btn " + label, p); var img = Fill(r, bg, card ? UIKit.CardSprite : UIKit.CardSprite);
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = Color.white; cb.selectedColor = Color.white; cb.pressedColor = new Color(.82f, .82f, .82f); cb.fadeDuration = .05f; b.colors = cb;
            b.onClick.AddListener(() => { Haptics.Play(Haptics.Kind.Selection); game_.sound?.Sfx("tick"); act?.Invoke(); });
            if (label.Length > 0) { var t = T(r, label, size, fg, TextAnchor.MiddleCenter, f ?? UIKit.MonoBold); t.name = "Label"; }
            return b;
        }
        static Game game_;

        public void Build()
        {
            game_ = game;
            UIKit.MakeCanvas(transform, out safe);
            portrait = Screen.height >= Screen.width;
            BuildHud(); BuildPause(); BuildEnd(); BuildMenu(); BuildLoading();
            built = true; ShowMenu();
        }

        // ================================================================ menu
        void BuildMenu()
        {
            bool wasActive = menu == null || menu.gameObject.activeSelf;
            if (menu != null) Destroy(menu.gameObject);
            menu = R("Menu", safe); menu.SetSiblingIndex(1);

            // brand, top-left; a quiet status line; the record dot top-right
            UIKit.Matrix(menu, "VOID STUNTS", 17, portrait ? Ink : Ink, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -22));
            var sub = T(menu, "VS-02  ·  PROTOTYPE  ·  V" + Application.version, 9, Ink60, TextAnchor.UpperLeft); var sr = sub.rectTransform; sr.anchorMin = sr.anchorMax = new Vector2(0, 1); sr.pivot = new Vector2(0, 1); sr.sizeDelta = new Vector2(300, 14); sr.anchoredPosition = new Vector2(23, -46);

            // the card
            var L = game.Levels; int n = L.Length; int cols = portrait ? (n > 3 ? 2 : n) : (n > 4 ? 2 : 1), rowsN = Mathf.CeilToInt(n / (float)cols);
            float tileH = portrait ? (n > 3 ? 62 : 86) : (cols > 1 ? 54 : n > 3 ? 48 : 58), gap = 6;
            float cardH = 38 + rowsN * (tileH + gap) - gap + 14 + 46 + 64 + 44;
            var card = R("Card", menu); Fill(card, PaperC);
            if (portrait) { card.anchorMin = new Vector2(0, 0); card.anchorMax = new Vector2(1, 0); card.pivot = new Vector2(.5f, 0); card.offsetMin = new Vector2(10, 10); card.offsetMax = new Vector2(-10, 10 + cardH); }
            else { card.anchorMin = new Vector2(1, 0); card.anchorMax = new Vector2(1, 1); card.pivot = new Vector2(1, .5f); card.offsetMin = new Vector2(-332, 10); card.offsetMax = new Vector2(-10, -10); }

            float y = 18;
            var lab = T(card, "TRACK", 9, Ink60, TextAnchor.UpperLeft, UIKit.MonoBold); TopStrip(lab.rectTransform, y, 12, 18, 18); y += 20;

            // level tiles: a 2×2 grid (or a row) in portrait, a stack in landscape
            bool compact = tileH < 70;
            for (int i = 0; i < n; i++)
            {
                int k = i; bool on = Settings.level == i; int cI = i % cols, rI = i / cols;
                var b = Btn(card, "", on ? Ink : Field, Ink, 10, () => { if (Settings.level != k) game.SelectLevel(k); }, null, true);
                var r = (RectTransform)b.transform;
                if (portrait || cols > 1) { float ty = y + rI * (tileH + gap); r.anchorMin = new Vector2((float)cI / cols, 1); r.anchorMax = new Vector2((float)(cI + 1) / cols, 1); r.pivot = new Vector2(.5f, 1); r.offsetMin = new Vector2(cI == 0 ? 16 : gap / 2, -ty - tileH); r.offsetMax = new Vector2(cI == cols - 1 ? -16 : -gap / 2, -ty); }
                else TopStrip(r, y + i * (tileH + gap), tileH, 16, 16);
                Color fg = on ? White : Ink, fg2 = on ? White70 : Ink60;
                var nm = T(r, L[i].Name, 12, fg, TextAnchor.UpperLeft, UIKit.Wide); TopStrip(nm.rectTransform, compact ? 9 : 11, 16, 12, 8);
                var bl = T(r, L[i].Blurb, 8, fg2, TextAnchor.UpperLeft); bl.horizontalOverflow = HorizontalWrapMode.Wrap; TopStrip(bl.rectTransform, compact ? 27 : 32, compact ? 12 : 24, 12, 8);
                string bestS;
                if (L[i].IsRace) { float bl2 = PlayerPrefs.GetFloat("vs.lap." + L[i].Id, 0); bestS = bl2 > 0 ? "LAP " + TimeTrial.Fmt(bl2) : "—"; }
                else { int best = Settings.Best(L[i].Id); bestS = best > 0 ? "BEST " + best.ToString("N0") : "—"; }
                var be = T(r, bestS, 8, fg2, portrait || cols > 1 ? TextAnchor.LowerLeft : TextAnchor.UpperRight, UIKit.MonoBold);
                if (portrait || cols > 1) { var br = be.rectTransform; br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(1, 0); br.pivot = new Vector2(0, 0); br.offsetMin = new Vector2(compact ? 40 : 12, compact ? 7 : 9); br.offsetMax = new Vector2(-8, compact ? 19 : 21); }
                else TopStrip(be.rectTransform, 10, 12, 12, 12);
                if (on) { var bar = At("Sel", r, new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, portrait && !compact ? 30 : compact ? 11 : 10), new Vector2(18, 3)); bar.gameObject.AddComponent<Image>().color = Volt; }
            }
            y += portrait || cols > 1 ? rowsN * (tileH + gap) - gap + 14 : n * (tileH + gap) + 8;

            // mode: a segmented control
            var seg = R("Mode", card); Fill(seg, Field, UIKit.CardSprite); TopStrip(seg, y, 36, 16, 16);
            string[] modes = L[Settings.level].IsRace ? new[] { "TIME TRIAL · 3 LAPS", "FREE ROAM" } : L[Settings.level].IsCourier ? new[] { "COURIER · CAREER", "FREE ROAM" } : new[] { "RUN · 3:00", "FREE ROAM" };
            for (int i = 0; i < 2; i++)
            {
                bool on = (i == 1) == free; int k = i;
                var b = Btn(seg, modes[i], on ? White : new Color(0, 0, 0, 0), on ? Ink : Ink60, 10, () => { free = k == 1; BuildMenu(); });
                var r = (RectTransform)b.transform; r.anchorMin = new Vector2(i * .5f, 0); r.anchorMax = new Vector2((i + 1) * .5f, 1); r.offsetMin = new Vector2(i == 0 ? 3 : 1.5f, 3); r.offsetMax = new Vector2(i == 0 ? -1.5f : -3, -3);
            }
            y += 46;

            // the one primary action
            var go = Btn(card, "DRIVE", Ink, White, 14, () => game.StartRun(free), UIKit.Wide); TopStrip((RectTransform)go.transform, y, 54, 16, 16);
            
            y += 64;

            // secondary: four quiet text buttons
            string[] links = { "GARAGE", "LOOKS", "ATMOS", "SETTINGS" };
            var row = R("Links", card);
            if (portrait) TopStrip(row, y, 30, 10, 10); else { row.anchorMin = new Vector2(0, 0); row.anchorMax = new Vector2(1, 0); row.pivot = new Vector2(.5f, 0); row.offsetMin = new Vector2(10, 10); row.offsetMax = new Vector2(-10, 40); }
            for (int i = 0; i < 4; i++)
            {
                int k = i; var b = Btn(row, links[i], new Color(0, 0, 0, 0), Ink, 9, () => OpenSheet(k));
                var r = (RectTransform)b.transform; r.anchorMin = new Vector2(i / 4f, 0); r.anchorMax = new Vector2((i + 1) / 4f, 1); r.offsetMin = r.offsetMax = Vector2.zero;
            }
            if (!wasActive) menu.gameObject.SetActive(false);
        }
        public void RefreshMenu() { if (built) BuildMenu(); }

        // ================================================================ sheets
        void OpenSheet(int k) { sheetKind = k; game.cam.sheetOpen = true; BuildSheet(); }
        void CloseSheet() { sheetKind = -1; if (sheet) Destroy(sheet.gameObject); sheet = null; game.cam.sheetOpen = false; Settings.Save(); BuildMenu(); }

        void BuildSheet()
        {
            if (sheet) Destroy(sheet.gameObject);
            if (sheetKind < 0) return;
            var items = new List<(string label, string tag, bool on, System.Action act)>(); string head = ""; string hint = "";
            if (sheetKind == 0)
            {
                head = "GARAGE";
                for (int i = 0; i < CarVisual.LIVERIES.Length; i++) { int k = i; items.Add((CarVisual.LIVERIES[i].name, "LIVERY", Settings.livery == i, () => { Settings.livery = k; game.visual.ApplyLivery(k); })); }
                for (int i = 0; i < CarVisual.PLUMES.Length; i++) { int k = i; items.Add((CarVisual.PLUMES[i].name, "PLUME", Settings.plume == i, () => { Settings.plume = k; game.visual.ApplyPlume(k); game.PreviewBoost(); })); }
            }
            else if (sheetKind == 1)
            {
                head = "LOOKS"; hint = "TAP TO USE  ·  TAP AGAIN TO STAR  ·  STARRED LOOKS JOIN THE MOMENTUM LADDER";
                for (int i = 0; i < Looks.NAMES.Length; i++)
                {
                    int k = i; bool fav = System.Array.IndexOf(Settings.favs, i) >= 0;
                    items.Add((Looks.NAMES[i], (fav ? "STARRED  ·  " : "") + Looks.SUBS[i], Settings.look == i, () =>
                    {
                        if (Settings.look == k) { var l = new List<int>(Settings.favs); if (l.Contains(k)) l.Remove(k); else l.Add(k); Settings.favs = l.ToArray(); game.looks.favs = l; }
                        else { Settings.look = k; game.looks.SetBase(k); }
                    }));
                }
                items.Add(("AUTO LADDER", Settings.autoLooks ? "ON" : "OFF", Settings.autoLooks, () => { Settings.autoLooks = !Settings.autoLooks; game.looks.auto = Settings.autoLooks; }));
            }
            else if (sheetKind == 2)
            {
                head = "ATMOSPHERE"; var lv = game.Levels[Settings.level];
                if (lv.Atmosphere >= 0) items.Add(("TRACK DEFAULT", Atmos.PRESETS[lv.Atmosphere].name, !Settings.atmosPinned, () => { Settings.atmosPinned = false; game.atmos.Apply(lv.Atmosphere); }));
                for (int i = 0; i < Atmos.PRESETS.Length; i++) { int k = i; items.Add((Atmos.PRESETS[i].name, "", (Settings.atmosPinned || lv.Atmosphere < 0) && Settings.atmos == i, () => { Settings.atmos = k; Settings.atmosPinned = true; game.atmos.Apply(k); })); }
            }
            else
            {
                head = "SETTINGS";
                string[] qd = { "SMOOTHEST", "DEFAULT", "SHARPEST" };
                for (int i = 0; i < 3; i++) { int k = i; items.Add((Settings.QUALITY[i], qd[i], Settings.quality == i, () => { Settings.quality = k; Settings.ApplyQuality(game.veg); })); }
                items.Add(("120 HZ", Settings.hz120 ? "ON" : "OFF", Settings.hz120, () => { Settings.hz120 = !Settings.hz120; Settings.ApplyQuality(game.veg); }));
                items.Add(("SOUND", Settings.sound ? "ON" : "OFF", Settings.sound, () => { Settings.sound = !Settings.sound; game.sound.muted = !Settings.sound; }));
                items.Add(("HAPTICS", Settings.haptics ? "ON" : "OFF", Settings.haptics, () => { Settings.haptics = !Settings.haptics; Haptics.enabled = Settings.haptics; }));
                items.Add(("CONTROL HINTS", Settings.coach ? "ON" : "OFF", Settings.coach, () => { Settings.coach = !Settings.coach; }));
            }

            sheet = R("Sheet", safe);
            var dim = R("Dim", sheet); dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .18f); dim.gameObject.AddComponent<Button>().onClick.AddListener(CloseSheet);
            var card = R("Card", sheet); Fill(card, PaperC);
            int cols = !portrait && items.Count > 7 ? 2 : 1; float rowH = 38; int rows = Mathf.CeilToInt(items.Count / (float)cols);
            float hintH = hint.Length > 0 ? 30 : 0, h = 62 + rows * rowH + hintH + 14;
            if (portrait) { card.anchorMin = new Vector2(0, 0); card.anchorMax = new Vector2(1, 0); card.pivot = new Vector2(.5f, 0); card.offsetMin = new Vector2(10, 10); card.offsetMax = new Vector2(-10, 10 + h); }
            else { float w = cols == 2 ? 470 : 340; card.anchorMin = new Vector2(1, 0); card.anchorMax = new Vector2(1, 1); card.pivot = new Vector2(1, .5f); card.offsetMin = new Vector2(-10 - w, 10); card.offsetMax = new Vector2(-10, -10); }

            var title = T(card, head, 14, Ink, TextAnchor.MiddleLeft, UIKit.Wide); TopStrip(title.rectTransform, 18, 26, 20, 100);
            var done = Btn(card, "DONE", Ink, White, 10, CloseSheet); var dr = (RectTransform)done.transform; dr.anchorMin = dr.anchorMax = new Vector2(1, 1); dr.pivot = new Vector2(1, 1); dr.sizeDelta = new Vector2(76, 32); dr.anchoredPosition = new Vector2(-14, -15);

            for (int i = 0; i < items.Count; i++)
            {
                var (label, tag, on, act) = items[i]; int c = i / rows, rI = i % rows;
                var b = Btn(card, "", new Color(0, 0, 0, 0), Ink, 10, () => { act(); BuildSheet(); });
                var r = (RectTransform)b.transform; r.anchorMin = new Vector2(c / (float)cols, 1); r.anchorMax = new Vector2((c + 1) / (float)cols, 1); r.pivot = new Vector2(.5f, 1);
                r.offsetMin = new Vector2(c == 0 ? 14 : 6, -62 - (rI + 1) * rowH); r.offsetMax = new Vector2(c == cols - 1 ? -14 : -6, -62 - rI * rowH);
                var lt = T(r, label, 11, Ink, TextAnchor.MiddleLeft, UIKit.MonoBold); Stretch(lt.rectTransform, 22, 0, 8, 0);
                if (tag.Length > 0) { var tt = T(r, tag, 8, Ink60, TextAnchor.MiddleRight); Stretch(tt.rectTransform, 120, 0, 8, 0); }
                // selected row: a filled field and a short volt bar at the left edge (no radio circles)
                if (on) { var bgr = R("On", r); bgr.SetAsFirstSibling(); Stretch(bgr, 0, 2, 0, 2); Fill(bgr, Field); var sel = At("Sel", r, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(10, 0), new Vector2(3, 16)); sel.gameObject.AddComponent<Image>().color = Ink; }
                if (rI < rows - 1) { var line = R("Rule", r); line.anchorMin = new Vector2(0, 0); line.anchorMax = new Vector2(1, 0); line.offsetMin = new Vector2(4, 0); line.offsetMax = new Vector2(-4, 1); line.gameObject.AddComponent<Image>().color = Ink10; }
            }
            if (hintH > 0) { var ht = T(card, hint, 8, Ink60, TextAnchor.UpperLeft); ht.horizontalOverflow = HorizontalWrapMode.Wrap; TopStrip(ht.rectTransform, 62 + rows * rowH + 10, hintH, 20, 20); }
            sheet.SetAsLastSibling(); loading.SetAsLastSibling();
        }

        // ================================================================ HUD
        void BuildHud()
        {
            hud = R("Hud", safe);
            // left: score, combo, speed
            score = T(hud, "0", 24, White, TextAnchor.UpperLeft, UIKit.Wide); Corner(score.rectTransform, new Vector2(0, 1), new Vector2(18, -14), new Vector2(240, 30));
            Shade(score);
            mult = T(hud, "", 10, Ink, TextAnchor.MiddleCenter, UIKit.MonoBold); var mb = mult.transform.parent;
            var multBox = At("Combo", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -48), new Vector2(46, 18)); Fill(multBox, Volt, UIKit.CardSprite);
            mult.transform.SetParent(multBox, false); Stretch(mult.rectTransform, 0, 0, 0, 0);
            speed = T(hud, "0 KM/H", 9, White70, TextAnchor.UpperLeft, UIKit.MonoBold); Corner(speed.rectTransform, new Vector2(0, 1), new Vector2(19, -70), new Vector2(160, 14)); Shade(speed);

            // centre: timer capsule with the boost-fuel line under it
            var tb = At("Timer", hud, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(72, 26)); Fill(tb, GlassC, UIKit.CardSprite);
            timer = T(tb, "3:00", 12, White, TextAnchor.MiddleCenter, UIKit.MonoBold); Stretch(timer.rectTransform, 0, 0, 0, 0);
            var fb = At("Fuel", hud, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -46), new Vector2(96, 3)); var fbi = fb.gameObject.AddComponent<Image>(); fbi.color = new Color(1, 1, 1, .22f); fbi.raycastTarget = false;
            deltaT = T(hud, "", 11, White, TextAnchor.UpperCenter, UIKit.MonoBold); Corner(deltaT.rectTransform, new Vector2(.5f, 1), new Vector2(0, -54), new Vector2(160, 16)); deltaT.rectTransform.pivot = new Vector2(.5f, 1); Shade(deltaT);
            // courier: JOBS / SHOP buttons beside pause, and a two-line job status under the capsule
            jobBtn = Btn(hud, "JOBS", Ink, White, 9, () => game.OpenCourier(0), UIKit.MonoBold); Corner((RectTransform)jobBtn.transform, new Vector2(1, 1), new Vector2(-58, -10), new Vector2(62, 38));
            shopBtn = Btn(hud, "SHOP", Volt, Ink, 9, () => game.OpenCourier(1), UIKit.MonoBold); Corner((RectTransform)shopBtn.transform, new Vector2(1, 1), new Vector2(-126, -10), new Vector2(62, 38));
            jobT = T(hud, "", 9, White, TextAnchor.UpperCenter, UIKit.MonoBold); jobT.horizontalOverflow = HorizontalWrapMode.Wrap; jobT.lineSpacing = 1.2f;
            Corner(jobT.rectTransform, new Vector2(.5f, 1), new Vector2(0, -76), new Vector2(330, 34)); jobT.rectTransform.pivot = new Vector2(.5f, 1); Shade(jobT);
            fuelFill = R("Fill", fb); var ffi = fuelFill.gameObject.AddComponent<Image>(); ffi.color = Volt; ffi.raycastTarget = false;

            // right: pause
            var pb = Btn(hud, "", GlassC, White, 10, () => game.Pause(true)); var pr = (RectTransform)pb.transform; pr.anchorMin = pr.anchorMax = new Vector2(1, 1); pr.pivot = new Vector2(1, 1); pr.sizeDelta = new Vector2(38, 38); pr.anchoredPosition = new Vector2(-14, -10);
            for (int i = 0; i < 2; i++) { var bar = At("Bar", pb.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(i == 0 ? -4 : 4, 0), new Vector2(3, 12)); var bi = bar.gameObject.AddComponent<Image>(); bi.color = White; bi.raycastTarget = false; }

            // scoring popup (moves with orientation), toast, count-in, coach
            bank = R("Bank", hud); bankBg = Fill(bank, GlassC); bankBg.raycastTarget = false; bankG = bank.gameObject.AddComponent<CanvasGroup>(); bankG.blocksRaycasts = false;
            bankPts = T(bank, "", 20, White, TextAnchor.UpperCenter, UIKit.Wide); TopStrip(bankPts.rectTransform, 10, 26, 10, 10);
            bankWhat = T(bank, "", 9, White70, TextAnchor.UpperCenter, UIKit.MonoBold); bankWhat.horizontalOverflow = HorizontalWrapMode.Wrap; TopStrip(bankWhat.rectTransform, 40, 26, 12, 12);
            bank.gameObject.SetActive(false);
            toastBox = At("Toast", hud, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -60), new Vector2(300, 26)); Fill(toastBox, GlassC, UIKit.CardSprite).raycastTarget = false; toastG = toastBox.gameObject.AddComponent<CanvasGroup>(); toastG.blocksRaycasts = false;
            toast = T(toastBox, "", 9, White, TextAnchor.MiddleCenter, UIKit.MonoBold); Stretch(toast.rectTransform, 12, 0, 12, 0); toastBox.gameObject.SetActive(false);
            countBox = At("Count", hud, new Vector2(.5f, .64f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(300, 90)); countG = countBox.gameObject.AddComponent<CanvasGroup>(); countG.blocksRaycasts = false;
            countT = T(countBox, "", 54, White, TextAnchor.MiddleCenter, UIKit.Wide); Stretch(countT.rectTransform, 0, 0, 0, 0); Shade(countT); countBox.gameObject.SetActive(false);
            coachBox = R("Coach", hud); Fill(coachBox, GlassC, UIKit.CardSprite).raycastTarget = false; coachG = coachBox.gameObject.AddComponent<CanvasGroup>(); coachG.blocksRaycasts = false;
            coachT = T(coachBox, "", 9, White, TextAnchor.MiddleCenter, UIKit.MonoBold); Stretch(coachT.rectTransform, 14, 0, 14, 0); coachBox.gameObject.SetActive(false);
            for (int i = 0; i < 4; i++) { var r = At("Thumb", hud, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, i % 2 == 0 ? new Vector2(6, 6) : new Vector2(12, 12)); var d = r.gameObject.AddComponent<Image>(); d.color = new Color(1, 1, 1, i % 2 == 0 ? .35f : .75f); d.raycastTarget = false; thumbDots.Add(d); d.enabled = false; }
            PlaceBank();
            hud.gameObject.SetActive(false);
        }
        static void Corner(RectTransform r, Vector2 a, Vector2 pos, Vector2 size) { r.anchorMin = r.anchorMax = a; r.pivot = a; r.sizeDelta = size; r.anchoredPosition = pos; }
        static void Shade(Text t) { var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .35f); s.effectDistance = new Vector2(0, -1); }
        void PlaceBank()
        {
            if (portrait) { bank.anchorMin = bank.anchorMax = new Vector2(.5f, .78f); bank.pivot = new Vector2(.5f, .5f); bank.sizeDelta = new Vector2(280, 72); bank.anchoredPosition = Vector2.zero; }
            else { bank.anchorMin = bank.anchorMax = new Vector2(1, 1); bank.pivot = new Vector2(1, 1); bank.sizeDelta = new Vector2(260, 72); bank.anchoredPosition = new Vector2(-14, -58); }
        }

        public void Bank(string pts, string what, bool bail)
        {
            bankPts.text = pts; bankWhat.text = what; bankPts.color = bail ? Red : White;
            bankT = 2.1f; bank.gameObject.SetActive(true);
        }
        public void Toast(string t) { toast.text = t; toastT = 2.6f; toastBox.sizeDelta = new Vector2(Mathf.Clamp(t.Length * 6.2f + 32, 120, 380), 26); toastBox.gameObject.SetActive(true); }
        public void Count(string s) { countS = s; countT.text = s; countT0 = Time.unscaledTime; countBox.gameObject.SetActive(s.Length > 0); }
        public void Coach(string s)
        {
            if (!Settings.coach || string.IsNullOrEmpty(s)) { coachBox.gameObject.SetActive(false); return; }
            if (coachT.text != s) coachT.text = s;
            float w = Mathf.Clamp(s.Length * 5.9f + 34, 140, 360);
            Vector2 a = s.StartsWith("LEFT") ? new Vector2(0, 0) : s.StartsWith("RIGHT") ? new Vector2(1, 0) : new Vector2(.5f, 0);
            coachBox.anchorMin = coachBox.anchorMax = a; coachBox.pivot = a; coachBox.sizeDelta = new Vector2(w, 26); coachBox.anchoredPosition = new Vector2(a.x == 0 ? 16 : a.x == 1 ? -16 : 0, 18);
            coachBox.gameObject.SetActive(true);
        }

        // ================================================================ pause / end / loading
        RectTransform Modal(string name, float w, float h, out RectTransform card)
        {
            var m = R(name, safe); var dim = R("Dim", m); dim.gameObject.AddComponent<Image>().color = new Color(.04f, .04f, .045f, .4f);
            card = At("Card", m, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(w, h)); Fill(card, PaperC);
            return m;
        }
        static Button Row(RectTransform card, string label, bool primary, float y, float h, System.Action a, float l = 16, float r = 16)
        {
            var b = Btn(card, label, primary ? Ink : Field, primary ? White : Ink, primary ? 12 : 10, a, primary ? UIKit.Wide : null);
            var rt = (RectTransform)b.transform; rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(.5f, 0); rt.offsetMin = new Vector2(l, y); rt.offsetMax = new Vector2(-r, y + h); return b;
        }
        void BuildPause()
        {
            pause = Modal("Pause", 312, 360, out var c);
            var t = T(c, "PAUSED", 16, Ink, TextAnchor.UpperLeft, UIKit.Wide); TopStrip(t.rectTransform, 20, 22, 20, 20);
            var g = T(c, "GOALS", 9, Ink60, TextAnchor.UpperLeft, UIKit.MonoBold); TopStrip(g.rectTransform, 54, 12, 20, 20);
            pauseGoals = T(c, "", 9, Ink, TextAnchor.UpperLeft); pauseGoals.lineSpacing = 1.25f; TopStrip(pauseGoals.rectTransform, 72, 140, 20, 20);
            Row(c, "RESUME", true, 104, 48, () => game.Pause(false));
            var a = Row(c, "RESTART", false, 58, 38, () => { game.Pause(false); game.StartRun(free); }, 16, 160);
            Row(c, "MENU", false, 58, 38, () => { game.Pause(false); game.ToMenu(); }, 160, 16);
            Row(c, "RESET CAR", false, 14, 38, () => { game.Pause(false); game.ResetCar(); });
            pause.gameObject.SetActive(false);
        }
        void BuildEnd()
        {
            end = Modal("End", 320, 440, out var c);
            endHead = T(c, "RUN COMPLETE", 9, Ink60, TextAnchor.UpperLeft, UIKit.MonoBold); TopStrip(endHead.rectTransform, 20, 12, 20, 20);
            endScore = T(c, "", 34, Ink, TextAnchor.UpperLeft, UIKit.Wide); TopStrip(endScore.rectTransform, 38, 42, 18, 18);
            endBest = T(c, "", 9, Ink, TextAnchor.UpperLeft, UIKit.MonoBold); TopStrip(endBest.rectTransform, 86, 14, 20, 20);
            var rule = R("Rule", c); TopStrip(rule, 110, 1, 20, 20); rule.gameObject.AddComponent<Image>().color = Ink10;
            endStats = T(c, "", 9, Ink, TextAnchor.UpperLeft); endStats.lineSpacing = 1.3f; TopStrip(endStats.rectTransform, 122, 70, 20, 20);
            var rule2 = R("Rule", c); TopStrip(rule2, 200, 1, 20, 20); rule2.gameObject.AddComponent<Image>().color = Ink10;
            endGoals = T(c, "", 9, Ink, TextAnchor.UpperLeft); endGoals.lineSpacing = 1.25f; TopStrip(endGoals.rectTransform, 212, 140, 20, 20);
            Row(c, "AGAIN", true, 14, 48, () => game.StartRun(false), 16, 128);
            Row(c, "MENU", false, 14, 48, () => game.ToMenu(), 200, 16);
            end.gameObject.SetActive(false);
        }
        void BuildLoading()
        {
            loading = R("Loading", transform.GetChild(0)); loading.gameObject.AddComponent<Image>().color = new Color(.949f, .945f, .929f, 1);
            UIKit.Matrix(loading, "VOID STUNTS", 20, Ink, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 26));
            loadingT = T(loading, "", 9, Ink60, TextAnchor.MiddleCenter, UIKit.MonoBold); var lr = loadingT.rectTransform; lr.anchorMin = lr.anchorMax = new Vector2(.5f, .5f); lr.sizeDelta = new Vector2(400, 16); lr.anchoredPosition = new Vector2(0, -12);
            loading.gameObject.SetActive(false);
        }
        public void Loading(bool on, string text = "") { loading.gameObject.SetActive(on); loadingT.text = text; loading.SetAsLastSibling(); }

        string GoalList(Scoring s)
        {
            var sb = new System.Text.StringBuilder(); var L = game.Levels[Settings.level];
            foreach (var g in L.Goals) sb.Append(s != null && s.goals.Contains(g.id) ? "[×] " : "[ ] ").Append(g.text).Append('\n');
            return sb.ToString();
        }
        public void ShowPause(bool on, Scoring s) { pause.gameObject.SetActive(on); if (on) { pauseGoals.text = GoalList(s); pause.SetAsLastSibling(); } }
        public void ShowEnd(Scoring s, int best, bool record)
        {
            end.gameObject.SetActive(true); end.SetAsLastSibling(); hud.gameObject.SetActive(false); endHead.text = "RUN COMPLETE";
            endScore.text = s.score.ToString("N0"); endBest.text = record ? "NEW BEST" : "BEST  " + best.ToString("N0"); endBest.color = record ? Red : Ink;
            endStats.text = $"BEST LANDING    {s.statBestLand:N0}\nLONGEST AIR     {s.statLongAir:0.0} S\nROTATIONS       {s.statFlips}\nRINGS           {s.statRings}";
            endGoals.text = GoalList(s);
        }
        public void ShowRaceEnd(TimeTrial r, Scoring s)
        {
            end.gameObject.SetActive(true); end.SetAsLastSibling(); hud.gameObject.SetActive(false);
            bool rec = r.NewRaceBest; endHead.text = "RACE COMPLETE · 3 LAPS";
            endScore.text = TimeTrial.Fmt(r.total); endBest.text = rec ? "NEW RECORD" : "RECORD  " + TimeTrial.Fmt(r.bestRace); endBest.color = rec ? Red : Ink;
            var sb = new System.Text.StringBuilder(); float bestOfRun = float.MaxValue; foreach (var l in r.laps) bestOfRun = Mathf.Min(bestOfRun, l);
            for (int i = 0; i < r.laps.Count; i++) sb.Append("LAP ").Append(i + 1).Append("           ").Append(TimeTrial.Fmt(r.laps[i])).Append(Mathf.Approximately(r.laps[i], bestOfRun) ? "  ·  FASTEST" : "").Append('\n');
            sb.Append("BEST LAP EVER   ").Append(TimeTrial.Fmt(r.bestLap));
            endStats.text = sb.ToString(); endGoals.text = GoalList(s);
        }
        // ================================================================ courier panels
        public void ShowCourier(int kind)
        {
            if (courierPanel) Destroy(courierPanel.gameObject); courierPanel = null; if (kind < 0) { courierMsg = ""; return; }
            var cr = game.courier; if (cr == null) return;
            float w = portrait ? 340 : 440, h = kind == 0 ? 400 : 420;
            courierPanel = Modal("Courier", w, h, out var c);
            var head = T(c, kind == 0 ? "JOBS" : "THE VINE YARD", 16, Ink, TextAnchor.UpperLeft, UIKit.Wide); TopStrip(head.rectTransform, 18, 22, 20, 90);
            var sub = T(c, "TIER " + cr.Tier + " · REP " + cr.rep + (cr.Tier < 5 ? "/" + cr.NextTierAt : "") + " · ₵ " + cr.credits.ToString("N0") + " · " + cr.delivered + " DELIVERED", 8, Ink60, TextAnchor.UpperLeft, UIKit.MonoBold); TopStrip(sub.rectTransform, 46, 12, 20, 20);
            var close = Btn(c, "CLOSE", Ink, White, 10, game.CloseCourier); Corner((RectTransform)close.transform, new Vector2(1, 1), new Vector2(-14, -14), new Vector2(76, 32));
            float y = 70;
            void Block(string a, string b, string d, string btn, bool primary, System.Action act, float bh = 70)
            {
                var r = R("Row", c); TopStrip(r, y, bh - 6, 14, 14); Fill(r, Field);
                var t1 = T(r, a, 11, Ink, TextAnchor.UpperLeft, UIKit.Wide); TopStrip(t1.rectTransform, 8, 14, 12, 92);
                var t2 = T(r, b, 8, Ink, TextAnchor.UpperLeft, UIKit.MonoBold); t2.horizontalOverflow = HorizontalWrapMode.Wrap; TopStrip(t2.rectTransform, 26, 12, 12, 92);
                var t3 = T(r, d, 8, Ink60, TextAnchor.UpperLeft); t3.horizontalOverflow = HorizontalWrapMode.Wrap; TopStrip(t3.rectTransform, 40, 24, 12, 92);
                if (btn != null) { var bb = Btn(r, btn, primary ? Ink : PaperC, primary ? White : Ink, 9, act, UIKit.MonoBold); Corner((RectTransform)bb.transform, new Vector2(1, .5f), new Vector2(-10, 0), new Vector2(76, 34)); }
                y += bh;
            }
            if (kind == 0)
            {
                if (cr.job != null)
                {
                    var j = cr.job;
                    Block(j.client.name, j.cargo.name + " · " + j.cargo.quirk, (cr.carrying ? "DELIVER TO " : "PICK UP AT ") + cr.Target.name + (j.needs.Length > 0 ? " · " + j.needs : ""), "DROP JOB", false, () => { cr.Abandon(); ShowCourier(0); });
                    var note = T(c, "ONE JOB AT A TIME. DROPPING IT COSTS 1 REP.", 8, Ink60, TextAnchor.UpperLeft); TopStrip(note.rectTransform, y + 4, 12, 20, 20);
                }
                else
                {
                    foreach (var j in cr.board)
                    {
                        var jj = j; string from = game.ctxSpots[j.from].name, to = game.ctxSpots[j.to].name;
                        Block(j.client.name + "  ₵ " + j.pay.ToString("N0"), j.cargo.name + " · " + j.cargo.quirk,
                            from + " → " + to + " · " + (j.dist / 1000f).ToString("0.0") + " KM · " + Mathf.RoundToInt(j.limit) + " S" + (j.needs.Length > 0 ? " · " + j.needs : ""), "TAKE", true, () => { cr.Accept(jj); game.CloseCourier(); }, 78);
                    }
                    Row(c, cr.credits >= 20 ? "NEW JOBS · ₵ 20" : "NEW JOBS · NOT ENOUGH ₵", false, 14, 38, () => { if (cr.credits >= 20) { cr.credits -= 20; cr.Refresh(); ShowCourier(0); } });
                }
            }
            else
            {
                foreach (var u in CourierMode.UPGRADES)
                {
                    var uu = u; int lv = cr.Level(u.id); bool max = lv >= u.cost.Length;
                    Block(u.name + (u.cost.Length > 1 ? "  " + lv + "/" + u.cost.Length : lv > 0 ? "  OWNED" : ""), u.what, max ? "FULLY UPGRADED" : "NEXT · ₵ " + u.cost[lv].ToString("N0"),
                        max ? null : "BUY", cr.credits >= (max ? 0 : u.cost[lv]), () => { courierMsg = cr.Buy(uu.id) ?? "INSTALLED · " + uu.name; ShowCourier(1); }, 54);
                }
                if (courierMsg.Length > 0) { var m = T(c, courierMsg, 9, Ink, TextAnchor.UpperLeft, UIKit.MonoBold); TopStrip(m.rectTransform, y + 2, 14, 20, 20); }
            }
            courierPanel.SetAsLastSibling();
        }

        public void ShowMenu()
        {
            hud.gameObject.SetActive(false); end.gameObject.SetActive(false); pause.gameObject.SetActive(false);
            if (sheet) { Destroy(sheet.gameObject); sheet = null; sheetKind = -1; }
            BuildMenu(); menu.gameObject.SetActive(true);
        }
        public void ShowHud(bool timed, bool race = false, bool courier = false)
        {
            courierHud = courier; jobBtn.gameObject.SetActive(courier); shopBtn.gameObject.SetActive(false); jobT.text = ""; jobT.gameObject.SetActive(courier);
            if (courier) timed = true;
            raceHud = race; deltaT.text = ""; var tb = (RectTransform)timer.transform.parent; tb.sizeDelta = new Vector2(race ? 92 : 72, 26);
            menu.gameObject.SetActive(false); if (sheet) { Destroy(sheet.gameObject); sheet = null; sheetKind = -1; } game.cam.sheetOpen = false;
            end.gameObject.SetActive(false); hud.gameObject.SetActive(true); timer.transform.parent.gameObject.SetActive(timed);
            bank.gameObject.SetActive(false); toastBox.gameObject.SetActive(false); coachBox.gameObject.SetActive(false); countBox.gameObject.SetActive(false);
        }

        // ================================================================ per frame
        void Update()
        {
            if (!built) return;
            bool p = Screen.height >= Screen.width;
            if (p != portrait) { portrait = p; PlaceBank(); if (menu.gameObject.activeSelf) BuildMenu(); if (sheet) BuildSheet(); }
            float dt = Time.unscaledDeltaTime;
            if (bankT > 0) { bankT -= dt; bankG.alpha = Mathf.Clamp01(bankT / .35f); float s = 1 + Mathf.Max(0, bankT - 1.95f) * .5f; bank.localScale = Vector3.one * s; if (bankT <= 0) bank.gameObject.SetActive(false); }
            if (toastT > 0) { toastT -= dt; toastG.alpha = Mathf.Clamp01(toastT / .35f); if (toastT <= 0) toastBox.gameObject.SetActive(false); }
            if (countT0 >= 0)
            {
                // each number pops in and settles; "GO" holds briefly then fades away
                float a = Time.unscaledTime - countT0; float life = countS == "GO" ? .9f : 1f;
                countBox.localScale = Vector3.one * (1 + .22f * Mathf.Exp(-a * 9));
                countG.alpha = countS == "GO" ? Mathf.Clamp01((life - a) / .35f) : 1;
                if (a > life) { countBox.gameObject.SetActive(false); countT0 = -1; }
            }
            if (!hud.gameObject.activeSelf || game.score == null) { foreach (var d in thumbDots) d.enabled = false; return; }
            var sc = game.score; var rc = game.race;
            var cr = game.courier;
            if (courierHud && cr != null)
            {
                score.text = "₵ " + cr.credits.ToString("N0"); mult.transform.parent.gameObject.SetActive(false);
                if (cr.job != null) { float left = cr.job.limit - cr.timer; int tt = Mathf.CeilToInt(Mathf.Abs(left)); timer.text = (left < 0 ? "−" : "") + (tt / 60) + ":" + (tt % 60).ToString("00"); timer.color = left < 0 ? Red : left < 10 ? Volt : White; }
                else { timer.text = "TIER " + cr.Tier; timer.color = White; }
                jobT.text = cr.job == null ? "TAP JOBS FOR WORK" : cr.status + "\n" + (cr.carrying ? cr.job.cargo.name + " · " + Mathf.RoundToInt(cr.condition * 100) + "%" + (cr.tips > 1 ? " · TIPS ₵" + Mathf.RoundToInt(cr.tips) : "") : cr.job.client.name + " · " + cr.job.cargo.name);
                shopBtn.gameObject.SetActive(cr.InGarage && courierPanel == null);
                jobBtn.GetComponentInChildren<Text>().text = cr.job == null ? "JOBS" : "JOB";
            }
            else if (raceHud && rc != null)
            {
                // race: the clock is the score; the capsule counts laps; the last split's delta hangs under it
                score.text = TimeTrial.Fmt(rc.total); mult.transform.parent.gameObject.SetActive(false);
                timer.text = "LAP " + rc.lap + "/3"; timer.color = White;
                deltaT.text = rc.deltaShow > 0 && !float.IsNaN(rc.delta) ? TimeTrial.Delta(rc.delta) : rc.bestLap > 0 ? "BEST " + TimeTrial.Fmt(rc.bestLap) : "";
                deltaT.color = rc.deltaShow > 0 && !float.IsNaN(rc.delta) ? (rc.delta <= 0 ? Volt : Red) : White70;
            }
            else
            {
                score.text = sc.score.ToString("N0");
                mult.transform.parent.gameObject.SetActive(sc.mult > 1); if (sc.mult > 1) mult.text = "×" + sc.mult;
                int tt = Mathf.CeilToInt(Mathf.Max(0, sc.time)); timer.text = (tt / 60) + ":" + (tt % 60).ToString("00"); timer.color = sc.time < 10 && !free ? Red : White;
            }
            fuelFill.anchorMin = Vector2.zero; fuelFill.anchorMax = new Vector2(Mathf.Clamp01(game.car.fuel), 1); fuelFill.offsetMin = fuelFill.offsetMax = Vector2.zero;
            fuelFill.GetComponent<Image>().color = game.car.boosting ? White : Volt;
            speed.text = Mathf.RoundToInt(game.car.rb.linearVelocity.magnitude * 3.6f) + " KM/H";
            int i = 0;
            foreach (var t in game.input.thumbs.Values) { if (i > 2) break; Thumb(thumbDots[i], t.p0); Thumb(thumbDots[i + 1], t.p); i += 2; }
            for (; i < 4; i++) thumbDots[i].enabled = false;
        }
        void Thumb(Image d, Vector2 pt)
        {
            // touch points arrive in input points; convert to pixels, then to this canvas (origin = safe-area corner)
            var px = pt / TouchInput.PointsPerPixel; var o = Screen.safeArea.min;
            d.enabled = true; d.rectTransform.anchoredPosition = (px - o) / UIScale.Factor;
        }
    }
}
