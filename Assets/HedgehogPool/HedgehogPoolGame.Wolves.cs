using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    public partial class HedgehogPoolGame
    {
        // ------------------------------------------------------------------ smash bits (Resources/SmashBits)
        Sprite[] bitsRobot, bitsHuman, bitsWolf, uiDigits;
        Sprite uiLabel, uiSmiley;
        int trashCleaned;        // the happy counter: goes up with every smash, the whole game long
        float cntPop;

        static Sprite[] LoadAllSprites(string dir, float ppu)
        {
            var texs = Resources.LoadAll<Texture2D>(dir);
            if (texs == null || texs.Length == 0) return null;
            var list = new List<Sprite>();
            foreach (var t in texs)
            {
                var s = UnityEngine.Sprite.Create(t, new UnityEngine.Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), ppu);
                s.name = t.name;
                list.Add(s);
            } 
            return list.ToArray();
        }

        void LoadExtraArt()
        {
            humanReady = Resources.Load<Texture2D>("HumanKit/torso__robot") != null;
            bitsRobot = LoadAllSprites("SmashBits/robot", 96f);
            bitsHuman=LoadAllSprites("SmashBits/human", 96f);
            bitsWolf = LoadAllSprites("SmashBits/wolf", 96f);
            var ui = LoadAllSprites("SmashBits/ui", 100f);
            if (ui != null)
            {
                uiDigits = new Sprite[10];
                foreach (var s in ui)
                {
                    if (s.name == "trash_cleaned_label") uiLabel = s;
                    else if (s.name == "smiley") uiSmiley = s;
                    else if (s.name.StartsWith("digit_") && int.TryParse(s.name.Substring(6), out int d) && d >= 0 && d < 10) uiDigits[d] = s;
                }
                foreach (var d in uiDigits) if (d == null) { uiDigits = null; break; }
            }
            var fixList = new List<Sprite>();
            for (int i = 0; i < 100; i++)
            {
                var tex = Resources.Load<Texture2D>($"FixAnim/fix_{i:00}");
                if (tex == null) break;
                var s = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0,0, tex.width, tex.height),
                    new Vector2(FixPivotPx.x / tex.width, 1f - FixPivotPx.y / tex.height), wolfPpu);
                s.name = $"fix_{i:00}";
                fixList.Add(s);
            }
            fixFrames = fixList.Count > 0 ? fixList.ToArray() : null;
        } 

        void SprayBits(Vector2 p, Sprite[] set, int count, float minSize, float maxSize)
        {
            if (set == null) return;
            for(int i = 0; i < count; i++)
            { 
                float a = UnityEngine.Random.value * Mathf.PI * 2;
                var sr = AddSprite(levelRoot, set[UnityEngine.Random.Range(0, set.Length)], p, 0.3f, Color.white, FxLayer + 36);
                sr.transform.rotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));
                fx.Add(new Fx
                {
                    t=sr.transform, sr=sr,
                    v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(3.5f, 11f) + hog.vel * 0.12f,
                    life = 0, max = UnityEngine.Random.Range(0.35f, 0.75f),
                    spin = UnityEngine.Random.Range(-720f, 720f), size = UnityEngine.Random.Range(minSize, maxSize), stainAtEnd = true
                });
            }
        }

        // ------------------------------------------------------------------ wolf kit (Resources/WolfKit)
        //Each wolf is 7 layers on one 940x560 canvas (see kit_info.json). Level 1 wolves are all robot;
        // every level after that, more of their parts (picked at random per wolf) turn into real wolf
        static readonly string[] KitLayers = { "hleg_far", "fleg_far", "tail", "body", "hleg_near", "fleg_near", "head" };
        static readonly string[] KitCoats = { "grey", "grey_bw", "red", "red_bw" };
        static readonly Vector2 KitHeadRobot = new Vector2(278.5f, 256f), KitTailRobot = new Vector2(730f, 190f);
        static readonly Vector2 KitHeadReal = new Vector2(316f, 246f), KitTailReal = new Vector2(582f, 225f);
        const float KitW = 940f, KitH = 560f; 
        bool kitReady;
        Vector2 wolfPivotPx = new Vector2(436f, GroundPx);   // shared with the old WolfAnim art (same canvas)
        float wolfPpu = 770f / WolfLen;
        readonly Dictionary<string, Sprite> kitCache = new Dictionary<string, Sprite>();

        Sprite KitSprite(string dir, string slot, string variant, Vector2 pivotPx)
        {
            string key = dir + "/" + slot + "__" + variant;
            if (kitCache.TryGetValue(key, out var s)) return s;
            var tex = Resources.Load<Texture2D>(key);
            if (tex != null)
            {
                s = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0,0, tex.width, tex.height),
                    new Vector2(pivotPx.x / KitW,1f - pivotPx.y / KitH), wolfPpu);
                s.name = "kit_" + dir.Replace('/', '_') + "_" + slot + "_" + variant;
            }
            kitCache[key] = s;
            return s;
        }

        void BuildKitWolf(Animal a) 
        {
            a.realness = RollRealness();
            string coat = KitCoats[UnityEngine.Random.Range(0, KitCoats.Length)];   // this wolf's fur (one colour for the whole wolf)
            string Pick(string slot)
            {
                if (System.Array.IndexOf(WolfRealOrder, slot) >= levelRealParts) return "robot";
                if (slot == "body") return "mix" + UnityEngine.Random.Range(0,6);
                return coat;
            }
            string bodyVar = Pick("body");
            string folder = bodyVar == "robot" ? "robot" : "real";
            Vector2 headPx = folder == "robot" ? KitHeadRobot : KitHeadReal;
            Vector2 tailPx = folder == "robot" ? KitTailRobot : KitTailReal;

            var root = NewKitRoot(a);
            string dir = "WolfKit/" + folder;
            for (int i = 0; i < KitLayers.Length; i++)
            {
                string slot = KitLayers[i];
                Vector2 pv = slot == "head" ? headPx : slot == "tail" ? tailPx : wolfPivotPx;
                string v = slot == "body" ? bodyVar : Pick(slot);
                var spr = KitSprite(dir, slot, v, pv);
                if(spr == null) spr = KitSprite(dir, slot, v = slot == "body" ? (folder == "robot" ? "robot" : "mix0") : "robot", pv);
                if(v == "robot") a.robotParts++; else a.realParts++;
                var tr = AddKitLayer(root, slot, spr, pv, wolfPivotPx, i);
                if (slot == "head") a.kitHead = tr;
                if (slot == "tail") a.kitTail = tr;
            }
        }

        // head and tail move like the old robot idle: snappy steps for robots, smoother the more real the wolf is
        static readonly float[] KitHeadSteps = { 0,0,0,4,4,4,0,0,-3,-3,0,0,6,6,2,0 };
        static readonly float[] KitTailSteps = { 0,12,12,0,0,12,12,0,-6,-6,0,10,10,0,0,0 };
        void AnimateKitWolf(Animal a, float dt)
        {
            if (!a.alive) return;   // smashed: its parts are lying around
            float t = (Time.time + a.phase)*8f;
            int step = (int)t % 16;
            float smooth = Mathf.Sin(t*Mathf.PI / 8f);
            float head = Mathf.Lerp(KitHeadSteps[step], 4f * smooth, a.realness);
            float tail = Mathf.Lerp(KitTailSteps[step], 9f*Mathf.Sin(t*Mathf.PI / 4f), a.realness);
            // pulling the stick back scares them: they crouch, drop the head and tuck the tail
            float scared = a.transT;
            head = Mathf.Lerp(head, 12f, scared);   // head points left, so + turns it down
            tail = Mathf.Lerp(tail, -25f, scared);
            if (a.kitHead != null) a.kitHead.localRotation = Quaternion.Euler(0, 0, head);
            if(a.kitTail != null) a.kitTail.localRotation = Quaternion.Euler(0, 0, tail);
            a.kitRoot.localScale = new Vector3(1f + 0.06f * scared,1f - 0.12f * scared,1f);
        }
    }
}
