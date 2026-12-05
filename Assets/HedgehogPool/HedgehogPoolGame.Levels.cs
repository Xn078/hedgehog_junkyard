using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    public partial class HedgehogPoolGame
    {
        void BuildWorld()
        {
            world = new GameObject("Plains").transform;
            world.SetParent(transform, false);
            if (envReady) { BuildJunkWorld(); return; }

            AddRect(world, Vector2.zero, new Vector2(2*(halfW + 1.5f),2*(halfH + 1.5f)), new Color(0.30f,0.20f,0.12f),-30);
            AddRect(world, Vector2.zero, new Vector2(2 * (halfW + 1.0f),2 * (halfH + 1.0f)), new Color(0.50f,0.34f,0.21f),-29); 
            AddRect(world, Vector2.zero, new Vector2(2 * (halfW + 0.35f),2 * (halfH + 0.35f)), new Color(0.69f,0.51f,0.31f),-28);

            var rng = new System.Random(42);
            float Rf(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

            for (int i = 0; i < 70; i++)
            {
                Vector2 p;
                int side = rng.Next(4);
                if(side < 2) p = new Vector2(Rf(-halfW - 1.2f, halfW + 1.2f), (side == 0 ? 1 : -1) * Rf(halfH + 0.5f, halfH + 1.3f));
                else p = new Vector2((side == 2 ? 1 : -1) * Rf(halfW + 0.5f, halfW + 1.3f), Rf(-halfH - 1.2f, halfH + 1.2f));
                float s = Rf(0.45f, 1.0f);
                float tint = Rf(0.8f, 1.05f);
                var b=AddSprite(world, boulderSpr, p, s, new Color(tint, tint*0.97f, tint*0.93f), -27);
                b.transform.rotation = Quaternion.Euler(0, 0, Rf(0, 360));
            }

            // Golden grass ground.
            var g = AddSprite(world, groundSpr, Vector2.zero, 1f, Color.white, -26);
            g.transform.localScale = new Vector3(halfW, halfH, 1);

            //grass tufts and pebbles
            for (int i=0; i < 110; i++)
            {
                var p=new Vector2(Rf(-halfW + 0.3f, halfW - 0.3f), Rf(-halfH + 0.3f, halfH - 0.3f));
                float s = Rf(0.45f,0.95f);
                float k = Rf(0.85f, 1.1f);
                AddSprite(world, tuftSpr, p, s, new Color(k, k, k), -24);
            }
            for (int i = 0; i < 40; i++)
            {
                var p = new Vector2(Rf(-halfW + 0.3f, halfW - 0.3f), Rf(-halfH + 0.3f, halfH - 0.3f));
                AddSprite(world, dot, p, Rf(0.08f, 0.18f), new Color(0.58f, 0.47f, 0.33f, 0.8f), -24);
            }

            AddSprite(world, dot, startSpot, HomeRadius * 2f, new Color(0.95f, 0.85f, 0.5f, 0.45f), -23);
            homeRing = AddSprite(world, ringSpr, startSpot, HomeRadius * 2f, new Color(1f, 1f, 1f, 0.55f), -22); worldHomeRing = homeRing;
            AddSprite(world, dot, startSpot,0.25f, new Color(1,1,1,0.6f),-22);
        }

        void BuildStick()
        {
            stick = new GameObject("Cue Stick").transform;
            stick.SetParent(transform, false);
            // built pointing toward +x with its tip at local x = 0; the hedgehog sits in front of the tip
            void Part(float x0, float x1, float thick, Color c, int order, float yOff=0)
            {
                var sr=AddSprite(stick, square, Vector2.zero,1f, c, order + FxLayer);
                sr.transform.localPosition = new Vector3((x0 + x1)*0.5f, yOff, 0);
                sr.transform.localScale = new Vector3(x1 - x0, thick, 1);
                stickParts.Add(sr);
            }
            Part(-StickLength + 0.15f,0.15f,0.42f, new Color(0,0,0,0.22f),14,-0.25f);       // shadow
            // the photo-collage stick (Resources/Cutscenes/pool_stick.png): butt on the left, tip on the right
            var stickTex = Resources.Load<Texture2D>("Cutscenes/pool_stick");
            if(stickTex != null)
            {
                var spr = UnityEngine.Sprite.Create(stickTex, new UnityEngine.Rect(0, 0, stickTex.width, stickTex.height),
                    new Vector2(1f,0.5f), stickTex.width / StickLength);   // pivot on the tip
                spr.name = "pool_stick";
                var sr = AddSprite(stick, spr, Vector2.zero, 1f, Color.white, 16 + FxLayer);
                float thick = 0.42f / (stickTex.height / (stickTex.width / StickLength));   // about as thick as the old stick
                sr.transform.localScale = new Vector3(1f, Mathf.Max(1f, thick),1f);
                stickParts.Add(sr);
                SetStickAlpha(0);
                return;
            }
            Part(-StickLength, 0, 0.30f, new Color(0.18f, 0.10f, 0.05f), 15);                    // outline
            Part(-StickLength + 0.05f, -0.05f, 0.22f, new Color(0.93f, 0.80f, 0.55f), 16);        // shaft
            Part(-StickLength + 0.05f,-StickLength + 2.8f,0.26f, new Color(0.42f,0.20f,0.10f),17); // butt
            Part(-StickLength + 2.8f, -StickLength + 3.0f, 0.26f, new Color(0.85f, 0.70f, 0.25f), 17);  // brass ring
            Part(-0.35f, -0.12f, 0.22f, new Color(0.97f, 0.96f, 0.92f), 17);                    // ferrule
            Part(-0.12f,-0.02f,0.2f, new Color(0.25f,0.45f,0.85f),17);                     // chalked tip
            SetStickAlpha(0);
        }

        void StartLevel(int lv)
        {
            level = lv; 
            if (levelRoot != null) Destroy(levelRoot.gameObject);
            levelRoot = new GameObject("Level").transform;
            foreman = null; talkRing = null;   // they lived in the old level
            levelRoot.SetParent(transform, false);
            wolves.Clear();
            rocks.Clear();
            fx.Clear();
            popups.Clear();
            bounces = killsThisShot = lastShotBounces = 0;

            int idx = Mathf.Min(lv - 1, LevelWolves.Length - 1);
            int extra = Mathf.Max(0, lv - LevelWolves.Length);
            int wolfCount = Mathf.Min(LevelWolves[idx] + extra, 10);
            shotsMax=shotsLeft=LevelShots[idx] + extra / 2; 
            levelRealParts = Mathf.Min(7, LevelRealParts[idx] + extra);
            levelReal = levelRealParts / 7f;

            var rng = new System.Random(lv * 1013 + 7);
            float Rf(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            float spacing = envReady ? 2.2f : 1.6f;   // bigger characters need more room

            //level 1 is the hand-made arena (when its art is there); the other levels use the junk world
            arena = LoadArenaArt(lv);
            halfW=arena ? ArenaW * 0.5f / ArenaPpu : baseHalfW;
            halfH = arena ? ArenaH * 0.5f / ArenaPpu : baseHalfH;
            startSpot = arena ? ArenaHome : baseStart;
            walls.Clear();
            grass.Clear();
            aimDots.Clear();
            chargerSr = null;
            if (world != null) world.gameObject.SetActive(!arena);
            homeCenter = startSpot;
            if (worldHomeRing != null) homeRing = worldHomeRing;
            if (arena) BuildArena();
            if (envReady && arena) SpawnGrassField(rng);   // the whole arena floor is waving grass

            if(envReady && !arena)
            {
                // junk cliff pillars sticking out of the top cliff. Level 1: one big pillar to the right of the nest
                int pillarCount = LevelPillars[idx];
                for(int i = 0; i < pillarCount; i++)
                {
                    for (int attempt = 0; attempt < 300; attempt++)
                    {
                        float x = lv == 1 ? halfW*0.55f : Rf(-halfW + 2.5f, halfW - 2f);
                        float sy = lv == 1 ? 2.0f : Rf(1.0f,1.9f);
                        float sx = lv == 1 ? 1.4f : Rf(1.0f, 1.5f);
                        if (Mathf.Abs(x - startSpot.x) < 3.5f) continue;
                        bool clash = false;
                        foreach (var o in rocks) if (Mathf.Abs(o.c.x - x) < o.half.x + 3.6f) { clash = true; break; }
                        if (clash) continue;
                        var pr = MakePillar(x, sy, sx);
                        rocks.Add(pr);
                        DrawRock(pr);
                        break;
                    }
                }
                SpawnGrass(rng);
            }

            // rocks and cliff ledges to bounce off (old plains look, when the junk-world art is missing)
            int rockCount = envReady ? 0 : Mathf.Min(3 + lv, 10);
            for (int i = 0; i < rockCount; i++)
            {
                for (int attempt = 0; attempt < 300; attempt++) 
                {
                    var rk=new Rock { box=rng.NextDouble() < 0.55 };
                    if(rk.box)
                    {
                        rk.half = new Vector2(Rf(0.8f,2.0f), Rf(0.45f,0.9f));
                        if (rng.NextDouble() < 0.4) rk.half = new Vector2(rk.half.y, rk.half.x);
                    }
                    else rk.r = Rf(0.6f, 1.2f);
                    float bound = rk.box ? rk.half.magnitude : rk.r;
                    rk.c=new Vector2(Rf(-halfW + bound + 0.8f, halfW - bound - 0.8f), Rf(-halfH + bound + 0.8f, halfH - bound - 0.8f));
                    if ((rk.c - startSpot).magnitude < bound + 3.2f) continue;
                    bool clash = false;
                    foreach (var o in rocks)
                    {
                        float ob = o.box ? o.half.magnitude : o.r;
                        if ((o.c - rk.c).magnitude < bound + ob + 1.6f) { clash = true; break; }
                    }
                    if (clash) continue;
                    rocks.Add(rk);
                    DrawRock(rk);
                    break;
                }
            }

            hog=MakeAnimal(true, startSpot);
            if (arena && lv == 1)
                wolves.Add(MakeAnimal(false, ArenaToWorld(1020f,560f)));   // level 1: out in the open, between the charger and the fence (other levels place theirs below)
            else if (lv == 1 && envReady && rocks.Count > 0)
                wolves.Add(MakeAnimal(false, new Vector2((startSpot.x + rocks[0].c.x) * 0.5f, startSpot.y)));
            void Place(bool human)
            {
                for (int attempt=0; attempt < 800; attempt++)
                {
                    var p = new Vector2(Rf(-halfW * 0.35f, halfW - WolfLen * 0.55f), Rf(-halfH + 1.0f, halfH - 1.2f));
                    if (RockDistance(p) < WolfR + 0.6f) continue;
                    if ((p - startSpot).magnitude < 4f) continue;
                    if(arena && !(MaskFree(p, human ? HumanR + 0.2f : WolfR + 0.2f) && (human || (MaskFree(p + Vector2.right * WolfHalfBody, WolfR) && MaskFree(p - Vector2.right * WolfHalfBody, WolfR))))) continue;
                    if (arena && attempt < 600 && !SpriteClear(p, human)) continue;   // not overlapping islands, pillars or props (relaxed if there's no room)
                    bool near = false;
                    // wolves are long: keep them a body-length apart side to side, and apart up and down
                    foreach (var w in wolves)
                        if ((w.pos - p).magnitude < spacing || (Mathf.Abs(w.pos.x - p.x) < WolfLen * 1.05f && Mathf.Abs(w.pos.y - p.y) < 1.4f)) { near = true; break; }
                    if (near) continue;
                    wolves.Add(MakeAnimal(false, p, human));
                    return;
                }
            }
            while (wolves.Count < wolfCount) { int before = wolves.Count; Place(false); if (wolves.Count == before) break; }
            //fixers arrive on level 4 (see the level plan at the top)
            int humanCount = humanReady ? Mathf.Min(LevelHumans[idx] + extra / 2, 4) : 0;
            for (int i=0; i < humanCount; i++) Place(true);
            humansTotal=0;
            foreach (var w in wolves) if (w.human) humansTotal++;
            wolvesTotal = wolves.Count;
            dragging=false;
            stickA = 0;
            state = State.Aim;
            int wolfN = wolvesTotal - humansTotal;
            ShowToast("Level " + level + ": smash " + wolfN + " wolves" + (humansTotal > 0 ? " and " + humansTotal + (humansTotal == 1 ? " fixer" : " fixers") : "") + " in " + shotsMax + " shots");
            if(levelRealParts > 0 && !cs2Shown && kitReady)
            {
                cs2Shown = true;
                StartTalk(Talk2());
            }
        }

        // ------------------------------------------------------------------ junk world (Resources/Environment)
        // pillars are chunks of that cliff sticking out into the field. Both are bounce surfaces.
        const float EnvPpu=85f;                    // pixels per unit for the environment art
        const float CliffPxH = 180f, CliffLipPx = 160f;   // cliff_edge.png: height, and where its bottom edge is
        const float PillarPivotX = 115f, PillarPivotY = 378f, PillarTopY = 10f, PillarHalfPx = 115f;   // cliff_pillar.png: front face bottom-middle, top edge
        bool envReady;
        Sprite envGround, envHigh, envCliff, envPillar, envNest;
        Sprite[][] grassSway, grassCut, grassShort;
        Sprite[] grassBits;

        void LoadEnvironment()
        {
            Sprite Env(string name, Vector2 pivot, float ppu, bool tiled = false)
            {
                var tex = Resources.Load<Texture2D>("Environment/" + name);
                if(tex == null) return null;
                var s = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), pivot, ppu, 0,
                    tiled ? SpriteMeshType.FullRect : SpriteMeshType.Tight);
                s.name = name;
                return s;
            }
            envGround = Env("ground_tile", new Vector2(0.5f,0.5f), EnvPpu, true);
            envHigh = Env("ground_tile_high", new Vector2(0.5f,0.5f), EnvPpu, true);
            envCliff = Env("cliff_edge", new Vector2(0.5f, 1f - CliffLipPx / CliffPxH), EnvPpu, true);
            var pt = Resources.Load<Texture2D>("Environment/cliff_pillar");
            if (pt != null) envPillar=Env("cliff_pillar", new Vector2(PillarPivotX / pt.width, 1f - PillarPivotY / pt.height), EnvPpu);
            envNest = Env("start_nest", new Vector2(0.5f, 0.45f), EnvPpu);
            grassSway = new Sprite[3][]; grassCut = new Sprite[3][]; grassShort = new Sprite[3][];
            Sprite[] Frames(string prefix, int n)
            {
                var list = new List<Sprite>();
                for (int i = 0; i < n; i++)
                {
                    var s = Env("grass/" + prefix + "_" + i, new Vector2(0.5f,0f),190f);
                    if (s == null) return null;
                    list.Add(s);
                }
                return list.ToArray();
            }
            bool grassOk = true;
            for (int k = 0; k < 3; k++)
            {
                grassSway[k]=Frames("grass" + k + "_sway", 8);
                grassCut[k] = Frames("grass" + k + "_cut", 4);
                grassShort[k] = Frames("grass" + k + "_short_sway", 8);
                if (grassSway[k] == null || grassCut[k] == null || grassShort[k] == null) grassOk = false;
            }
            if(!grassOk) grassSway = null;
            var bits = new List<Sprite>();
            for(int i = 0; i < 4; i++) { var s = Env("grass/grass_bit_" + i, new Vector2(0.5f, 0.5f), 112f); if(s != null) bits.Add(s); }
            grassBits = bits.Count > 0 ? bits.ToArray() : null;
            envReady = envGround != null && envHigh != null && envCliff != null && envPillar != null;
        }

        SpriteRenderer AddTiled(Transform parent, Sprite spr, Vector2 pos, Vector2 size, int order, Color c)
        {
            var sr = AddSprite(parent, spr, pos,1f, c, order);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            return sr;
        }

        void BuildJunkWorld()
        {
            float W = 2f*halfW + 40f;
            //Brass junk ground everywhere, so the whole screen is the world.
            AddTiled(world, envGround, Vector2.zero, new Vector2(W, 2f * halfH + 30f), -30, Color.white);
            // Raised junk ledge along the top, with its cliff wall facing you.
            float cliffH = CliffPxH / EnvPpu;
            float lipTop = halfH + CliffLipPx / EnvPpu;
            AddTiled(world, envHigh, new Vector2(0, lipTop - 0.25f + 6f), new Vector2(W, 12f), -29, Color.white);
            var cliff = AddTiled(world, envCliff, new Vector2(0, halfH), new Vector2(W, cliffH), YOrder(halfH), Color.white);
            cliff.name = "CliffEdge";
            AddTiled(world, envHigh, new Vector2(0, -halfH - 6f), new Vector2(W, 12f), -29, new Color(0.95f, 0.92f, 0.85f));
            AddRect(world, new Vector2(0,-halfH - 0.05f), new Vector2(W,0.12f), new Color(0.25f,0.18f,0.08f,0.55f),-28);
            for (int side = -1; side <= 1; side += 2)
            {
                AddTiled(world, envHigh, new Vector2(side * (halfW + 6f), 0), new Vector2(12f, 2f * halfH), -29, new Color(0.92f, 0.88f, 0.8f));
                AddRect(world, new Vector2(side * (halfW + 0.05f), 0), new Vector2(0.12f, 2f * halfH), new Color(0.25f, 0.18f, 0.08f, 0.55f), -28);
            }
            if (envNest != null)
            {
                var nest = AddSprite(world, envNest, startSpot, 1f, Color.white, -23);
                float want=HomeRadius * 2.2f / (envNest.rect.width / EnvPpu);
                nest.transform.localScale=new Vector3(want, want, 1);
            }
            homeRing = AddSprite(world, ringSpr, startSpot, HomeRadius * 2f, new Color(1f,1f,1f,0.35f),-22); worldHomeRing = homeRing;
            homeRing.transform.localScale = new Vector3(HomeRadius * 2f, HomeRadius * 2f * 0.6f, 1);   // flattened: it lies on the ground
        }

        // ------------------------------------------------------------------ level 1 arena (Resources/Environment/Level1)
        // A hand-made arena: one big background picture, obstacles from level1_layout.json, a grass floor that
        // gets a cut trail where you roll, and a charger as the home. Wall lines are traced from background.png.
        const float ArenaPpu = 75f;           // background pixels per world unit (a wolf ends up ~160 px tall, a fixer ~240)
        const float ArenaW = 2048f, ArenaH = 1152f;
        const float HumanScale = 1.5f;        // humans look as big as the wolves (they're thin, so taller)
        bool arena;
        Sprite arenaBg; 
        Sprite[] chargerFrames;
        Vector2 chargerTopLeftPx, socketPx;
        float snapR = 140f;
        class ArenaObstacle { public string name; public Sprite spr; public float x, y, w, h, baseY; }
        readonly List<ArenaObstacle> arenaObstacles=new List<ArenaObstacle>(); 
        readonly List<Vector2[]> walls = new List<Vector2[]>();   // bounce lines (world units) 
        Color32[] shortGrassPx; int shortGrassW, shortGrassH;
        Texture2D trailTex; Color32[] trailPx; bool trailDirty; Vector2 lastTrailPos;
        const int TrailScale=2;             // the cut-trail mask is half the background's resolution
        SpriteRenderer chargerSr; int chMode; float chTimer;   // mode: 0 idle, 1 plugging in + charging, 2 full
        float baseHalfW, baseHalfH; Vector2 baseStart;

        // traced from background.png: the line where the floor meets each wall, pillar and wedge (pixels)
        static readonly Vector2[][] Level1WallsPx =
        { 
            new[] { new Vector2(15, 890), new Vector2(85, 635), new Vector2(270, 622), new Vector2(300, 380), new Vector2(170, 352),
                    new Vector2(390, 140), new Vector2(1060, 162), new Vector2(1560, 125), new Vector2(1550, 295), new Vector2(1680, 320),
                    new Vector2(1815,265), new Vector2(1910,375), new Vector2(1895,380), new Vector2(1895,465), new Vector2(2048,465) },
            new[] { new Vector2(2048, 915), new Vector2(1885, 915), new Vector2(1760, 962), new Vector2(680, 948), new Vector2(15, 915), new Vector2(15, 890) },
            new[] { new Vector2(1680, 850), new Vector2(1680, 790), new Vector2(1885, 648), new Vector2(1915, 855), new Vector2(1680, 850) },
        };

        Vector2 ArenaToWorld(Vector2 px) => new Vector2((px.x - ArenaW * 0.5f) / ArenaPpu, (ArenaH * 0.5f - px.y) / ArenaPpu);
        Vector2 ArenaToWorld(float x, float y) => ArenaToWorld(new Vector2(x, y));
        Vector2 ArenaHome => ArenaToWorld(socketPx.x + R*ArenaPpu*0.8f, socketPx.y + R*ArenaPpu*0.6f);   // the hedgehog's back sits at the socket

        static Color32[] GetPx(Texture2D tex)
        {
            if(tex.isReadable) return tex.GetPixels32();
            //Imported textures can't be read directly, so copy it through the GPU first.
            var rt = RenderTexture.GetTemporary(tex.width, tex.height,0, RenderTextureFormat.ARGB32); 
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new UnityEngine.Rect(0, 0, tex.width, tex.height), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = copy.GetPixels32();
            Destroy(copy);
            return px;
        }

        // ---- floor mask (levels 2-10): white = open floor, black = walls, pillars, rocks, trunks, fences, the charger.
        // Kept as a coarse grid of blocked cells; the hedgehog's ground spot bounces off them.
        const int MaskCell = 4;   // background pixels per mask cell
        bool[] floorMask; int maskW, maskH;
        int curArena = -1;

        bool MaskBlockedPx(float px, float pyTop)
        {
            int cx = (int)(px / MaskCell), cy = (int)(pyTop / MaskCell);
            if (cx < 0 || cy < 0 || cx >= maskW || cy >= maskH) return true;
            return floorMask[cy * maskW + cx];
        }

        // blocked cells under a ground spot (a flat oval, since the ground is seen at a slant). Returns the push-away direction
        int MaskOverlap(Vector2 p, float rad, out Vector2 away)
        {
            away = Vector2.zero;
            float mx = p.x * ArenaPpu + ArenaW * 0.5f, my = ArenaH * 0.5f - p.y * ArenaPpu;
            float rx = rad * ArenaPpu, ry = rx * 0.6f;
            int n=0;
            for (float y = my - ry; y <= my + ry; y += MaskCell)
            {
                float dy = (y - my) / ry;
                for (float x = mx - rx; x <= mx + rx; x += MaskCell)
                {
                    float dx = (x - mx) / rx;
                    if (dx * dx + dy * dy > 1f || !MaskBlockedPx(x, y)) continue;
                    away += new Vector2(mx - x, y - my);   // from the blocked cell to the centre (world y points up, picture y down)
                    n++;
                }
            }
            return n;
        }

        bool MaskFree(Vector2 p, float rad) => floorMask == null || MaskOverlap(p, rad, out _) == 0;

        bool CollideMask(ref Vector2 p, ref Vector2 v, float rad)
        {
            if(floorMask == null) return false;
            if(MaskOverlap(p, rad, out var away) == 0) return false;
            Vector2 n = away.sqrMagnitude > 1e-6f ? away.normalized : (v.sqrMagnitude > 1e-6f ? -v.normalized : Vector2.up);
            // step out of the wall along the push direction
            for (int i = 0; i < 40 && MaskOverlap(p, rad, out _) > 0; i++) p += n * (2f / ArenaPpu);
            float vn = Vector2.Dot(v, n);
            if (vn < 0) { v -= 2f * vn * n; return true; }
            return false;
        }

        //loads a level's arena art (Resources/Environment/Level<n>). Returns false if that level has none
        bool LoadArenaArt(int n)
        {
            if(curArena == n) return true;
            string dir = "Environment/Level" + n + "/";
            var bg = Resources.Load<Texture2D>(dir + "background");
            var layout = Resources.Load<TextAsset>(dir + "level1_layout");   // every level folder keeps this file name
            if (bg == null || layout == null) return false;
            arenaObstacles.Clear();
            chargerFrames = null; shortGrassPx = null; floorMask = null;
            arenaBg = UnityEngine.Sprite.Create(bg, new UnityEngine.Rect(0, 0, bg.width, bg.height), new Vector2(0.5f, 0.5f), ArenaPpu * bg.width / ArenaW);
            arenaBg.name = "Level" + n + "Background";
            var maskTex=Resources.Load<Texture2D>(dir + "floor_mask");
            if (maskTex != null)
            {
                var px=GetPx(maskTex);
                maskW = (int)ArenaW / MaskCell; maskH = (int)ArenaH / MaskCell;
                floorMask = new bool[maskW*maskH];
                float sx = maskTex.width / ArenaW, sy = maskTex.height / ArenaH;
                for (int cy = 0; cy < maskH; cy++)
                    for (int cx = 0; cx < maskW; cx++)
                    {
                        int ix = Mathf.Min(maskTex.width - 1, (int)((cx * MaskCell + MaskCell * 0.5f) * sx));
                        int iyTop = Mathf.Min(maskTex.height - 1, (int)((cy * MaskCell + MaskCell * 0.5f) * sy));
                        var c=px[(maskTex.height - 1 - iyTop)*maskTex.width + ix];   // texture rows go bottom-up
                        floorMask[cy*maskW + cx] = c.r + c.g + c.b < 384;
                    }
            }
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            string json = layout.text;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(json,
                "\"(\\w+)\"\\s*:\\s*\\{\\s*\"x\"\\s*:\\s*([\\d.]+)\\s*,\\s*\"y\"\\s*:\\s*([\\d.]+)\\s*,\\s*\"w\"\\s*:\\s*([\\d.]+)\\s*,\\s*\"h\"\\s*:\\s*([\\d.]+)\\s*,\\s*\"base_y\"\\s*:\\s*([\\d.]+)"))
            {
                var o = new ArenaObstacle
                {
                    name = m.Groups[1].Value,
                    x = float.Parse(m.Groups[2].Value, ci), y = float.Parse(m.Groups[3].Value, ci),
                    w = float.Parse(m.Groups[4].Value, ci), h = float.Parse(m.Groups[5].Value, ci), baseY = float.Parse(m.Groups[6].Value, ci),
                };
                var tex = Resources.Load<Texture2D>(dir + "obstacles/" + o.name);
                if (tex != null)
                {
                    o.spr=UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0f, 1f), ArenaPpu * tex.width / Mathf.Max(1f, o.w));
                    o.spr.name=o.name;
                }
                arenaObstacles.Add(o);
            }
            var cm = System.Text.RegularExpressions.Regex.Match(json,
                "\"charger_anim\"\\s*:\\s*\\{\\s*\"x\"\\s*:\\s*([\\d.]+)\\s*,\\s*\"y\"\\s*:\\s*([\\d.]+)[\\s\\S]*?\"socket\"\\s*:\\s*\\[\\s*([\\d.]+)\\s*,\\s*([\\d.]+)\\s*\\][\\s\\S]*?\"snap_radius_px\"\\s*:\\s*([\\d.]+)");
            if(cm.Success)
            {
                chargerTopLeftPx = new Vector2(float.Parse(cm.Groups[1].Value, ci), float.Parse(cm.Groups[2].Value, ci));
                socketPx = new Vector2(float.Parse(cm.Groups[3].Value, ci), float.Parse(cm.Groups[4].Value, ci));
                snapR = float.Parse(cm.Groups[5].Value, ci);
                var frames = new List<Sprite>();
                for (int i = 0; i < 100; i++)
                {
                    var tex = Resources.Load<Texture2D>($"{dir}charger_anim/charger_{i:00}");
                    if (tex == null) break;
                    var s = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0,0, tex.width, tex.height), new Vector2(0f,1f), ArenaPpu);
                    s.name = $"charger_{i:00}";
                    frames.Add(s);
                }
                chargerFrames = frames.Count >= 24 ? frames.ToArray() : null;
            }
            else socketPx = new Vector2(454, 645);
            var shortTex = Resources.Load<Texture2D>(dir + "grass_floor_short");
            if (shortTex != null)
            {
                shortGrassPx = GetPx(shortTex);
                shortGrassW = shortTex.width; shortGrassH = shortTex.height;
            }
            // level 1 has no mask picture: build one from its traced wall lines and obstacles 
            if (floorMask == null) GenerateMaskFromWalls();
            bgPx=GetPx(bg); bgW=bg.width; bgH=bg.height;   // for cutting out the raised parts (occluders)
            curArena = n;
            return true;
        }

        Color32[] bgPx; int bgW, bgH;
        bool[] occ;   // mask cells covered by a raised part (islands, pillars, wedges)

        // then they'd look like they stand on it (or vanish behind it), so nobody starts there
        bool SpriteClear(Vector2 p, bool human)
        {
            float halfWd = human ? 0.45f : WolfLen * 0.5f, height = human ? 2.3f : 1.6f;
            float x0 = (p.x - halfWd) * ArenaPpu + ArenaW * 0.5f, x1 = (p.x + halfWd) * ArenaPpu + ArenaW * 0.5f;
            float y0 = ArenaH * 0.5f - (p.y + height) * ArenaPpu, y1 = ArenaH * 0.5f - (p.y - 0.15f) * ArenaPpu;
            foreach (var o in arenaObstacles)
                if (x1 > o.x && x0 < o.x + o.w && y1 > o.y && y0 < o.baseY) return false;
            if (occ == null) return true;
            for (int cy = Mathf.Max(0, (int)(y0 / MaskCell)); cy <= Mathf.Min(maskH - 1, (int)(y1 / MaskCell)); cy++)
                for (int cx = Mathf.Max(0, (int)(x0 / MaskCell)); cx <= Mathf.Min(maskW - 1, (int)(x1 / MaskCell)); cx++) 
                    if (occ[cy * maskW + cx]) return false;
            return true;
        } 
        readonly List<Texture2D> occluderTex = new List<Texture2D>();

        // Everything the fill can't reach (beyond the walls, the drop, raised blocks) counts as blocked. 
        void GenerateMaskFromWalls()
        {
            int w = (int)ArenaW / MaskCell, h = (int)ArenaH / MaskCell; 
            var wall = new bool[w * h];
            void Mark(float px, float py)
            {
                int cx = (int)(px / MaskCell), cy = (int)(py / MaskCell);
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int x = cx + ox, y = cy + oy;
                        if(x >= 0 && y >= 0 && x < w && y < h) wall[y*w + x] = true;
                    }
            }
            foreach (var line in Level1WallsPx)
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    float len = Mathf.Max(1f, (line[i + 1] - line[i]).magnitude);
                    for(float d = 0; d <= len; d += 2f) { var p = Vector2.Lerp(line[i], line[i + 1], d / len); Mark(p.x, p.y); }
                }
            foreach(var o in arenaObstacles)
            {
                float cx, cy, rx, ry; bool round = true;
                if (o.name.StartsWith("rock")) { cx = o.x + o.w * 0.5f; cy = o.baseY - o.h * 0.35f; rx = ry = o.w * 0.42f; }
                else if (o.name.StartsWith("tree")) { cx = o.x + o.w * 0.47f; cy = o.baseY - 8f; rx = ry = 16f; }
                else
                {
                    float depth = o.name == "charger" ? 40f : o.h > o.w ? o.h : 16f;
                    cx = o.x + o.w*0.5f; cy = o.baseY - depth*0.5f; rx = Mathf.Max(o.w, 16f)*0.5f; ry = depth*0.5f; round = false;
                }
                for (float y = cy - ry; y <= cy + ry; y += 2f)
                    for (float x = cx - rx; x <= cx + rx; x += 2f)
                        if (!round || (x - cx) * (x - cx) + (y - cy) * (y - cy) <= rx * rx) Mark(x, y);
            }
            //flood fill from the hedgehog's spot by the charger
            var open = new bool[w * h];
            var stack = new Stack<int>();
            Vector2 seed = new Vector2(socketPx.x + R * ArenaPpu * 0.8f, socketPx.y + R * ArenaPpu * 0.6f);
            int s0 = Mathf.Clamp((int)(seed.y / MaskCell), 0, h - 1) * w + Mathf.Clamp((int)(seed.x / MaskCell), 0, w - 1);
            int count = 0;
            if (!wall[s0]) { stack.Push(s0); open[s0] = true; }
            while (stack.Count > 0)
            {
                int i = stack.Pop(), x = i % w, y = i / w;
                count++;
                for (int k = 0; k < 4; k++) 
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx;
                    if (open[j] || wall[j]) continue;
                    open[j] = true; stack.Push(j);
                }
            }
            if(count < 2000) return;   // something went wrong: keep the old wall lines instead
            maskW = w; maskH = h;
            floorMask=new bool[w * h];
            for (int i = 0; i < floorMask.Length; i++) floorMask[i] = !open[i];
        } 

        //raised parts painted into the background (islands, pillars, wedges, notches) can't cover anything by
        //so a wolf standing behind an island is hidden by its front wall
        const int BottomSlack = 8;   // mask cells: a blocked run ending this close to the bottom counts as touching it

        void BuildOccluders()
        {
            foreach (var t in occluderTex) if (t != null) Destroy(t);
            occluderTex.Clear();
            occ = null;
            if (floorMask == null || bgPx == null) return;
            occ = new bool[maskW * maskH];
            const int StripCells = 4;   // 16 px wide strips
            float sx=bgW / ArenaW, sy=bgH / ArenaH;
            Vector2 chSize = chargerFrames != null ? chargerFrames[0].rect.size : Vector2.zero;
            bool Excluded(int px, int py)
            {
                foreach (var o in arenaObstacles)
                    if (px >= o.x - 2 && px <= o.x + o.w + 2 && py >= o.y - 2 && py <= o.baseY + 2) return true;
                return px >= chargerTopLeftPx.x && px <= chargerTopLeftPx.x + chSize.x && py >= chargerTopLeftPx.y && py <= chargerTopLeftPx.y + chSize.y;
            }
            var runs = new List<Vector2Int>();
            for (int s0 = 0; s0 < maskW; s0 += StripCells)
            {
                int s1=Mathf.Min(maskW, s0 + StripCells);
                runs.Clear();
                for (int cx = s0; cx < s1; cx++)
                {
                    int y = 0; 
                    while (y < maskH) 
                    {
                        if (!floorMask[y * maskW + cx]) { y++; continue; }
                        int top = y;
                        while (y < maskH && floorMask[y * maskW + cx]) y++; 
                        if (y >= maskH - BottomSlack) continue;   // runs into (or almost into) the bottom edge: nothing can stand in front of it
                        if (top == 0 && (y - top) * MaskCell > 360) continue;   // a side wall running down the edge: it's beside you, not in front
                        runs.Add(new Vector2Int(top, y - 1));
                    }
                }
                if (runs.Count == 0) continue;
                runs.Sort((a, b) => a.x.CompareTo(b.x));
                int gTop = runs[0].x, gBottom = runs[0].y;
                for (int i = 1; i <= runs.Count; i++)
                {
                    if (i < runs.Count && runs[i].x <= gBottom + 1) { gBottom = Mathf.Max(gBottom, runs[i].y); continue; }
                    MakeOccluder(s0, s1, gTop, gBottom);
                    if(i < runs.Count) { gTop = runs[i].x; gBottom = runs[i].y; }
                }
            }

            void MakeOccluder(int c0, int c1, int top, int bottom)
            {
                int x0 = c0 * MaskCell, w = (c1 - c0) * MaskCell, yTop = top * MaskCell, h = (bottom - top + 1) * MaskCell;
                var px = new Color32[w * h];
                bool any = false;
                for (int yy = 0; yy < h; yy++)
                {
                    int ay = yTop + yy, cy = ay / MaskCell;
                    for (int xx = 0; xx < w; xx++) 
                    {
                        int ax = x0 + xx;
                        if (!floorMask[cy * maskW + ax / MaskCell] || Excluded(ax, ay)) continue;
                        int bx = Mathf.Min(bgW - 1, (int)(ax * sx)), by = Mathf.Min(bgH - 1, (int)(ay * sy));
                        px[(h - 1 - yy)*w + xx] = bgPx[(bgH - 1 - by)*bgW + bx];   // texture rows go bottom-up
                        occ[cy * maskW + ax / MaskCell]=true;
                        any = true;
                    }
                }
                if(!any) return;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                tex.SetPixels32(px); tex.Apply();
                occluderTex.Add(tex);
                var spr = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0, 0, w, h), new Vector2(0f, 1f), ArenaPpu);
                spr.name = "Occluder";
                AddSprite(levelRoot, spr, ArenaToWorld(x0, yTop), 1f, Color.white, YOrder(ArenaToWorld(0, (bottom + 1) * MaskCell).y));
            }
        }

        void BuildArena()
        {
            AddSprite(levelRoot, arenaBg, Vector2.zero, 1f, Color.white, -30);
            walls.Clear();
            if (floorMask == null) foreach (var line in Level1WallsPx)
            {
                var w = new Vector2[line.Length];
                for (int i = 0; i < line.Length; i++) w[i] = ArenaToWorld(line[i]);
                walls.Add(w);
            }
            // obstacles: drawn as cut-outs sorted with the characters by where they touch the ground
            foreach (var o in arenaObstacles)
            {
                Vector2 baseW = ArenaToWorld(o.x + o.w * 0.5f, o.baseY);
                bool isCharger = o.name == "charger";
                float s = 1f;
                if(o.spr != null && !(isCharger && chargerFrames != null))
                {
                    float cx = o.x + o.w * 0.5f;
                    var spr = AddSprite(levelRoot, o.spr, ArenaToWorld(cx - o.w * 0.5f * s, o.baseY - (o.baseY - o.y) * s), s, Color.white, YOrder(baseW.y));
                    spr.name = o.name;
                }
                if (floorMask != null) continue;
                Rock rk;
                if (o.name.StartsWith("rock"))
                    rk = new Rock { c = ArenaToWorld(o.x + o.w * 0.5f, o.baseY - o.h * 0.35f), r = o.w * 0.42f / ArenaPpu };
                else if (o.name.StartsWith("tree"))
                    rk = new Rock { c = ArenaToWorld(o.x + o.w * 0.47f, o.baseY - 8f), r = 16f * s / ArenaPpu };
                else
                {
                    float depth = isCharger ? 40f : o.h > o.w ? o.h : 16f;   // upright posts use their whole height
                    float wpx=Mathf.Max(o.w,16f);
                    rk=new Rock { box=true, c=ArenaToWorld(o.x + o.w * 0.5f, o.baseY - depth * 0.5f), half=new Vector2(wpx * 0.5f, depth * 0.5f) / ArenaPpu };
                }
                rocks.Add(rk);
            }
            // The charger (home). It starts full, with the hedgehog plugged in.
            chargerSr=null;
            if (chargerFrames != null)
            {
                float baseY=socketPx.y + 32f;
                foreach(var o in arenaObstacles) if(o.name == "charger") baseY = o.baseY; 
                chargerSr = AddSprite(levelRoot, chargerFrames[20], ArenaToWorld(chargerTopLeftPx), 1f, Color.white, YOrder(ArenaToWorld(0, baseY).y));
                chMode = 2; chTimer = 0; 
            }
            {
                Vector2 chargerBase=socketPx + new Vector2(0, 30f); 
                foreach(var o in arenaObstacles) if(o.name == "charger") chargerBase = new Vector2(o.x + o.w*0.5f, o.baseY);
                homeCenter = Vector2.Lerp(ArenaHome, ArenaToWorld(chargerBase),0.5f);
                homeRing = AddSprite(levelRoot, ringSpr, homeCenter, HomeR * 2f, new Color(1f, 1f, 1f, 0.28f), -22);
                homeRing.transform.localScale = new Vector3(HomeR * 2f, HomeR * 2f * 0.6f, 1);   // flat: it lies on the ground
            }
            BuildOccluders();
            BuildNav();
            // the cut trail: starts empty, fills in where the hedgehog rolls
            if (shortGrassPx != null)
            {
                int tw = (int)ArenaW / TrailScale, th = (int)ArenaH / TrailScale;
                if (trailTex == null)
                {
                    trailTex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                    trailPx = new Color32[tw * th];
                }
                System.Array.Clear(trailPx, 0, trailPx.Length);
                trailTex.SetPixels32(trailPx); trailTex.Apply();
                var ts = UnityEngine.Sprite.Create(trailTex, new UnityEngine.Rect(0,0, tw, th), new Vector2(0.5f,0.5f), ArenaPpu / TrailScale);
                AddSprite(levelRoot, ts, Vector2.zero, 1f, Color.white, -25);
                lastTrailPos=new Vector2(float.MaxValue, 0);
            }
        }

        // Paint short grass into the trail mask around a ground spot. The mask only ever grows.
        void StampTrail(Vector2 worldPos)
        {
            if (trailPx == null || shortGrassPx == null) return; 
            int tw = (int)ArenaW / TrailScale, th = (int)ArenaH / TrailScale;
            float cx = (worldPos.x * ArenaPpu + ArenaW * 0.5f) / TrailScale;
            float cyTop=(ArenaH * 0.5f - worldPos.y * ArenaPpu) / TrailScale;   // from the top
            float rad = R*0.95f*ArenaPpu / TrailScale;
            float radY=rad * 0.6f;   // the ground is seen at a slant, so the trail is a flat oval
            int x0 = Mathf.Max(0, (int)(cx - rad)), x1 = Mathf.Min(tw - 1, (int)(cx + rad));
            int y0 = Mathf.Max(0, (int)(cyTop - radY)), y1 = Mathf.Min(th - 1, (int)(cyTop + radY));
            for(int yt=y0; yt <= y1; yt++)
            {
                float dy = (yt - cyTop) / radY;
                for(int x = x0; x <= x1; x++)
                {
                    float dx = (x - cx) / rad;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if(d >= 1f) continue;
                    byte a = (byte)(255f*Mathf.Clamp01((1f - d)*4f));   // soft edge
                    int ty = th - 1 - yt;                                    // texture rows go bottom-up
                    int i=ty * tw + x;
                    if (trailPx[i].a >= a) continue;
                    // Sample the short-grass tile at the same spot the tall-grass tile was drawn.
                    int bx = x*TrailScale, byTop = yt*TrailScale;
                    int sx = bx % shortGrassW, sy = shortGrassH - 1 - (byTop % shortGrassH);
                    var c = shortGrassPx[sy * shortGrassW + sx]; 
                    c.a=a;
                    trailPx[i] = c;
                    trailDirty = true;
                }
            }
        }

        void UpdateTrail()
        {
            if(!arena || trailTex == null) return;
            if(state == State.Rolling && hog.vel.sqrMagnitude > 0.04f)
            {
                // stamp along the path so fast rolls don't leave gaps
                float step = R * 0.5f;
                if(lastTrailPos.x == float.MaxValue) lastTrailPos = hog.pos;
                Vector2 d = hog.pos - lastTrailPos;
                int n = Mathf.Min(40, Mathf.CeilToInt(d.magnitude / step));
                for (int i = 1; i <= n; i++) StampTrail(Vector2.Lerp(lastTrailPos, hog.pos, i / (float)n));
                if (n == 0) StampTrail(hog.pos);
                lastTrailPos = hog.pos;
            }
            else lastTrailPos=new Vector2(float.MaxValue, 0);
            if (trailDirty) { trailTex.SetPixels32(trailPx); trailTex.Apply(); trailDirty = false; } 
        }

        void UpdateCharger(float dt)
        {
            if (chargerSr == null) return;
            chTimer += dt;
            int f;
            if (chMode == 0) f = (int)(chTimer * 4f) % 4;                        // idle blink
            else if (chMode == 1)
            {
                f = 4 + (int)(chTimer * 12f);                                           // plug reaches over, then charges
                if (f >= 20) { chMode = 2; chTimer = 0; f = 20; }
            }
            else f = 20 + (int)(chTimer*6f) % 4;                                     // full
            chargerSr.sprite = chargerFrames[f]; 
        }

        bool CollideWalls(ref Vector2 p, ref Vector2 v, float rad)
        {
            bool hit = false;
            foreach (var line in walls)
            {
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    Vector2 a = line[i], b = line[i + 1], ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    Vector2 off = p - (a + ab * t);
                    float d = off.magnitude;
                    if (d >= rad) continue;
                    Vector2 n = d > 1e-5f ? off / d : new Vector2(-ab.y, ab.x).normalized;
                    p += n*(rad - d);
                    float vn = Vector2.Dot(v, n);
                    if (vn < 0) { v -= 2f * vn * n; hit = true; }
                }
            }
            return hit;
        }

        // a pillar sticking out of the top cliff at x. sy stretches it (longer pillar), sx makes it wider
        Rock MakePillar(float x, float sy, float sx)
        {
            // the pillar's top face must line up with the top of the cliff, so its front face ends lower when stretched
            float frontY = halfH + CliffLipPx / EnvPpu - (PillarPivotY - PillarTopY) / EnvPpu * sy;
            float halfX = PillarHalfPx / EnvPpu * sx;
            return new Rock { box = true, pillar = true, sx = sx, sy = sy,
                              // the box reaches a bit past the cliff wall so there's never a gap to slip through
                              c = new Vector2(x, (frontY + halfH + 0.8f) * 0.5f), half = new Vector2(halfX, (halfH + 0.8f - frontY) * 0.5f) };
        }

        void SpawnGrass(System.Random rng)
        {
            grass.Clear();
            if (grassSway == null) return;
            float Rf(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            int n=18 + level;
            for(int i = 0; i < n; i++)
            {
                for(int attempt = 0; attempt < 50; attempt++)
                {
                    var p = new Vector2(Rf(-halfW + 0.6f, halfW - 0.6f), Rf(-halfH + 0.4f, halfH - 0.6f));
                    if((p - homeCenter).magnitude < HomeR + 0.6f) continue;
                    if(RockDistance(p) < 0.4f) continue;
                    if(arena && !MaskFree(p, 0.25f)) continue;   // only on open floor 
                    var g = new Grass { pos = p, kind = rng.Next(3), phase = Rf(0f, 8f) };
                    g.sr = AddSprite(levelRoot, grassSway[g.kind][0], p, Rf(0.85f, 1.25f), Color.white, YOrder(p.y));
                    if(rng.NextDouble() < 0.5) g.sr.flipX = true;
                    grass.Add(g);
                    break;
                }
            }
        }

        void SpawnGrassField(System.Random rng)
        {
            float Rf(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            const float StepX = 0.8f, StepY = 0.5f;
            int row = 0;
            for (float y = halfH - 0.2f; y > -halfH; y -= StepY, row++)
                for (float x = -halfW + (row % 2) * StepX * 0.5f; x < halfW; x += StepX)
                {
                    var p = new Vector2(x + Rf(-0.25f,0.25f), y + Rf(-0.15f,0.15f));
                    if(!MaskFree(p,0.2f)) continue;                        // only on open floor
                    if((p - startSpot).magnitude < R + 0.3f) continue;     // not on top of the parked hedgehog
                    var g = new Grass { pos = p, kind = rng.Next(3), phase = Rf(0f,8f) };
                    g.sr = AddSprite(levelRoot, grassSway[g.kind][0], p, Rf(0.8f, 1.15f), Color.white, YOrder(p.y));
                    if (rng.NextDouble() < 0.5) g.sr.flipX = true;
                    grass.Add(g);
                }
        }

        void UpdateGrass(float dt)
        {
            foreach (var g in grass)
            {
                g.t += dt;
                if (g.stage == 0) g.sr.sprite = grassSway[g.kind][(int)((Time.time + g.phase) * 8f) % 8];
                else if (g.stage == 1)
                {
                    int f = (int)(g.t * 14f);
                    if(f >= 4) { g.stage = 2; g.t = 0; }
                    else g.sr.sprite = grassCut[g.kind][f];
                }
                if(g.stage == 2) g.sr.sprite = grassShort[g.kind][(int)((Time.time + g.phase) * 6f) % 8];
            }
        }

        // the rolling hedgehog mows down tall grass: it gets cut shorter and stays short
        void CutGrass()
        {
            foreach(var g in grass)
            {
                if (g.stage != 0 || (g.pos - hog.pos).sqrMagnitude > (R + 0.35f) * (R + 0.35f)) continue;
                g.stage = 1; g.t = 0;
                if (grassBits != null && (!arena || UnityEngine.Random.value < 0.35f)) SprayBits(g.pos + Vector2.up*0.4f, grassBits, arena ? 2 : 4, 0.25f, 0.4f);   // the arena field is thick: fewer bits
            }
        }

        void DrawRock(Rock rk)
        {
            if (rk.pillar)
            {
                float frontY = rk.c.y - rk.half.y;
                var pl = AddSprite(levelRoot, envPillar, new Vector2(rk.c.x, frontY), 1f, Color.white, YOrder(frontY));
                pl.transform.localScale = new Vector3(rk.sx, rk.sy, 1);
                var sh = AddSprite(levelRoot, shadowSpr, new Vector2(rk.c.x + 0.2f, frontY), 1f, new Color(1, 1, 1, 0.6f), -20);
                sh.transform.localScale = new Vector3(rk.half.x * 2.6f, 0.7f, 1);
                return;
            } 
            if(rk.box)
            {
                Vector2 size = rk.half * 2f;
                AddRect(levelRoot, rk.c + new Vector2(0.25f, -0.32f), size + new Vector2(0.1f, 0.1f), new Color(0, 0, 0, 0.25f), -8);
                AddRect(levelRoot, rk.c, size + new Vector2(0.1f, 0.1f), new Color(0.18f, 0.11f, 0.06f), -7);
                AddRect(levelRoot, rk.c, size, new Color(0.47f, 0.32f, 0.20f), -6);
                AddRect(levelRoot, rk.c + new Vector2(0, 0.1f), size - new Vector2(0.22f, 0.38f), new Color(0.70f, 0.53f, 0.34f), -5);
                AddRect(levelRoot, rk.c + new Vector2(0, rk.half.y - 0.19f), new Vector2(size.x - 0.22f, 0.08f), new Color(0.82f, 0.67f, 0.45f), -4);
                var rng = new System.Random((int)(rk.c.x*100 + rk.c.y*7));
                for (int i=0; i < 4; i++)
                {
                    var p=rk.c + new Vector2(Mathf.Lerp(-rk.half.x + 0.3f, rk.half.x - 0.3f, (float)rng.NextDouble()),
                                               Mathf.Lerp(-rk.half.y + 0.35f, rk.half.y - 0.2f, (float)rng.NextDouble()));
                    AddSprite(levelRoot, dot, p, 0.15f, new Color(0.52f, 0.37f, 0.23f), -3);
                }
            }
            else
            {
                AddSprite(levelRoot, shadowSpr, rk.c + new Vector2(0.25f, -0.3f), rk.r * 2.6f, Color.white, -8);
                var b=AddSprite(levelRoot, boulderSpr, rk.c, rk.r * 2f, Color.white, -6);
                b.transform.rotation = Quaternion.Euler(0, 0, (rk.c.x * 37f) % 360f);
            }
        }

        float RockDistance(Vector2 p)
        {
            float best=float.MaxValue;
            foreach(var rk in rocks)
            { 
                float dd;
                if (rk.box)
                {
                    var cl = new Vector2(Mathf.Clamp(p.x, rk.c.x - rk.half.x, rk.c.x + rk.half.x), Mathf.Clamp(p.y, rk.c.y - rk.half.y, rk.c.y + rk.half.y));
                    dd = (p - cl).magnitude;
                }
                else dd = (p - rk.c).magnitude - rk.r;
                best = Mathf.Min(best, dd);
            }
            return best;
        }

        Animal MakeAnimal(bool isHog, Vector2 p, bool isHuman=false)
        { 
            var go = new GameObject(isHog ? "Hedgehog" : "Wolf");
            go.transform.SetParent(levelRoot, false);
            var a = new Animal { hog = isHog, t = go.transform, pos = p, phase = UnityEngine.Random.value*6f };
            var bodyGo = new GameObject("Sprite");
            bodyGo.transform.SetParent(go.transform, false);
            a.body = bodyGo.transform; 
            a.sr = bodyGo.AddComponent<SpriteRenderer>();
            a.sr.sprite=isHog ? hogStand : (wolfIdle != null ? wolfIdle[0] : wolfStand);
            a.ballTrash = UnityEngine.Random.value < 0.5f;
            a.sr.sortingOrder = 10;
            if (mat != null) a.sr.sharedMaterial = mat;
            a.shadow=AddSprite(levelRoot, shadowSpr, p,1.4f, Color.white,2);
            a.facing = isHog ? 0f : 180f;
            if(isHuman) { a.human = true; go.name = "Fixer"; BuildKitHuman(a); }
            else if (!isHog && cuteWolves != null && level >= 2 && level <= 3 && UnityEngine.Random.value < 0.3f)
            {
                a.cuteIdle=cuteWolves[UnityEngine.Random.Range(0, cuteWolves.Count)];
                a.sr.sprite = a.cuteIdle[0];
                a.robotParts = 1;
                go.name = "CuteWolf";
            }
            else if (!isHog && kitReady) BuildKitWolf(a);
            return a;
        }

        List<Sprite[]> cuteWolves; 
        void LoadCuteWolves()
        {
            var list = new List<Sprite[]>();
            foreach(var name in new[] { "1_big_head", "2_chubby", "3_puppy" })
            {
                var info = Resources.Load<TextAsset>("WolfCute/" + name + "/anim_info");
                if (info == null) continue;
                var n = info.text.Trim().Split(' '); 
                float F(int i) => float.Parse(n[i], System.Globalization.CultureInfo.InvariantCulture);
                var pivot = new Vector2(F(2) / F(0), 1f - GroundPx / F(1));   // stand on the feet line
                float ppu = F(4) / WolfLen;
                var frames=new List<Sprite>();
                for (int i = 0; i < 100; i++)
                {
                    var tex = Resources.Load<Texture2D>($"WolfCute/{name}/idle_{i:00}");
                    if(tex == null) break;
                    var s = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0,0, tex.width, tex.height), pivot, ppu);
                    s.name = $"cute_{name}_{i:00}";
                    frames.Add(s);
                }
                if (frames.Count > 0) list.Add(frames.ToArray());
            }
            cuteWolves = list.Count > 0 ? list : null;
        }
    }
}
