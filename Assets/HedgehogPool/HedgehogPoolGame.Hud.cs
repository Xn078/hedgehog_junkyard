using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    public partial class HedgehogPoolGame
    {
        // ------------------------------------------------------------------ HUD 

        // ------------------------------------------------------------------ paper cut-out UI (Resources/UI)
        // Letters cut from photos, torn paper strips, copper buttons: all the HUD matches the photomontage look. 
        bool uiTried, uiReady;
        readonly Dictionary<string, Texture2D> uiTex=new Dictionary<string, Texture2D>();
        static readonly Dictionary<char, string> GlyphNames = new Dictionary<char, string>
        {
            { '!', "bang" }, { '?', "question" }, { ':', "colon" }, { '/', "slash" }, { '%', "percent" }, { '+', "plus" },
            { 'x', "lower_x" }, { '.', "dot" }, { ',', "comma" }, { '\'', "apos" }, { '-', "dash" },
        };

        Texture2D UiTex(string name)
        {
            if (uiTex.TryGetValue(name, out var t)) return t;
            t = Resources.Load<Texture2D>("UI/" + name);
            uiTex[name] = t;
            return t;
        }

        Texture2D Glyph(char c, string ink)
        {
            string n;
            if(c == 'x') n = "lower_x";                       // the little "x" in "x3"
            else if (GlyphNames.TryGetValue(c, out var g)) n = g;
            else { c = char.ToUpperInvariant(c); if (!((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return null; n = c.ToString(); }
            return UiTex("letters/" + n + "_" + ink);
        }

        // How wide a line of cut-out letters is at height h.
        float PaperTextWidth(string text, float h)
        {
            float w = 0, gap = -2f * h / 64f;
            foreach(char c in text)
            {
                if(c == ' ') { w += h * 0.4f; continue; }
                var t = Glyph(c, "steel");
                if (t == null) continue;
                w += t.width * h / t.height + gap;
            }
            return Mathf.Max(0, w);
        } 

        // draws cut-out letters starting at x (left edge), one ink for the whole line, each letter tilted a tiny bit
        void PaperText(string text, float x, float y, float h, string ink)
        {
            float gap=-2f*h / 64f;
            int i = 0;
            foreach (char c in text)
            {
                i++;
                if (c == ' ') { x += h * 0.4f; continue; }
                var t = Glyph(c, ink);
                if(t == null) continue;
                float w = t.width * h / t.height;
                var r = new Rect(x, y, w, h);
                float tilt = ((c * 31 + i * 17) % 7 - 3) * 0.8f;   // same tilt every frame, so it doesn't wobble
                var keep = GUI.matrix;
                GUIUtility.RotateAroundPivot(tilt, r.center);
                GUI.DrawTexture(r, t);
                GUI.matrix = keep;
                x += w + gap;
            }
        }

        void PaperStrip(Rect r)
        {
            var l=UiTex("strip_left"); var m=UiTex("strip_mid"); var rt=UiTex("strip_right");
            if (l == null || m == null || rt == null) return;
            float cw=r.height * l.width / l.height;
            GUI.DrawTexture(new Rect(r.x, r.y, cw, r.height), l);
            GUI.DrawTexture(new Rect(r.x + cw, r.y, Mathf.Max(0, r.width - 2 * cw), r.height), m, ScaleMode.StretchToFill);
            GUI.DrawTexture(new Rect(r.xMax - cw, r.y, cw, r.height), rt);
        }

        // a label: letters on a strip. align: 0 left, 0.5 centre, 1 right (of x). Returns the strip's rect
        Rect PaperLabel(string text, float x, float y, float h, string ink, float align = 0.5f)
        {
            float tw = PaperTextWidth(text, h);
            float pad = h * 0.45f;
            var r = new Rect(x - (tw + 2 * pad) * align, y, tw + 2 * pad, h * 1.4f);
            PaperStrip(r);
            PaperText(text, r.x + pad, y + h*0.2f, h, ink);
            return r;
        }

        Rect PaperWord(string name, float x, float y, float h, float align = 0.5f)
        {
            var t = UiTex("words/" + name);
            if (t == null) return new Rect(x, y,0, h);
            float w = t.width * h / t.height;
            var r = new Rect(x - w * align, y, w, h);
            GUI.DrawTexture(r, t);
            return r;
        }

        bool PaperButton(Rect r, string word)
        {
            bool over = r.Contains(Event.current.mousePosition);
            bool down = over && Input_MouseHeld();
            var t=UiTex(down ? "button_down" : over ? "button_hover" : "button_normal");
            if (t != null) GUI.DrawTexture(r, t);
            float wh = r.height * 0.5f;
            PaperWord(word, r.center.x, r.center.y - wh * 0.5f + (down ? 2f : 0f), wh);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        } 

        static bool Input_MouseHeld() { var m = UnityEngine.InputSystem.Mouse.current; return m != null && m.leftButton.isPressed; }

        void OnGUI()
        {
            if (!uiTried) { uiTried = true; uiReady = UiTex("letters/A_steel") != null && UiTex("strip_mid") != null && UiTex("panel_big") != null; }
            if (InCutscene) { DrawCutscene(); return; }
            if (InTalk) { DrawTalk(); return; }   // no HUD while someone is talking
            if (uiReady) OnGUIPaper(); else OnGUIPlain();
        }

        void OnGUIPaper()
        {
            float s = Screen.height / 1080f;
            float top=18 * s;
            GUI.color = Color.white;

            //level, top left
            PaperLabel("LEVEL " + level + " / " + LastLevel, 26 * s, top, 40 * s, "steel", 0f);

            // Shots: word + a row of curled hedgehogs.
            float icon = 52 * s, gap = 6 * s;
            float w = shotsMax*(icon + gap) - gap;
            float cx=Screen.width * 0.5f;
            PaperWord("shots", cx, top - 4 * s, 44 * s);
            var shotTex = UiTex("icon_shot");
            for (int i = 0; i < shotsMax; i++)
            {
                GUI.color = i < shotsLeft ? Color.white : new Color(1, 1, 1, 0.25f);
                if (shotTex != null) GUI.DrawTexture(new Rect(cx - w * 0.5f + i * (icon + gap), top + 44 * s, icon, icon), shotTex, ScaleMode.ScaleToFit);
            }
            GUI.color = Color.white;

            int left = WolvesLeft;
            float wi = 60 * s;
            float ww = wolvesTotal*(wi + gap) - gap;
            float rx = Screen.width - 26 * s;
            PaperWord(humansTotal > 0 ? "left_to_smash" : "wolves_left", rx, top - 4 * s, 44 * s, 1f);
            var wolfIcon = UiTex("icon_wolf"); var fixerIcon = UiTex("icon_fixer");
            for (int i = 0; i < wolves.Count && i < wolvesTotal; i++)
            {
                var e = wolves[i];
                GUI.color = e.alive ? Color.white : new Color(1, 1, 1, 0.22f);
                var t = e.human ? fixerIcon : wolfIcon;
                if (t != null) GUI.DrawTexture(new Rect(rx - ww + i * (wi + gap), top + 44 * s, wi, wi * 0.6f), t, ScaleMode.ScaleToFit);
            }
            GUI.color=Color.white;

            //bottom: power meter while pulling, otherwise a short hint
            float by = Screen.height - 74 * s; 
            if(state == State.Aim && dragging)
            {
                float p = Mathf.Clamp01(pull.magnitude / maxPull);
                var frame = UiTex("power_frame"); var fill = UiTex("power_fill");
                float fh = 52 * s, fw = frame != null ? frame.width * fh / frame.height : 300 * s;
                float fx = cx - fw * 0.5f + 90 * s;
                PaperWord("power", fx - 14*s, by, 50*s, 1f);
                if (frame != null) GUI.DrawTexture(new Rect(fx, by, fw, fh), frame);
                if (fill != null && p > 0f)
                {
                    // crop the fill picture to show how hard you're pulling
                    float inX = fw * (24f / 440f), inY = fh * (20f / 76f), inW = fw * (392f / 440f), inH = fh * (36f / 76f);
                    GUI.DrawTextureWithTexCoords(new Rect(fx + inX, by + inY, inW*p, inH), fill, new UnityEngine.Rect(0, 0, p, 1));
                }
                if(p > 0.06f) PaperWord("let_go_to_hit", fx + fw + 14 * s, by + 4 * s, 42 * s, 0f);
            }
            else if (state == State.Aim && WolvesLeft == 0) PaperWord("now_roll_home", cx, by, 50 * s);
            else if (state == State.Aim) PaperWord("pull_back_to_aim", cx, by, 50*s);

            if (screenFlash > 0f)
            {
                GUI.color = new Color(1f, 0.95f, 0.9f, screenFlash * 0.45f);
                GUI.DrawTexture(new Rect(0,0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            foreach (var pp in popups)
            {
                float k=1f + 0.7f*(1f - Mathf.Clamp01(pp.t / 0.15f));
                Vector3 sp = cam.WorldToScreenPoint(pp.pos);
                float a = 1f - Mathf.Clamp01((pp.t - 0.5f) / 0.4f);
                GUI.color = new Color(1,1,1, a);
                float ph=46 * s * k, py=Screen.height - sp.y - ph * 0.5f;
                if(pp.text == "BOING!") PaperWord("boing", sp.x, py, ph);
                else if (pp.text == "FIXED!") PaperWord("fixed", sp.x, py, ph);
                else if (pp.text.StartsWith("BOING x")) 
                {
                    var r = PaperWord("boing", sp.x - 30 * s * k, py, ph);
                    PaperLabel(pp.text.Substring(6), r.xMax + 4*s, py + ph*0.1f, ph*0.6f, "red", 0f);
                }
                else PaperLabel(pp.text.ToUpperInvariant(), sp.x, py, ph * 0.6f, "red");
            }
            GUI.color = Color.white;

            // Toasts (level start, splats).
            if (toastT > 0 && state != State.Won && state != State.Lost)
            {
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01(toastT * 2f));
                if (toast.StartsWith("All wolves down")) PaperWord("all_wolves_down", cx, 120 * s, 56 * s);
                else PaperLabel(toast.ToUpperInvariant(), cx,120 * s,36 * s, "denim");
                GUI.color = Color.white;
            }

            // End-of-level panel.
            if(state == State.Won || state == State.Lost) 
            {
                var panel = UiTex("panel_big");
                float pw = 790 * s, ph = 490 * s;
                var pr = new Rect((Screen.width - pw) / 2, (Screen.height - ph) / 2, pw, ph);
                GUI.DrawTexture(pr, panel); 
                bool won=state == State.Won;
                PaperWord(GameDone ? "you_beat_all_10_levels" : won ? "home_safe" : "out_of_shots", pr.center.x, pr.y + 60*s, 64*s);
                string msg = GameDone ? "ALL " + LastLevel + " LEVELS DONE!"
                           : won ? "LEVEL " + level + " DONE WITH " + shotsLeft + (shotsLeft == 1 ? " SHOT" : " SHOTS") + " TO SPARE" 
                           : left == 0 ? "YOU DIDN'T MAKE IT BACK TO THE CHARGER"
                                       : left + (left == 1 ? " WOLF IS" : " WOLVES ARE") + " STILL OUT THERE";
                float mh = 30*s;
                float mw = PaperTextWidth(msg, mh);
                if(mw > pw - 80 * s) { mh *= (pw - 80 * s) / mw; mw=PaperTextWidth(msg, mh); }
                PaperText(msg, pr.center.x - mw*0.5f, pr.y + 140*s, mh, "denim");

                if (won)
                {
                    int stars = Stars;
                    float st=96 * s, sg=18 * s, sx=pr.center.x - (3 * st + 2 * sg) / 2;
                    for (int i=0; i < 3; i++)
                    {
                        var t = UiTex(i < stars ? "star_full" : "star_empty");
                        if (t != null) GUI.DrawTexture(new Rect(sx + i * (st + sg), pr.y + 190 * s, st, st), t);
                    }
                    string bl = lastShotBounces + (lastShotBounces == 1 ? " BOUNCE" : " BOUNCES") + " ON THE WAY HOME";
                    float bh = 22*s, bw = PaperTextWidth(bl, bh);
                    PaperText(bl, pr.center.x - bw * 0.5f, pr.y + 296 * s, bh, "red");
                }
                var br = new Rect(pr.center.x - 180 * s, pr.yMax - 150 * s, 360 * s, 124 * s);
                if (PaperButton(br, GameDone ? "play_again" : won ? "next_level" : "try_again"))
                {
                    PlaySfx("click");
                    if(won) NextAfterWin(); else StartLevel(level);
                }
            }
        }

        void OnGUIPlain()
        {
            float s = Screen.height / 1080f;
            if (hud == null)
            {
                hud = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                big = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                btn=new GUIStyle(GUI.skin.button) { fontStyle=FontStyle.Bold };
                panelTex = new Texture2D(1, 1); panelTex.SetPixel(0, 0, new Color(0.12f, 0.07f, 0.04f, 0.9f)); panelTex.Apply();
            }
            hud.fontSize = Mathf.RoundToInt(40 * s);
            small.fontSize = Mathf.RoundToInt(22 * s);
            big.fontSize = Mathf.RoundToInt(64 * s);
            btn.fontSize = Mathf.RoundToInt(30 * s);

            float top = 18*s;
            ShadowLabel(new Rect(30 * s, top + 14 * s, 400 * s, 60 * s), "Level " + level + " / " + LastLevel, hud, TextAnchor.MiddleLeft);

            float icon = 50 * s, gap = 6 * s;
            float w = shotsMax*(icon + gap) - gap;
            float x0=Screen.width * 0.5f - w * 0.5f;
            ShadowLabel(new Rect(x0 - 100 * s, top - 4 * s, w + 200 * s, 28 * s), "SHOTS  " + shotsLeft + " / " + shotsMax, small, TextAnchor.MiddleCenter);
            for(int i = 0; i < shotsMax; i++)
            {
                GUI.color = i < shotsLeft ? Color.white : new Color(1, 1, 1, 0.22f);
                GUI.DrawTexture(new Rect(x0 + i * (icon + gap), top + 24 * s, icon, icon), hogCurl.texture);
            }

            int left = WolvesLeft;
            float wi=54 * s;
            float ww = wolvesTotal * (wi + gap) - gap;
            float wx0=Screen.width - 30*s - ww;
            GUI.color = Color.white;
            ShadowLabel(new Rect(wx0 - 200*s, top - 4*s, ww + 200*s, 28*s), (humansTotal > 0 ? "LEFT TO SMASH  " : "WOLVES LEFT  ") + left, small, TextAnchor.MiddleRight);
            for(int i = 0; i < wolves.Count && i < wolvesTotal; i++)
            {
                var e = wolves[i];
                GUI.color = e.alive ? Color.white : new Color(1,0.3f,0.3f,0.3f);
                var ir=new Rect(wx0 + i * (wi + gap), top + 22 * s, wi, wi);
                if (e.human) 
                {
                    //stack the robot human layers (they share one canvas)
                    foreach (var slot in HumanLayers)
                    {
                        var sp=KitSprite("HumanKit", slot, "robot", HumanPivots.TryGetValue(slot, out var pv) ? pv : HumanRootPivot);
                        if (sp != null) GUI.DrawTexture(ir, sp.texture, ScaleMode.ScaleToFit);
                    }
                }
                else GUI.DrawTexture(ir, wolfIdle != null ? wolfIdle[0].texture : wolfStand.texture, ScaleMode.ScaleToFit);
            }
            GUI.color=Color.white;

            string hint = "";
            if (state == State.Aim && dragging)
            {
                int pct=Mathf.RoundToInt(pull.magnitude / maxPull*100f);
                hint = pct > 6 ? "Power " + pct + "%   Let go to hit. Move back to where you clicked to cancel." : "Pull back to load the stick";
            }
            else if (state == State.Aim && WolvesLeft == 0) hint = "All wolves down. Stop inside the home circle to win.";
            else if (state == State.Aim && humansTotal > 0) hint = "Smash every wolf and fixer, then finish back in the home circle. Fixers put smashed wolves back together!   R = restart";
            else if(state == State.Aim) hint = "Smash every wolf, then finish back in the home circle. Click and drag back, let go to hit.   R = restart";
            ShadowLabel(new Rect(0, Screen.height - 64 * s, Screen.width, 50 * s), hint, small, TextAnchor.MiddleCenter);

            // floating "BOING" popups at each bounce
            if(screenFlash > 0f)
            {
                GUI.color = new Color(1f, 0.95f, 0.9f, screenFlash * 0.45f);
                GUI.DrawTexture(new Rect(0,0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            var popStyle = new GUIStyle(hud) { fontSize = Mathf.RoundToInt(34 * s) };
            foreach(var pp in popups)
            {
                popStyle.fontSize=Mathf.RoundToInt(34 * s * (1f + 0.7f * (1f - Mathf.Clamp01(pp.t / 0.15f)))); 
                Vector3 sp=cam.WorldToScreenPoint(pp.pos);
                float a = 1f - Mathf.Clamp01((pp.t - 0.5f) / 0.4f);
                GUI.color = new Color(pp.color.r, pp.color.g, pp.color.b, a);
                var keep = popStyle.normal.textColor;
                popStyle.alignment = TextAnchor.MiddleCenter;
                popStyle.normal.textColor = new Color(0, 0, 0, 0.6f);
                var r = new Rect(sp.x - 200 * s, Screen.height - sp.y - 25 * s, 400 * s, 50 * s); 
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), pp.text, popStyle);
                popStyle.normal.textColor = Color.white;
                GUI.Label(r, pp.text, popStyle);
                popStyle.normal.textColor = keep;
            }
            GUI.color = Color.white;

            if (toastT > 0 && state != State.Won && state != State.Lost)
            {
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01(toastT * 2f));
                ShadowLabel(new Rect(0, 110 * s, Screen.width, 70 * s), toast, hud, TextAnchor.MiddleCenter);
                GUI.color = Color.white;
            }

            if(state == State.Won || state == State.Lost)
            {
                float pw = 760*s, ph = 420*s;
                var pr = new Rect((Screen.width - pw) / 2, (Screen.height - ph) / 2, pw, ph);
                GUI.DrawTexture(pr, panelTex);
                bool won = state == State.Won;
                big.normal.textColor = won ? new Color(1f,0.86f,0.35f) : new Color(1f,0.45f,0.4f);
                GUI.Label(new Rect(pr.x, pr.y + 30 * s, pw,90 * s), GameDone ? "You beat all " + LastLevel + " levels!" : won ? "Every wolf splattered!" : "Out of shots", big);
                var sub = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(28 * s) };
                sub.normal.textColor = new Color(0.96f,0.9f,0.8f);
                string msg = GameDone ? "Home safe! All " + LastLevel + " levels done."
                           : won ? "Home safe! Cleared level " + level + " of " + LastLevel + " with " + shotsLeft + (shotsLeft == 1 ? " shot" : " shots") + " to spare."
                           : left == 0 ? "The wolves are gone, but you didn't make it back home."
                                       : left + (left == 1 ? " wolf is" : " wolves are") + " still out on the plain.";
                GUI.Label(new Rect(pr.x, pr.y + 125 * s, pw, 50 * s), msg, sub);

                if (won)
                {
                    int stars = Stars;
                    float st = 70 * s, sg = 16 * s, sx = pr.x + pw / 2 - (3 * st + 2 * sg) / 2;
                    for (int i = 0; i < 3; i++)
                    {
                        GUI.color=i < stars ? new Color(1f,0.85f,0.25f) : new Color(1,1,1,0.15f);
                        GUI.DrawTexture(new Rect(sx + i*(st + sg), pr.y + 180*s, st, st), starSpr.texture);
                    }
                    GUI.color = Color.white;
                    string why = lastShotBounces + (lastShotBounces == 1 ? " bounce" : " bounces") + " on the way home." + (stars < 3 ? " Bounce 2 times on your last shot for 3 stars!" : "");
                    var tip = new GUIStyle(sub) { fontSize = Mathf.RoundToInt(22*s) };
                    GUI.Label(new Rect(pr.x, pr.y + 255 * s, pw,40 * s), why, tip);
                }

                var br = new Rect(pr.x + pw / 2 - 170 * s, pr.y + 310 * s,340 * s,80 * s);
                if(GUI.Button(br, GameDone ? "Play again" : won ? "Next level" : "Try again", btn))
                {
                    PlaySfx("click");
                    if (won) NextAfterWin(); else StartLevel(level);
                }
            } 
        }

        static void ShadowLabel(Rect r, string text, GUIStyle st, TextAnchor anchor)
        {
            if (string.IsNullOrEmpty(text)) return;
            st.alignment = anchor;
            var keep = GUI.color;
            st.normal.textColor = new Color(0, 0, 0, 0.65f * keep.a);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);
            st.normal.textColor = new Color(1f, 0.97f, 0.9f, keep.a);
            GUI.Label(r, text, st);
        }
    }
}
