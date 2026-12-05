using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    public partial class HedgehogPoolGame
    {
        // ------------------------------------------------------------------ human fixers (Resources/HumanKit)
        // Same idea as the wolf kit: 6 layers on a 940x560 canvas, robot parts early, random real parts later.
        static readonly string[] HumanLayers = { "arm_far", "leg_far", "torso", "leg_near", "arm_near", "head" };
        static readonly Dictionary<string, string[]> HumanVariants = new Dictionary<string, string[]>
        {
            { "arm_far",  new[] { "h1a", "h4", "h5" } },
            { "leg_far",  new[] { "h4_h2a", "h5_h5", "h1a_h1a", "h3a_h2b", "h4_h5", "h1a_h2a" } },
            { "torso",    new[] { "h1a", "h3a", "h3b", "h4", "h5" } },
            { "leg_near", new[] { "h4_h2a", "h5_h5", "h1a_h1a", "h3a_h2b", "h4_h5", "h1a_h2a" } },
            { "arm_near", new[] { "h1a", "h4", "h5" } },
            { "head",     new[] { "h1a", "h1b", "h3b" } },
        };
        static readonly Dictionary<string, Vector2> HumanPivots = new Dictionary<string, Vector2>
        { 
            { "head", new Vector2(462, 166) }, { "arm_near", new Vector2(460, 188) }, { "arm_far", new Vector2(478, 188) }, 
            { "leg_near", new Vector2(462,300) }, { "leg_far", new Vector2(482,300) },
        };
        static readonly Vector2 HumanRootPivot=new Vector2(465f, GroundPx);   // between the person's feet
        bool humanReady;

        void BuildKitHuman(Animal a)
        {
            a.realness = RollRealness();
            var root = NewKitRoot(a); 
            for (int i = 0; i < HumanLayers.Length; i++)
            {
                string slot = HumanLayers[i];
                string v = "robot";
                // same order as the wolves: legs first, then arms, body, and the head last
                int humanReal = Mathf.RoundToInt(levelRealParts*HumanRealOrder.Length / (float)WolfRealOrder.Length);
                if (System.Array.IndexOf(HumanRealOrder, slot) < humanReal) { var list = HumanVariants[slot]; v = list[UnityEngine.Random.Range(0, list.Length)]; }
                Vector2 pv = HumanPivots.TryGetValue(slot, out var p) ? p : HumanRootPivot;
                var spr = KitSprite("HumanKit", slot, v, pv) ?? KitSprite("HumanKit", slot, v = "robot", pv);
                if (v == "robot") a.robotParts++; else a.realParts++;
                var tr=AddKitLayer(root, slot, spr, pv, HumanRootPivot, i); 
                if (slot == "head") a.kitHead = tr;
                else if (slot == "arm_near") a.kitArmN = tr;
                else if (slot == "arm_far") a.kitArmF = tr;
                else if (slot == "leg_near") a.kitLegN = tr;
                else if(slot == "leg_far") a.kitLegF = tr;
            }
        }

        void AnimateKitHuman(Animal a, float dt)
        {
            if (!a.alive) return;
            if (a.fixing)
            {
                // Kneeling: lower down, knees bent, the near arm working, head bent over the wolf.
                a.walkT += dt * (a.realness < 0.5f ? 10f : 12f);
                float work = Mathf.Sin(a.walkT);
                if (a.realness < 0.5f) work = Mathf.Round(work * 2f) / 2f;   // robot fixers work in jerky steps
                if (a.kitLegN != null) a.kitLegN.localRotation = Quaternion.Euler(0, 0, -55f);
                if (a.kitLegF != null) a.kitLegF.localRotation = Quaternion.Euler(0,0,40f);
                if (a.kitArmN != null) a.kitArmN.localRotation = Quaternion.Euler(0,0,-75f + 30f * work);
                if (a.kitArmF != null) a.kitArmF.localRotation = Quaternion.Euler(0, 0, -50f - 15f * work);
                if (a.kitHead != null) a.kitHead.localRotation = Quaternion.Euler(0,0,14f);
                a.kitRoot.localPosition = new Vector3(0, -0.28f * HumanScale, 0);
                a.kitRoot.localScale = new Vector3(HumanScale, HumanScale * 0.92f, 1f);
                return;
            }
            bool running = a.runDir.sqrMagnitude > 0.01f;
            a.walkT += dt * (running ? 9f : 2.2f);
            float sw = Mathf.Sin(a.walkT);
            // Robots move in stiff steps, living ones move smoothly.
            if (a.realness < 0.5f) sw = Mathf.Round(sw * 2f) / 2f;
            float legs = running ? 28f * sw : 0f;
            float arms = running ? 32f * sw : 5f * sw; 
            float scared = a.transT;
            if(a.kitLegN != null) a.kitLegN.localRotation = Quaternion.Euler(0,0, legs);
            if (a.kitLegF != null) a.kitLegF.localRotation = Quaternion.Euler(0,0,-legs);
            if (a.kitArmN != null) a.kitArmN.localRotation=Quaternion.Euler(0, 0, Mathf.Lerp(-arms, -60f, scared));
            if (a.kitArmF != null) a.kitArmF.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(arms, -60f, scared));
            if (a.kitHead != null) a.kitHead.localRotation = Quaternion.Euler(0, 0, running ? 3f : 2f*Mathf.Sin(a.walkT*0.5f));
            float bounce = running ? Mathf.Abs(Mathf.Sin(a.walkT)) * 0.06f : 0f;
            a.kitRoot.localPosition = new Vector3(0, bounce * HumanScale,0);
            a.kitRoot.localScale=new Vector3(HumanScale, HumanScale * (1f - 0.08f * scared), 1f);
        }

        // ------------------------------------------------------------------ fixing
        // a living fixer runs to a smashed living wolf, kneels and puts it back together (Resources/FixAnim)
        // smash the fixer first and the wolf stays down
        Sprite[] fixFrames;
        static readonly Vector2 FixPivotPx = new Vector2(290f, GroundPx);   // where the wolf stands in the fixing frames
        // the fixer kneels just past one end of the (long) wolf, a touch in front of it
        Vector2 FixSpot(Animal wreck, bool left = false) => wreck.pos + new Vector2((left ? -1f : 1f) * (WolfLen * 0.5f + 0.35f), -0.12f);

        // ---- path-finding for the fixers: a coarse grid of walkable floor, searched breadth-first.
        const int NavCell=16;    // background pixels per grid cell
        const float NavR = 0.35f;  // how much room a fixer needs
        bool[] navOk; int navW, navH;

        void BuildNav()
        {
            navOk = null;
            if (!arena || floorMask == null) return;
            navW=(int)ArenaW / NavCell; navH=(int)ArenaH / NavCell; 
            navOk = new bool[navW * navH];
            for (int y = 0; y < navH; y++)
                for (int x = 0; x < navW; x++)
                    navOk[y*navW + x] = MaskFree(NavCenter(x, y), NavR);
        }

        Vector2 NavCenter(int x, int y) => ArenaToWorld((x + 0.5f) * NavCell, (y + 0.5f) * NavCell);

        int NavIndex(Vector2 p)
        {
            int x = (int)((p.x * ArenaPpu + ArenaW * 0.5f) / NavCell), y = (int)((ArenaH * 0.5f - p.y * ArenaPpu) / NavCell);
            if (x < 0 || y < 0 || x >= navW || y >= navH) return -1;
            return y * navW + x; 
        }

        bool NavWalkable(Vector2 p) { int i = NavIndex(p); return i >= 0 && navOk[i]; }

        // the closest walkable cell to a spot (searching outward ring by ring)
        int NavNearest(Vector2 p)
        {
            int i = NavIndex(p);
            if (i >= 0 && navOk[i]) return i;
            int cx = Mathf.Clamp((int)((p.x*ArenaPpu + ArenaW*0.5f) / NavCell),0, navW - 1);
            int cy = Mathf.Clamp((int)((ArenaH*0.5f - p.y*ArenaPpu) / NavCell), 0, navH - 1);
            for (int r = 1; r < 12; r++)
            { 
                int best = -1; float bd = float.MaxValue;
                for (int y = cy - r; y <= cy + r; y++)
                    for (int x=cx - r; x <= cx + r; x++)
                    {
                        if(x < 0 || y < 0 || x >= navW || y >= navH || !navOk[y*navW + x]) continue;
                        float d = (NavCenter(x, y) - p).sqrMagnitude;
                        if (d < bd) { bd = d; best = y*navW + x; }
                    }
                if(best >= 0) return best;
            }
            return -1;
        }

        bool NavLineClear(Vector2 a, Vector2 b)
        {
            float len = (b - a).magnitude;
            for(float d = 0; d <= len; d += 0.12f)
                if (!NavWalkable(Vector2.Lerp(a, b, len > 0 ? d / len : 0))) return false;
            return NavWalkable(b);
        }

        readonly Queue<int> navQueue = new Queue<int>();
        int[] navFrom;

        List<Vector2> FindPath(Vector2 from, Vector2 goal)
        {
            int s = NavNearest(from), g = NavNearest(goal);
            if (s < 0 || g < 0) return null;
            if (navFrom == null || navFrom.Length != navOk.Length) navFrom = new int[navOk.Length];
            for(int i = 0; i < navFrom.Length; i++) navFrom[i] = -2;
            navQueue.Clear();
            navQueue.Enqueue(s); navFrom[s] = -1;
            while (navQueue.Count > 0)
            {
                int c = navQueue.Dequeue();
                if(c == g) break;
                int x = c % navW, y = c / navW;
                for (int k = 0; k < 8; k++)
                {
                    int dx = k == 0 ? 1 : k == 1 ? -1 : k < 4 ? 0 : (k % 2 == 0 ? 1 : -1);
                    int dy = k == 2 ? 1 : k == 3 ? -1 : k < 4 ? 0 : (k < 6 ? 1 : -1);
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= navW || ny >= navH) continue;
                    int n = ny*navW + nx;
                    if(navFrom[n] != -2 || !navOk[n]) continue;
                    // no cutting diagonally past a wall corner
                    if (dx != 0 && dy != 0 && (!navOk[y * navW + nx] || !navOk[ny * navW + x])) continue;
                    navFrom[n] = c;
                    navQueue.Enqueue(n);
                }
            }
            if (navFrom[g] == -2) return null;   // can't get there
            var path = new List<Vector2>();
            if (NavWalkable(goal)) path.Add(goal);
            for (int c = g; c != -1; c = navFrom[c]) path.Add(NavCenter(c % navW, c / navW)); 
            path.Reverse();
            return path; 
        }

        bool Living(Animal a) => a.realParts > 0;

        void UpdateHumans(float dt)
        {
            foreach (var h in wolves)
            {
                if (!h.human || !h.alive) continue;
                h.runDir = Vector2.zero;
                if(h.kitRoot == null) continue;

                if (h.fixing) { UpdateFixing(h, dt); continue; }

                // pick the closest smashed living wolf nobody else is fixing
                if(h.fixTarget == null || h.fixTarget.alive)
                {
                    h.fixTarget=null;
                    float best = float.MaxValue;
                    foreach (var w in wolves)
                    {
                        //any fixer fixes any smashed kit wolf (cute wolves and old art stay down)
                        if (w.human || w.alive || w.kitRoot == null || (w.fixer != null && w.fixer != h)) continue;
                        float d = (w.pos - h.pos).sqrMagnitude;
                        if (d < best) { best = d; h.fixTarget = w; }
                    }
                    if (h.fixTarget == null) continue;
                    h.fixTarget.fixer = h;
                    h.path = null; 
                    if (navOk != null)
                    {
                        Vector2 r = FixSpot(h.fixTarget, false), l = FixSpot(h.fixTarget, true);
                        bool rOk = NavWalkable(r), lOk = NavWalkable(l);
                        h.fixLeft=lOk && (!rOk || (l - h.pos).sqrMagnitude < (r - h.pos).sqrMagnitude);
                    }
                    else h.fixLeft = false;
                }

                Vector2 goal = FixSpot(h.fixTarget, h.fixLeft); 
                float step=3.2f * dt;
                if ((goal - h.pos).magnitude <= step) { h.pos = goal; StartFix(h); PlaySfx("fix_start", 0.8f); continue; }
                Vector2 wp = goal;
                if (navOk != null)
                {
                    h.replanT -= dt;
                    if (h.path == null || h.replanT <= 0f) { h.path = FindPath(h.pos, goal); h.pathI = 0; h.replanT = 0.6f; }
                    if(h.path != null)
                    { 
                        while(h.pathI + 1 < h.path.Count && NavLineClear(h.pos, h.path[h.pathI + 1])) h.pathI++;
                        wp = h.path[Mathf.Min(h.pathI, h.path.Count - 1)];
                        if ((wp - h.pos).magnitude <= step)
                        {
                            if (h.pathI + 1 < h.path.Count) h.pathI++;
                            else if((goal - h.pos).magnitude < 1.6f) { StartFix(h); PlaySfx("fix_start", 0.8f); continue; }   // as close as it can get
                        }
                    }
                }
                Vector2 to = wp - h.pos;
                if (to.sqrMagnitude < 1e-6f) continue;
                h.runDir = to.normalized;
                h.pos += h.runDir * Mathf.Min(step, to.magnitude);
                PushOutOfRocks(ref h.pos, 0.35f);
                h.pos.x = Mathf.Clamp(h.pos.x,-halfW + 0.4f, halfW - 0.4f);
                h.pos.y = Mathf.Clamp(h.pos.y, -halfH + 0.4f, halfH - 0.4f);
            }
        }

        // ---- smashed parts: a kit enemy's own layers fly off when smashed and lie on the ground.
        // a fixer puts those same parts back, one by one, so the fixing always matches the wolf (and the fixer is itself)
        class WreckPiece
        {
            public Transform t; public SpriteRenderer sr; public string slot; public int layer;
            public Vector3 localPos, localScale; public Quaternion localRot;   // where it sat in the kit 
            public Vector3 homePos, homeScale; public Quaternion homeRot;      // the same, in the world, when smashed
            public Vector3 from, to; public Quaternion fromRot, toRot;
            public float k; public int state;                                  // 0 flying off, 1 lying, 2 flying back, 3 back in place
            public bool fade;                                                  // fixer parts: fade away after landing
        }
        static readonly string[] FixOrder = { "body", "fleg_far", "hleg_far", "fleg_near", "hleg_near", "tail", "head" };
        const float FixPiece = 0.5f;   // seconds per part going back on

        void BreakIntoPieces(Animal w)
        {
            if (w.kitRoot == null) return;
            w.wreck = new List<WreckPiece>(); 
            var layers = new List<Transform>();
            foreach (Transform c in w.kitRoot) layers.Add(c);
            Vector2 away = hog.vel.sqrMagnitude > 0.01f ? hog.vel.normalized : Vector2.right;
            for (int i = 0; i < layers.Count; i++)
            {
                var c = layers[i];
                var pc = new WreckPiece
                {
                    t=c, sr=c.GetComponent<SpriteRenderer>(), slot=c.name, layer=i,
                    localPos = c.localPosition, localRot = c.localRotation, localScale = c.localScale,
                };
                c.SetParent(levelRoot, true);   // keep it exactly where it was on screen
                pc.homePos = c.position; pc.homeRot = c.rotation; pc.homeScale = c.localScale;
                pc.from = c.position; pc.fromRot = c.rotation;
                Vector2 land = w.pos + away * UnityEngine.Random.Range(0.2f, 1.1f) + new Vector2(UnityEngine.Random.Range(-1.1f, 1.1f), UnityEngine.Random.Range(-0.5f, 0.35f));
                if (arena && !MaskFree(land,0.15f)) land = w.pos + new Vector2(UnityEngine.Random.Range(-0.8f,0.8f), UnityEngine.Random.Range(-0.3f,0.2f));
                pc.to = new Vector3(land.x, land.y + 0.15f, 0);
                pc.toRot = Quaternion.Euler(0, 0, UnityEngine.Random.Range(-100f, 100f));
                pc.fade = w.human;
                if (pc.sr != null) pc.sr.sortingOrder = YOrder(land.y) - 1;
                w.wreck.Add(pc);
            }
        }

        void UpdateWreck(Animal w, float dt)
        {
            if (w.wreck == null) return;
            for(int i = w.wreck.Count - 1; i >= 0; i--)
            {
                var pc = w.wreck[i];
                if (pc.t == null) { w.wreck.RemoveAt(i); continue; }
                if (pc.state == 0)
                {
                    pc.k = Mathf.Min(1f, pc.k + dt / 0.5f);
                    PlacePiece(pc, 1.3f, 2f);
                    if(pc.k >= 1f) pc.state = 1;
                }
                else if (pc.state == 1 && pc.fade && pc.sr != null)
                {
                    pc.k += dt;
                    var c = pc.sr.color; c.a = Mathf.Clamp01(1f - (pc.k - 1.5f) / 0.6f); pc.sr.color = c;
                    if (c.a <= 0f) { Destroy(pc.t.gameObject); w.wreck.RemoveAt(i); }
                }
            }
        }

        // moves a piece along its arc (k 0..1), turning it from fromRot to toRot
        static void PlacePiece(WreckPiece pc, float arc, float spins)
        {
            float k = pc.k;
            Vector3 p = Vector3.Lerp(pc.from, pc.to, k) + Vector3.up * arc * 4f * k * (1f - k);
            pc.t.position = p;
            pc.t.rotation = Quaternion.SlerpUnclamped(pc.fromRot, pc.toRot, k)*Quaternion.Euler(0,0, spins*360f*k*(1f - k));
        }

        void StartFix(Animal h)
        {
            h.fixT = 0;
            h.fixing = true;
            var w = h.fixTarget;
            h.fixQueue = new List<WreckPiece>();
            if (w.wreck != null)
                foreach (var slot in FixOrder)
                    foreach (var pc in w.wreck)
                        if (pc.slot == slot && pc.state != 3) h.fixQueue.Add(pc);
        }

        void UpdateFixing(Animal h, float dt)
        {
            h.fixT += dt;
            var w=h.fixTarget;
            for (int i = 0; i < h.fixQueue.Count; i++)
            {
                var pc = h.fixQueue[i];
                if (pc.t == null || pc.state == 3) continue;
                float k = Mathf.Clamp01((h.fixT - i * FixPiece) / (FixPiece * 0.9f));
                if(k <= 0f) continue;
                if(pc.state != 2)
                {
                    pc.state = 2;
                    pc.from = pc.t.position; pc.fromRot = pc.t.rotation;
                    pc.to=pc.homePos; pc.toRot=pc.homeRot;
                    PlaySfx("bounce", 0.25f);
                }
                pc.k = k;
                PlacePiece(pc, 0.6f, 0f);
                if (pc.sr != null) pc.sr.sortingOrder=YOrder(w.pos.y) + pc.layer;
                if (k >= 1f)
                {
                    pc.state = 3;
                    Dust(pc.homePos, 3, Vector2.zero);
                }
            }
            if (h.fixT >= h.fixQueue.Count * FixPiece + 0.5f) FinishFix(h);
        }

        void StopFix(Animal h)
        {
            h.fixing=false;
            if(h.fixQueue != null) foreach(var pc in h.fixQueue) if(pc.state == 2) pc.state = 1;
            h.fixQueue = null;
            if (h.fixTarget != null && h.fixTarget.fixer == h) h.fixTarget.fixer = null;
            h.fixTarget = null;
            if (h.kitRoot != null) h.kitRoot.gameObject.SetActive(true);
        }

        // Puts a wreck's parts back into its kit, as they were.
        void Reassemble(Animal w)
        {
            if (w.wreck == null) return;
            foreach (var pc in w.wreck)
            {
                if(pc.t == null) continue;
                pc.t.SetParent(w.kitRoot, false);
                pc.t.localPosition = pc.localPos; pc.t.localRotation = pc.localRot; pc.t.localScale = pc.localScale;
                if (pc.sr != null) pc.sr.sortingOrder = pc.layer;
            }
            w.wreck = null;
        }

        void FinishFix(Animal h)
        {
            var w=h.fixTarget;
            StopFix(h);
            if (w == null) return;
            Reassemble(w); 
            //the wolf is back on its feet
            w.alive = true;
            w.transT=0;
            w.punch = 1f;
            w.squash = 0.8f;
            w.t.gameObject.SetActive(true);
            w.shadow.gameObject.SetActive(true);
            popups.Add(new Popup { pos = w.pos + Vector2.up * 1.7f, text = "FIXED!", t = 0, color = new Color(0.6f, 0.9f, 1f) });
            PlaySfx("fixed");
        }

        void PushOutOfRocks(ref Vector2 p, float rad)
        {
            if (arena) { var v = Vector2.zero; CollideWalls(ref p, ref v, rad); CollideMask(ref p, ref v, rad); }
            foreach (var rk in rocks)
            {
                if (rk.box)
                {
                    var cl = new Vector2(Mathf.Clamp(p.x, rk.c.x - rk.half.x, rk.c.x + rk.half.x), Mathf.Clamp(p.y, rk.c.y - rk.half.y, rk.c.y + rk.half.y));
                    Vector2 off = p - cl;
                    float d = off.magnitude;
                    if (d >= rad) continue;
                    if (d > 1e-4f) p = cl + off / d*rad;
                    else p.y = p.y > rk.c.y ? rk.c.y + rk.half.y + rad : rk.c.y - rk.half.y - rad;
                } 
                else
                {
                    Vector2 off = p - rk.c;
                    float d = off.magnitude;
                    if (d >= rk.r + rad || d < 1e-4f) continue;
                    p = rk.c + off / d * (rk.r + rad);
                }
            }
        }
    }
}
