using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    // Hedgehog Pool. Pull back, let go, the hedgehog curls up and bounces around the junkyard.
    // The class is split over a few partial files: Story, Levels, Audio, Humans, Wolves, Visuals, Hud, Art. 
    public partial class HedgehogPoolGame : MonoBehaviour
    {
        [Header("Field (half size, world units)")]
        public float halfW = 12f;
        public float halfH = 6.5f;

        [Header("Shot")]
        [Tooltip("Speed of a full-power shot, units per second.")]
        public float maxShotSpeed=30f; 
        [Tooltip("How far you drag back (world units) for full power.")]
        public float maxPull = 4f;

        [Header("Physics")]
        public float rollingDecel = 2.0f;
        public float drag = 0.5f;
        [Tooltip("Speed kept after smashing through a wolf.")]
        [Range(0, 1)] public float wolfSmashKeep = 0.9f;

        const float R = 0.59f;        // hedgehog ball radius (about 88 px across in the 2048 px arenas)
        const float WolfR = 0.62f;     // wolf touch radius (around a short line along the wolf's body) 
        const float HumanR = 0.42f;    // fixer touch radius (people are thin)
        const float WolfHalfBody = 0.83f;   // half the length of that line: wolves are long, so the whole body counts
        const float WolfLen=2.9f;   // a standing wolf is this many units long (about 110 px tall in the arenas)
        const float GroundPx = 478f;  // feet line in every 940x560 character canvas
        const int FxLayer = 4000;      // flying bits, flashes and the stick draw over everything in the world
        //(60 steps per unit, so things a few pixels apart still sort correctly)
        int YOrder(float y) => 100 + Mathf.Clamp(Mathf.RoundToInt((halfH + 4f - y) * 60f), 0, 3800);
        // The hedgehog ball sits on the ground, so it's drawn one radius above its ground spot.
        float HogLift => envReady ? R : 0f;
        Vector2 HogVis => hog.pos + Vector2.up * HogLift;
        const float StandScale = 1.75f, CurlScale = 1.45f;
        const float StickLength = 7.5f;
        const float HomeRadius = 1.6f;

        // Level plan: teach one new thing at a time.
        // 4: fixers arrive (the only things that move).            5+: things slowly get more living.
        // the game has exactly 10 levels (one entry each); winning level 10 finishes the game
        const int LastLevel = 10;
        static readonly int[] LevelWolves   = { 1,2,3,3,4,4,5,5,6,6 };
        static readonly int[] LevelPillars  = { 1,1,2,2,2,3,3,3,3,3 };
        static readonly int[] LevelHumans   = { 0, 0, 0, 1, 1, 2, 2, 3, 3, 4 };
        // real (living) parts per wolf, out of 7, the same for every wolf on the level: legs from level 3,
        // then the tail, the head, and the body last. From level 8 they're fully alive
        static readonly int[] LevelRealParts = { 0,0,1,2,4,5,6,7,7,7 };
        static readonly int[] LevelShots    = { 6, 6, 6, 6, 6, 6, 6, 6, 6, 6 };   // includes the shot home
        const float WallBounce=0.88f;   // speed kept after bouncing off a wall or rock (it slows down, so bounces are harder to chain)
        bool GameDone => state == State.Won && level >= LastLevel;

        void NextAfterWin()
        {
            if (level >= LastLevel) { trashCleaned = 0; StartLevel(1); }
            else StartLevel(level + 1);
        } 

        enum State { Aim, Strike, Rolling, Returning, Won, Lost }

        class Animal
        {
            public bool hog;
            public Transform t, body;   // t: position + squash/stretch, body: the sprite (spins / flips)
            public SpriteRenderer sr, shadow;
            public Vector2 pos, vel;
            public bool alive = true, curled;
            public float punch, squash, spin, facing, phase, appear = 1f, curlT;
            public float transT;   // wolf: 0 = wolf, 1 = squashed into a trash box/ball 
            public bool ballTrash; // wolf: turns into a ball (else a box)
            // wolf built from the WolfKit parts (robot to real animal). null = old single-sprite wolf
            public Transform kitHead, kitTail, kitRoot;
            public float realness; // 0 = all robot, 1 = all real parts
            public int robotParts, realParts;
            public UnityEngine.Rendering.SortingGroup group;   // kit enemies: sorts all their layers together
            public Sprite[] cuteIdle;  // one of the cute robot wolves (Resources/WolfCute): idle loop only
            // human fixers
            public bool human;
            public Transform kitArmN, kitArmF, kitLegN, kitLegF;
            public Vector2 runDir;
            public float walkT, fixT;
            public Animal fixTarget;   // fixer: the smashed wolf it's going to fix
            public Animal fixer;       // smashed wolf: who's coming to fix it
            public bool fixing;            // fixer: kneeling and putting the wreck back together
            public List<WreckPiece> wreck; // smashed kit enemy: its own parts, lying where they flew
            public List<WreckPiece> fixQueue;
            public List<Vector2> path; public int pathI; public float replanT;   // fixer: the way around walls
            public bool fixLeft;       // fixer: kneels on the left side of the wreck (when the right side is blocked)
        }

        class Rock { public bool box, pillar; public Vector2 c, half; public float r, sx, sy; }

        class Grass
        {
            public SpriteRenderer sr; public Vector2 pos;
            public int kind, stage;   // stage: 0 tall, 1 being cut, 2 short (stays short)
            public float t, phase;
        }
        readonly List<Grass> grass = new List<Grass>();

        class Fx
        {
            public Transform t; public SpriteRenderer sr;
            public Vector2 v; public float life, max, spin, size;
            public bool stainAtEnd, grow, shrink;
            public float startAlpha = 0.9f; 
        }

        Camera cam;
        Material mat;
        Sprite square, dot, shadowSpr, boulderSpr, tuftSpr, groundSpr, hogStand, hogCurl, wolfStand;
        Sprite[] hogIdle, hogCurlAnim;     // idle breathing loop + curl-into-a-ball frames
        Sprite[] wolfIdle, wolfBox, wolfBall;   // scrap-metal wolf: robot idle, transform into trash box / ball
        Sprite[] splatSpr;
        Sprite ringSpr, starSpr;
        SpriteRenderer homeRing;
        // In the arenas, home is a fair-sized circle around the charger: any side, even while still rolling.
        float HomeR => arena ? 175f / ArenaPpu : HomeRadius;
        bool AtHome
        {
            get
            {
                // the ring is drawn flat (squashed up-down), so the home area is the same flat oval
                Vector2 d = hog.pos - homeCenter;
                if(arena || envReady) d.y /= 0.6f;
                return d.magnitude <= HomeR;
            }
        }
        SpriteRenderer worldHomeRing;
        Vector2 homeCenter;      // middle of the home area (the charger in the arenas, the nest in the junk world)
        bool leftHomeThisShot;   // the hedgehog has to leave the charger area before it can dock again
        Transform world, levelRoot, stick;
        readonly List<SpriteRenderer> stickParts = new List<SpriteRenderer>();
        readonly List<Animal> wolves = new List<Animal>();
        readonly List<Rock> rocks = new List<Rock>();
        readonly List<Fx> fx = new List<Fx>();
        Animal hog;

        State state;
        int level=1, shotsLeft, shotsMax, wolvesTotal, humansTotal;   // wolvesTotal counts every enemy (wolves + fixers)
        bool dragging;
        Vector2 dragStart, pull, aimDir = Vector2.right, startSpot, retFrom, returnTo;
        float returnT, retDur, toastT, strikeT, strikeFromGap, stickA, shake;
        // Juice: freeze frames on kills, camera zoom punch, white screen flash, speed-trail timer.
        float hitStop, zoomPunch, screenFlash, trailTimer;
        string toast;

        GUIStyle hud, big, small, btn;
        Texture2D panelTex;

        int WolvesLeft { get { int n=0; foreach (var w in wolves) if (w.alive) n++; return n; } }

        // ------------------------------------------------------------------ setup

        //so you never get an empty screen 
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindAnyObjectByType<HedgehogPoolGame>() == null)
                new GameObject("Hedgehog Pool").AddComponent<HedgehogPoolGame>();
        }

        void Start()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var go=new GameObject("Main Camera") { tag = "MainCamera" };
                cam=go.AddComponent<Camera>();
                go.transform.position = new Vector3(0, 0, -10);
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.22f,0.15f,0.10f);

            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if(sh != null) mat = new Material(sh);

            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            StartMusic();

            BuildSprites();
            startSpot = new Vector2(-halfW * 0.65f, envReady ? 1.5f : 0f);
            // bigger wolves and fixers need a roomier field: zoom the junk world out a little
            if (envReady) { halfW *= 1.25f; halfH *= 1.25f; startSpot = new Vector2(-halfW*0.65f, 1.5f); }
            baseHalfW = halfW; baseHalfH = halfH; baseStart = startSpot;   // the arena level swaps these out
            BuildWorld();
            BuildStick();
            StartLevel(1); 
            // Cutscene 1: the Foreman gives the orders before level 1 (once per run), right there in the level.
            StartTalk(Talk1());
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime,1f / 30f);
            if (InCutscene) { UpdateCutscene(dt); return; }   // the game waits while a cutscene plays
            if (InTalk)
            {
                // a talk scene in the level: everything idles, nothing can be shot
                UpdateTalk(dt);
                FitCamera(dt);
                if (grass.Count > 0) UpdateGrass(dt);
                UpdateCharger(dt);
                UpdateVisuals(dt);
                UpdateStick(dt);
                UpdateFx(dt);
                return;
            }
            UpdateAfterTalk(dt);
            FitCamera(dt);
            HandleInput();

            bool frozen = hitStop > 0f;
            if (frozen) hitStop -= dt;
            zoomPunch = Mathf.MoveTowards(zoomPunch, 0, dt * 4f);
            screenFlash = Mathf.MoveTowards(screenFlash,0, dt * 5f);

            if (!frozen) switch (state)
            {
                case State.Strike:
                    strikeT += dt / 0.07f;
                    if (strikeT >= 1f)
                    {
                        float power = pull.magnitude / maxPull;
                        hog.vel = aimDir * power * maxShotSpeed;
                        PlaySfx("shot", 0.5f + 0.5f * power);
                        hog.punch=1f;
                        hog.squash = 1f;
                        shake = Mathf.Max(shake, 0.06f + 0.2f*power);
                        zoomPunch = Mathf.Max(zoomPunch,0.6f * power);
                        hitStop = 0.03f + 0.04f * power;
                        Dust(hog.pos - aimDir * R, 5 + Mathf.RoundToInt(8 * power), -aimDir);
                        shotsLeft--;
                        bounces = 0;
                        killsThisShot = 0;
                        state = State.Rolling;
                        leftHomeThisShot = false;
                        if (chargerSr != null) { chMode = 0; chTimer = 0; }   // unplugged: back to idle blinking 
                    }
                    break;
                case State.Rolling:
                    Simulate(dt);
                    //speed trail: fading ghost copies behind a fast hedgehog
                    trailTimer -= dt;
                    if (trailTimer <= 0f && hog.vel.magnitude > 7f)
                    {
                        trailTimer = 0.025f;
                        bool an = hogCurlAnim != null;
                        var ghost = AddSprite(levelRoot, an ? hogCurlAnim[hogCurlAnim.Length - 1] : hogCurl, HogVis, an ? 1f : CurlScale, new Color(1f,0.92f,0.75f,0.35f), FxLayer - 2);
                        ghost.transform.rotation = hog.body.rotation;
                        fx.Add(new Fx { t = ghost.transform, sr = ghost, max = 0.18f, size = CurlScale, shrink = true, startAlpha = 0.35f });
                    }
                    // The hedgehog stays where it stops; the next shot is taken from there.
                    // Rolling into the charger's circle docks it right away (once the wolves are down, or when it's slowing down).
                    if (arena && !AtHome) leftHomeThisShot = true;
                    if (hog.vel.sqrMagnitude < 0.0025f) EndShot();
                    else if(arena && leftHomeThisShot && AtHome && (WolvesLeft == 0 || hog.vel.magnitude < 4f)) EndShot();
                    break;
                case State.Returning:
                    returnT += dt / retDur;
                    hog.pos = Vector2.Lerp(retFrom, returnTo, Mathf.SmoothStep(0, 1, Mathf.Clamp01(returnT)));
                    if (returnT >= 1f) FinishReturn();
                    break; 
            }

            if(!frozen && state != State.Won && state != State.Lost) UpdateHumans(dt);
            foreach (var w in wolves) UpdateWreck(w, dt);
            cntPop = Mathf.MoveTowards(cntPop, 0, dt * 3f);
            if (grass.Count > 0) UpdateGrass(dt);
            UpdateTrail();
            UpdateCharger(dt);

            UpdateVisuals(dt);
            UpdateStick(dt);
            UpdateFx(dt);
            if (toastT > 0) toastT -= dt;
            for(int i=popups.Count - 1; i >= 0; i--)
            {
                popups[i].t += dt;
                popups[i].pos += Vector2.up * 1.2f * dt;
                if(popups[i].t > 0.9f) popups.RemoveAt(i);
            }

            // The home circle pulses green once every wolf is gone.
            if (WolvesLeft == 0)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
                homeRing.color = new Color(0.55f, 1f, 0.45f, 0.6f + 0.4f*k);
                float sc = HomeR * 2f * (1f + 0.06f * k);
                homeRing.transform.localScale = new Vector3(sc, arena || envReady ? sc*0.6f : sc,1); 
            }
            else
            {
                homeRing.color = new Color(1f, 1f, 1f, arena ? 0.28f : 0.55f);
                homeRing.transform.localScale = new Vector3(HomeR * 2f, arena || envReady ? HomeR * 2f * 0.6f : HomeR * 2f, 1);
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame) StartLevel(level);
                bool go = kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
                if (state == State.Won && go) NextAfterWin();
                else if (state == State.Lost && go) StartLevel(level);
            }
        }

        void FitCamera(float dt)
        {
            float aspect = Mathf.Max(0.3f, cam.aspect);
            float needH = 2 * (halfH + 1.5f) + 3.0f;   // room for the HUD above and the hint below
            float needW=2 * (halfW + 1.5f) + 0.5f;
            float camY = 0.5f;
            if (arena)
            {
                //The arena picture is the whole screen. 
                needH = 2 * halfH;
                needW = 2 * halfW;
                camY = 0f;
            }
            else if(envReady)
            {
                float top = halfH + 4.0f, bottom = -halfH - 1.2f;
                needH = top - bottom;
                needW = 2 * halfW + 0.2f;
                camY = (top + bottom) * 0.5f;
            }
            cam.orthographicSize = Mathf.Max(needH / 2f, needW / (2f * aspect)) * (1f - 0.045f * zoomPunch);
            float blend = Mathf.SmoothStep(0f,1f, camBlend);
            Vector2 camXY = new Vector2(0f, camY);
            if (blend > 0f)
            { 
                float full = cam.orthographicSize;
                cam.orthographicSize = Mathf.Lerp(full, camFocusSize, blend);
                //keep the view inside the level picture
                float hh = cam.orthographicSize, hw = hh * aspect;
                Vector2 f = new Vector2(Mathf.Clamp(camFocus.x,-halfW + hw, halfW - hw), Mathf.Clamp(camFocus.y,-halfH + hh, halfH - hh));
                if (hw >= halfW) f.x = 0f;
                if (hh >= halfH) f.y = camY;
                camXY = Vector2.Lerp(camXY, f, blend);
                camY = camXY.y;
            }
            shake = Mathf.MoveTowards(shake, 0, dt*1.2f);
            float tt = Time.unscaledTime*38f;
            float amp = shake * shake * 6f + shake * 1.2f;
            Vector2 jitter = new Vector2(Mathf.PerlinNoise(tt, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, tt) - 0.5f) * 2f * amp;
            cam.transform.position=new Vector3(camXY.x + jitter.x, camY + jitter.y, -10);
            cam.transform.rotation = Quaternion.Euler(0, 0, (Mathf.PerlinNoise(tt * 0.7f, 5f) - 0.5f) * 6f * shake);
        }

        void HandleInput()
        {
            var ptr = Pointer.current;
            if (ptr == null) return;
            if (state != State.Aim) { dragging = false; return; }

            Vector2 wp = cam.ScreenToWorldPoint(ptr.position.ReadValue());

            if (!dragging)
            {
                //The stick hovers on the pointer's side of the hedgehog, ready to hit toward it.
                Vector2 toHog = HogVis - wp;
                if (toHog.magnitude > 0.3f) aimDir = toHog.normalized;
                if (ptr.press.wasPressedThisFrame) { dragging = true; dragStart = wp; pull = Vector2.zero; pullTick = 0; PlaySfx("transform", 0.15f); } 
                return;
            }

            Vector2 raw=dragStart - wp;
            // pulling straight back along the stick is what sets power. Sideways movement turns the stick
            if (raw.magnitude > 0.25f) aimDir = raw.normalized;
            pull = Vector2.ClampMagnitude(raw, maxPull);
            int tick = Mathf.FloorToInt(pull.magnitude / maxPull*4f);   // SFX: clank once per quarter of pull
            if(tick != pullTick) { if(tick > pullTick) PlaySfx("pull", 0.07f + 0.02f * tick); pullTick = tick; }

            if (ptr.press.wasReleasedThisFrame || !ptr.press.isPressed)
            {
                dragging = false;
                if (pull.magnitude / maxPull > 0.06f)
                {
                    strikeFromGap = StickGap();
                    strikeT = 0;
                    state=State.Strike;
                }
                else pull = Vector2.zero;
            }
        }

        float StickGap() => R + 0.12f + (dragging || state == State.Aim ? pull.magnitude * 0.7f : 0f);

        void Simulate(float dt)
        { 
            const int steps = 10;
            float h = dt / steps;
            for (int s = 0; s < steps; s++) 
            {
                hog.pos += hog.vel * h;

                // Cliff walls around the edge.
                bool hitWall = false; 
                if(hog.pos.x > halfW - R)  { hog.pos.x = halfW - R;  if(hog.vel.x > 0) { hog.vel.x = -hog.vel.x; hitWall = true; } }
                if (hog.pos.x < -halfW + R) { hog.pos.x=-halfW + R; if (hog.vel.x < 0) { hog.vel.x=-hog.vel.x; hitWall=true; } }
                if (hog.pos.y > halfH - R)  { hog.pos.y = halfH - R;  if (hog.vel.y > 0) { hog.vel.y = -hog.vel.y; hitWall = true; } }
                if (hog.pos.y < -halfH + R) { hog.pos.y = -halfH + R; if (hog.vel.y < 0) { hog.vel.y = -hog.vel.y; hitWall = true; } }

                foreach (var rk in rocks)
                {
                    Vector2 n; float pen;
                    if (rk.box)
                    {
                        var min = rk.c - rk.half; var max = rk.c + rk.half;
                        var cl = new Vector2(Mathf.Clamp(hog.pos.x, min.x, max.x), Mathf.Clamp(hog.pos.y, min.y, max.y));
                        Vector2 off = hog.pos - cl;
                        float dist=off.magnitude;
                        if (dist >= R) continue;
                        if (dist > 1e-5f) { n = off / dist; pen = R - dist; }
                        else
                        {
                            //Centre ended up inside the box: push out along the shallowest side.
                            float l = hog.pos.x - min.x, r = max.x - hog.pos.x, b = hog.pos.y - min.y, t = max.y - hog.pos.y;
                            float m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(b, t));
                            n = m == l ? Vector2.left : m == r ? Vector2.right : m == b ? Vector2.down : Vector2.up;
                            pen=m + R;
                        }
                    }
                    else
                    {
                        Vector2 off = hog.pos - rk.c;
                        float dist = off.magnitude;
                        if (dist >= R + rk.r || dist < 1e-5f) continue;
                        n=off / dist; pen=R + rk.r - dist;
                    }
                    hog.pos += n * pen;
                    float vn = Vector2.Dot(hog.vel, n);
                    if (vn < 0) { hog.vel -= 2f * vn * n; hitWall = true; }
                }
                if (arena && CollideWalls(ref hog.pos, ref hog.vel, R)) hitWall = true;
                if (arena && CollideMask(ref hog.pos, ref hog.vel, R)) hitWall = true;
                if (hitWall) Bounce();

                foreach(var w in wolves)
                {
                    if (!w.alive) continue;
                    float halfBody = w.human || !envReady ? 0f : WolfHalfBody;
                    float hitR = w.human ? HumanR : WolfR;
                    var near = new Vector2(Mathf.Clamp(hog.pos.x, w.pos.x - halfBody, w.pos.x + halfBody), w.pos.y);
                    if ((near - hog.pos).magnitude < R + hitR) Explode(w);
                }
                CutGrass();
            }

            float sp = hog.vel.magnitude;
            if (sp > 1e-4f)
            {
                float ns = Mathf.Max(0, sp - rollingDecel * dt) * Mathf.Exp(-drag * dt);
                if (ns < 0.05f) ns = 0;
                hog.vel *= ns / sp;
            }
            else hog.vel = Vector2.zero;
        }

        void Bounce()
        {
            float sp = hog.vel.magnitude;
            if (sp < 1.5f) return;   // just rolling along a wall, not a real bounce
            hog.vel *= WallBounce;   // a bounce costs speed
            float hard=Mathf.Clamp01(sp / maxShotSpeed);
            hog.punch = 0.8f;
            hog.squash = 1f;
            shake = Mathf.Max(shake, 0.06f + 0.14f * hard);
            zoomPunch = Mathf.Max(zoomPunch, 0.3f * hard);
            if (hard > 0.5f) hitStop=Mathf.Max(hitStop, 0.02f);
            Dust(hog.pos,6 + Mathf.RoundToInt(6 * hard), Vector2.zero);
            bounces++;
            PlaySfx("clunk", 2.0f + 1.0f * hard);
            popups.Add(new Popup { pos = hog.pos + Vector2.up * 0.9f, text = bounces >= 2 ? "BOING x" + bounces : "BOING!", t = 0, color = new Color(1f, 0.95f, 0.6f) });
        }

        class Popup { public Vector2 pos; public string text; public float t; public Color color; }
        readonly List<Popup> popups = new List<Popup>();
        int bounces, killsThisShot, lastShotBounces;
        //0 bounces home = 1 star, 1 bounce = 2, 2 or more = 3 (enemy hits don't count)
        int Stars => Mathf.Min(lastShotBounces + 1, 3);

        void EndShot()
        {
            hog.vel = Vector2.zero;
            lastShotBounces = bounces;
            // Arena: stopping near the charger snaps the hedgehog onto it, and it plugs in.
            if (arena && AtHome && (hog.pos - startSpot).sqrMagnitude > 0.0001f)
            {
                BeginReturn();
                if(chargerSr != null) { chMode = 1; chTimer = 0; }
                return; 
            }
            if (arena && AtHome && chargerSr != null && chMode == 0) { chMode=1; chTimer=0; }
            returnTo = hog.pos;
            FinishReturn();
        }

        void Explode(Animal w)
        {
            killsThisShot++;
            w.alive = false;
            if (w.human) StopFix(w);   // smashed mid-fix: the wolf stays down
            w.fixer = null;
            trashCleaned++;
            cntPop = 1f;
            BreakIntoPieces(w);   // its own parts fly off and lie around (a fixer can put them back)
            w.t.gameObject.SetActive(false);
            w.shadow.gameObject.SetActive(false);
            hog.vel *= wolfSmashKeep;
            shake = Mathf.Max(shake, 0.32f);
            hitStop = Mathf.Max(hitStop, 0.07f);
            zoomPunch=1f;
            screenFlash = Mathf.Max(screenFlash, 0.5f);
            hog.punch = 1f;
            hog.squash=1f;
            // The other wolves flinch.
            foreach (var o in wolves) if (o.alive) o.punch = 0.7f;

            var blood = new Color(0.62f, 0.03f, 0.04f); 
            var darkBlood=new Color(0.38f, 0.01f, 0.02f);

            //what it's made of decides what flies out: scrap bits for robot parts, the rest for living parts
            bool oldArt = w.kitRoot == null && w.cuteIdle == null;
            int parts = Mathf.Max(1, w.robotParts + w.realParts);
            float realFrac = oldArt ? 1f : w.realParts / (float)parts;
            float robotFrac = oldArt ? 0f : w.robotParts / (float)parts;
            // SFX: death = one loud burst, a pile of metal chunks knocked over (same for every enemy).
            PlaySfx("clank", 2.5f);
            var oil=new Color(0.13f,0.12f,0.12f);

            // Big splat on the ground that stays for the rest of the level (oil for robots).
            var splat = AddSprite(levelRoot, splatSpr[UnityEngine.Random.Range(0, splatSpr.Length)], w.pos, 0.1f, realFrac > 0f ? darkBlood : oil, -2);
            splat.transform.rotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));
            fx.Add(new Fx { t = splat.transform, sr = splat, life = 0, max = 0.15f, size = UnityEngine.Random.Range(2.1f, 2.7f), grow = true });
            // Part robot, part alive: some oil AND some blood. The puddles and drops are split by how much of each it was.
            if (!oldArt && w.realParts > 0 && w.robotParts > 0)
            {
                var oilSplat = AddSprite(levelRoot, splatSpr[UnityEngine.Random.Range(0, splatSpr.Length)], w.pos + new Vector2(UnityEngine.Random.Range(-0.6f,0.6f), UnityEngine.Random.Range(-0.2f,0.2f)),0.1f, oil,-2);
                oilSplat.transform.rotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));
                fx.Add(new Fx { t=oilSplat.transform, sr=oilSplat, life=0, max=0.15f, size=1.0f + 1.4f * robotFrac, grow=true });
                splat.color = new Color(darkBlood.r, darkBlood.g, darkBlood.b,0.55f + 0.45f * realFrac);   // less blood when it's mostly robot
                int oilDrops = Mathf.RoundToInt(24*robotFrac);
                for(int i = 0; i < oilDrops; i++)
                {
                    float a = UnityEngine.Random.value * Mathf.PI * 2;
                    var sr = AddSprite(levelRoot, dot, w.pos, 0.2f, Color.Lerp(oil, new Color(0.25f, 0.22f, 0.3f), UnityEngine.Random.value), FxLayer + 35);
                    fx.Add(new Fx
                    {
                        t = sr.transform, sr = sr,
                        v=new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(3f, 11f) + hog.vel * 0.15f,
                        life = 0, max = UnityEngine.Random.Range(0.25f, 0.6f), 
                        size = UnityEngine.Random.Range(0.12f,0.3f), stainAtEnd = true
                    });
                }
            }

            var flash = AddSprite(levelRoot, dot, w.pos, 0.5f, new Color(1f, 0.85f, 0.8f, 0.9f), FxLayer + 40);
            fx.Add(new Fx { t = flash.transform, sr = flash, life = 0, max = 0.18f, size = 3.0f });

            if (!oldArt)
            {
                SprayBits(w.pos + Vector2.up * 0.55f, bitsRobot, Mathf.RoundToInt(16 * robotFrac), 0.3f, 0.55f);
                if(w.realParts > 0) SprayBits(w.pos + Vector2.up * 0.55f, w.human ? bitsHuman : bitsWolf,2 + Mathf.RoundToInt(10 * realFrac),0.3f,0.5f);
            }

            //blood droplets that fly out and leave drops where they land
            int drops = Mathf.RoundToInt(34*realFrac);
            for (int i = 0; i < drops; i++)
            { 
                float a = UnityEngine.Random.value * Mathf.PI * 2;
                var sr = AddSprite(levelRoot, dot, w.pos,0.2f, Color.Lerp(blood, darkBlood, UnityEngine.Random.value), FxLayer + 35);
                fx.Add(new Fx 
                {
                    t = sr.transform, sr = sr,
                    v = new Vector2(Mathf.Cos(a), Mathf.Sin(a))*UnityEngine.Random.Range(3f, 13f) + hog.vel*0.15f,
                    life = 0, max = UnityEngine.Random.Range(0.25f,0.6f),
                    size = UnityEngine.Random.Range(0.12f, 0.32f), stainAtEnd = true
                });
            }
            // Bits of grey fur (old single-sprite wolf only; kit enemies use the SmashBits art).
            for (int i=0; i < (oldArt ? 10 : 0); i++)
            {
                float a=UnityEngine.Random.value * Mathf.PI * 2;
                var sr=AddSprite(levelRoot, square, w.pos, 0.2f, i % 2 == 0 ? new Color(0.5f, 0.54f, 0.6f) : new Color(0.72f, 0.1f, 0.1f), FxLayer + 36);
                fx.Add(new Fx
                {
                    t = sr.transform, sr = sr,
                    v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(4f,10f),
                    life = 0, max = UnityEngine.Random.Range(0.4f, 0.8f),
                    spin = UnityEngine.Random.Range(-720f, 720f), size = UnityEngine.Random.Range(0.15f, 0.3f), stainAtEnd = true
                });
            }

            int left = WolvesLeft;
            ShowToast(left == 0 ? "Last wolf splattered! Now get back home" : "SPLAT! " + left + " to go"); 
        }

        void BeginReturn()
        { 
            hog.vel = Vector2.zero;
            retFrom=hog.pos;
            returnTo = startSpot;
            retDur = Mathf.Clamp((returnTo - retFrom).magnitude / 14f, 0.35f, 1.0f);
            returnT = 0;
            state = State.Returning;
        } 

        void FinishReturn()
        {
            hog.pos=returnTo;
            hog.punch = 1f;
            pull = Vector2.zero; 
            // success = every wolf gone AND the hedgehog stopped back home
            if (WolvesLeft == 0 && AtHome)
            {
                state=State.Won;
                celebrate();
                PlaySfx("win");
                // Cutscene 3 after the last level: zoom out to the whole planet, then the three last pictures
                //(the first two go on by themselves after a second, the last one waits for a click).
                if (level >= LastLevel)
                {
                    var zoom = new string[30];
                    for(int i = 0; i < zoom.Length; i++) zoom[i] = $"cs3_zoom_{i:00}";
                    PlayCutscene(new[] { "cs3_end_1", "cs3_end_2", "cs3_end_3" }, zoom,12f,1.1f, null);
                    csEndButton = InCutscene; 
                }
            }
            else if (shotsLeft <= 0) { state=State.Lost; PlaySfx("lose"); }
            else
            {
                state=State.Aim;
                if (WolvesLeft == 0) ShowToast("All wolves down! Now roll back home");
            }
        }
    }
}
