using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    public partial class HedgehogPoolGame
    {
        // ------------------------------------------------------------------ in-level talk scenes
        class TalkLine
        {
            public string who, text;              // text null = no box (just camera / action)
            public System.Func<Vector2> focus;    // where the camera looks
            public float size = 3.2f;             // how close (camera half-height)
            public float auto;                    // > 0: goes on by itself after this long
            public System.Action onStart;
        }
        List<TalkLine> talk; int talkI; float talkT;
        bool InTalk => talk != null;
        Animal foreman; float foremanLift, foremanLiftV; bool foremanLeaving;
        SpriteRenderer talkRing; Vector2 talkRingPos;
        float camBlend; Vector2 camFocus; float camFocusSize = 3f;
        const float ForemanScale = 1.3f;

        void StartTalk(List<TalkLine> lines)
        {
            talk = lines; talkI = 0; talkT = 0; dragging = false;
            talk[0].onStart?.Invoke();
        }

        void SpawnForeman()
        { 
            // the same robot parts as a level-1 fixer, just bigger: built all-robot whatever the level 
            int keepParts = levelRealParts; float keepReal = levelReal;
            levelRealParts = 0; levelReal = 0f;
            Vector2 at = hog.pos + new Vector2(2.2f, 0.2f);
            if (arena && !MaskFree(at,0.4f)) at = hog.pos + new Vector2(-2.2f,0.2f);
            foreman = MakeAnimal(false, at, true);
            foreman.t.name = "Foreman";
            levelRealParts = keepParts; levelReal = keepReal;
            foremanLift = 9f; foremanLiftV = 0f; foremanLeaving = false;   // dropped in from above
        }

        void UpdateTalk(float dt)
        {
            talkT += dt;
            var line = talk[talkI];
            if (foreman != null)
            {
                if(foremanLeaving) { foremanLiftV += 30f*dt; foremanLift += foremanLiftV*dt; }
                else if (foremanLift > 0f)
                {
                    foremanLiftV -= 40f*dt; foremanLift += foremanLiftV*dt;
                    if(foremanLift <= 0f) { foremanLift = 0f; foremanLiftV = 0f; shake = Mathf.Max(shake, 0.35f); Dust(foreman.pos, 12, Vector2.zero); PlaySfx("bounce", 1f); foreman.punch = 1f; foreman.squash = 1f; }
                }
                if(line.who == "FOREMAN" && line.text != null && talkT < 0.3f) foreman.punch = Mathf.Max(foreman.punch, 0.5f);
                DrawAnimal(foreman, dt);
                foreman.t.localScale *= ForemanScale; 
                foreman.t.position += Vector3.up*foremanLift;
                if (foremanLeaving && foremanLift > 12f) { Destroy(foreman.t.gameObject); if (foreman.shadow != null) Destroy(foreman.shadow.gameObject); foreman = null; }
            }
            if (talkRing != null)
            {
                float k = 0.5f + 0.5f*Mathf.Sin(Time.time*6f);
                talkRing.transform.position = talkRingPos;
                talkRing.transform.localScale=new Vector3(0.9f + 0.15f * k, 0.9f + 0.15f * k, 1f);
                talkRing.color=new Color(1f,0.25f,0.2f,0.6f + 0.4f * k);
            }
            if (line.focus != null) { camFocus = line.focus(); camFocusSize = line.size; }
            camBlend = Mathf.MoveTowards(camBlend, 1f, dt * 2.5f);

            var m = UnityEngine.InputSystem.Mouse.current;
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            var kb = Keyboard.current;
            bool click = (m != null && m.leftButton.wasPressedThisFrame) || (ts != null && ts.primaryTouch.press.wasPressedThisFrame)
                      || (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame));
            if (talkT < 0.3f || line.text == null) click = false;
            if(click || (line.auto > 0f && talkT >= line.auto))
            {
                talkI++; talkT=0;
                if (talkI >= talk.Count) { EndTalk(); return; }
                talk[talkI].onStart?.Invoke();
            }
        } 

        void EndTalk()
        {
            talk = null;
            if(foreman != null) { foremanLeaving = true; foremanLiftV = 6f; }
            if (talkRing != null) { Destroy(talkRing.gameObject); talkRing = null; }
        }

        //after a talk: the camera slides back out, and the Foreman finishes jumping away
        void UpdateAfterTalk(float dt)
        {
            camBlend = Mathf.MoveTowards(camBlend, 0f, dt * 1.5f);
            if (foreman != null)
            {
                foremanLiftV += 30f * dt; foremanLift += foremanLiftV * dt;
                DrawAnimal(foreman, dt);
                foreman.t.localScale *= ForemanScale;
                foreman.t.position += Vector3.up*foremanLift;
                if (foremanLift > 12f) { Destroy(foreman.t.gameObject); if (foreman.shadow != null) Destroy(foreman.shadow.gameObject); foreman = null; }
            }
        }

        Vector2 Between(Vector2 a, Vector2 b) => (a + b) * 0.5f + Vector2.up * 0.8f;
        Vector2 ForemanSpot => foreman != null ? foreman.pos + Vector2.up * 1.4f : hog.pos;
        Animal FirstWolf
        {
            get
            {
                foreach (var w in wolves) if (w.alive && !w.human && w.kitRoot != null) return w;   // a kit wolf (it has the real parts)
                foreach (var w in wolves) if (w.alive && !w.human) return w;
                return null;
            }
        }

        List<TalkLine> Talk1() => new List<TalkLine>
        {
            new TalkLine { focus = () => Between(hog.pos, ForemanSpot), size = 3.6f, auto = 1.2f, onStart = SpawnForeman },
            new TalkLine { who = "FOREMAN", text = "CLEANER-BOT. LISTEN UP.", focus = () => Between(hog.pos, ForemanSpot), size = 3.0f },
            new TalkLine { who = "FOREMAN", text = "THIS JUNKYARD IS FULL OF BROKEN ROBOT TRASH.", focus = () => FirstWolf != null ? FirstWolf.pos + Vector2.up * 0.8f : hog.pos, size = 2.6f },
            new TalkLine { who = "FOREMAN", text = "DESTROY ALL OF IT. THEN COME BACK HERE AND CHARGE UP.", focus = () => Between(homeCenter, ForemanSpot), size = 3.4f },
        };

        List<TalkLine> Talk2() => new List<TalkLine>
        { 
            new TalkLine { focus = () => Between(hog.pos, ForemanSpot), size = 3.6f, auto = 1.2f, onStart = SpawnForeman },
            new TalkLine { who = "FOREMAN", text = "HMM. THEY'RE GETTING SMARTER...", focus = () => Between(hog.pos, ForemanSpot), size = 3.0f },
            // zoom right in on the part of a wolf that isn't scrap any more
            new TalkLine { who = "FOREMAN", text = "LOOK. THEY'RE USING FAKE ANIMAL BODY PARTS.", focus = () => talkRingPos, size = 1.3f, onStart = MarkRealPart },
            new TalkLine { who = "FOREMAN", text = "DON'T GET FOOLED BY THEIR DISGUISE.", focus = () => talkRingPos, size = 1.3f },
            new TalkLine { who = "FOREMAN", text = "THEY'RE STILL TRASH.", focus = () => Between(hog.pos, ForemanSpot), size = 3.0f,
                           onStart = () => { if (talkRing != null) { Destroy(talkRing.gameObject); talkRing = null; } } },
            new TalkLine { who = "CLEANER-BOT", text = "...", focus = () => hog.pos + Vector2.up * 0.6f, size = 1.8f },
        };

        // finds a wolf's first real part and puts a pulsing ring around it
        void MarkRealPart()
        {
            talkRingPos = hog.pos;
            var w = FirstWolf;
            if(w == null || w.kitRoot == null) return;
            Transform part = null;
            foreach (var slot in WolfRealOrder)
            { 
                if (System.Array.IndexOf(WolfRealOrder, slot) >= levelRealParts) break;
                foreach (Transform c in w.kitRoot) if (c.name == slot) { part=c; break; }
                if(part != null) break;
            }
            talkRingPos = part != null ? PartCenter(part.GetComponent<SpriteRenderer>()) : w.pos + Vector2.up * 0.6f;
            talkRing = AddSprite(levelRoot, ringSpr, talkRingPos,1f, Color.red, FxLayer + 20);
        }

        // The middle of the visible pixels of a kit layer (all layers share one big canvas, so the bounds don't help).
        readonly Dictionary<Texture2D, Vector2> partCenters = new Dictionary<Texture2D, Vector2>();
        Vector2 PartCenter(SpriteRenderer sr)
        {
            if (sr == null || sr.sprite == null) return hog.pos;
            var tex = sr.sprite.texture;
            if (!partCenters.TryGetValue(tex, out var c))
            {
                var px = GetPx(tex);
                int minX = tex.width, minY = tex.height, maxX = 0, maxY = 0;
                for (int y = 0; y < tex.height; y += 2)
                    for (int x = 0; x < tex.width; x += 2)
                        if (px[y * tex.width + x].a > 128) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
                c = maxX >= minX ? new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f) : new Vector2(tex.width * 0.5f, tex.height * 0.5f);
                partCenters[tex] = c;
            }
            var spr = sr.sprite;
            Vector2 local=(c - spr.pivot) / spr.pixelsPerUnit;
            return sr.transform.TransformPoint(local);
        }

        void DrawTalk()
        { 
            var line = talk[talkI];
            if(line.text == null) return;
            float s = Screen.height / 1080f;
            float margin = 40 * s, h = 52 * s, lineGap = h * 1.35f; 
            float boxW = Screen.width - 2 * margin;
            float textW = boxW - 2 * h;
            // wrap words into lines that fit inside the box
            var lines = new List<string>();
            string cur = "";
            foreach(var word in line.text.Split(' '))
            {
                string tryLine = cur.Length == 0 ? word : cur + " " + word;
                float tw = uiReady ? PaperTextWidth(tryLine, h) : tryLine.Length*h*0.6f;
                if (tw > textW && cur.Length > 0) { lines.Add(cur); cur = word; } else cur = tryLine;
            }
            if (cur.Length > 0) lines.Add(cur);
            float boxH=lines.Count*lineGap + h*1.1f;
            var box = new Rect(margin, Screen.height - margin - boxH, boxW, boxH);
            string ink = line.who == "FOREMAN" ? "red" : "denim";
            if (uiReady)
            {
                PaperStrip(box);
                for (int i = 0; i < lines.Count; i++) PaperText(lines[i], box.x + h, box.y + h * 0.55f + i * lineGap, h, "steel");
                PaperLabel(line.who, box.x + h * 0.4f, box.y - h * 1.0f, h * 0.7f, ink, 0f);
                if (talkT > 0.3f && Mathf.Repeat(Time.time, 1f) < 0.6f) PaperText(">", box.xMax - h * 1.2f, box.yMax - h * 1.2f, h * 0.8f, "red");
            }
            else
            {
                GUI.Box(box, "");
                var st=new GUIStyle(GUI.skin.label) { fontSize=Mathf.RoundToInt(h * 0.7f), wordWrap=true };
                GUI.Label(new Rect(box.x + h * 0.5f, box.y + h * 0.3f, box.width - h, box.height - h * 0.4f), line.who + ":  " + line.text, st);
            }
        }

        // ------------------------------------------------------------------ cutscenes (Resources/Cutscenes) 
        // full-screen 1280x720 pictures with the words already drawn in. Click, tap, Space or Enter goes on
        Texture2D[] csFrames; int csIndex, csAnimN; float csT, csFps, csAuto; System.Action csDone;
        bool InCutscene => csFrames != null;
        bool cs2Shown;

        void PlayCutscene(string[] stills, string[] anim, float fps, float autoAdvance, System.Action done)
        {
            var list = new List<Texture2D>();
            int animCount=0;
            if (anim != null) foreach (var n in anim) { var t = Resources.Load<Texture2D>("Cutscenes/" + n); if (t != null) { list.Add(t); animCount++; } }
            foreach(var n in stills) { var t = Resources.Load<Texture2D>("Cutscenes/" + n); if(t != null) list.Add(t); }
            if (list.Count == 0) { done?.Invoke(); return; }   // art missing: just carry on
            csFrames = list.ToArray(); csAnimN = animCount; csFps = fps; csAuto = autoAdvance;
            csIndex = 0; csT = 0; csDone = done; csEndButton = false;
            dragging = false;
        }

        void UpdateCutscene(float dt)
        {
            csT += dt;
            if(csIndex < csAnimN)
            {
                csIndex = Mathf.Min(csAnimN, (int)(csT * csFps));
                if (csIndex >= csAnimN) csT=0;
                return;
            }
            var m = UnityEngine.InputSystem.Mouse.current;
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            var kb = Keyboard.current;
            bool click = (m != null && m.leftButton.wasPressedThisFrame) || (ts != null && ts.primaryTouch.press.wasPressedThisFrame)
                      || (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame));
            bool last = csIndex >= csFrames.Length - 1;
            if (csT < 0.25f) click = false;   // don't skip a picture by accident
            if(last && csEndButton) return;   // the final picture waits for its "Play again" button
            if (click || (!last && csAuto > 0f && csT >= csAuto))
            {
                if (last) 
                {
                    csFrames=null;
                    var d = csDone; csDone = null;
                    d?.Invoke();
                    return;
                }
                csIndex++; csT=0;
            }
        }

        void DrawCutscene()
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var tex = csFrames[Mathf.Clamp(csIndex,0, csFrames.Length - 1)];
            float k = Mathf.Min(Screen.width / (float)tex.width, Screen.height / (float)tex.height);
            float w = tex.width * k, h = tex.height * k;
            GUI.DrawTexture(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), tex);

            // last game picture: a "Play again" button right on it, straight back to level 1
            if(csEndButton && csIndex >= csFrames.Length - 1 && csT > 0.6f) 
            {
                float s = Screen.height / 1080f;
                var br = new Rect(Screen.width / 2f - 180 * s, Screen.height - 170 * s, 360 * s, 124 * s);
                bool hit = uiReady ? PaperButton(br, "play_again")
                                   : GUI.Button(br, "Play again", new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(40 * s) });
                if (hit)
                {
                    PlaySfx("click");
                    csFrames = null; csDone = null; csEndButton = false;
                    trashCleaned = 0; StartLevel(1);
                } 
            }
        }
        bool csEndButton;
    }
}
