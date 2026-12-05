using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    public partial class HedgehogPoolGame
    {
        // ------------------------------------------------------------------ visuals

        void UpdateVisuals(float dt)
        {
            foreach (var w in wolves) if (w.alive) DrawAnimal(w, dt);
            DrawAnimal(hog, dt);
        }

        void DrawAnimal(Animal a, float dt)
        {
            bool wantCurl = a.hog && (state == State.Rolling || state == State.Returning);
            bool anim = a.hog && hogIdle != null && hogCurlAnim != null;
            bool kitWolf = !a.hog && a.kitRoot != null;
            bool cute = !a.hog && a.cuteIdle != null;
            bool wolfAnim = !a.hog && (kitWolf || cute || (wolfIdle != null && wolfBox != null && wolfBall != null));
            if (wantCurl != a.curled)
            {
                a.curled = wantCurl;
                a.sr.sprite = a.hog ? (wantCurl ? hogCurl : hogStand) : wolfStand;
                a.punch = 1f;
                a.squash = 0.7f;
            }
            if (wolfAnim)
            {
                // while the stick is pulled back the wolves crouch and crunch themselves into trash; they unfold after
                a.transT = Mathf.MoveTowards(a.transT, dragging ? 1f : 0f, dt*(dragging ? 1.4f : 1.7f));
                if (kitWolf) { if (a.human) AnimateKitHuman(a, dt); else AnimateKitWolf(a, dt); }   // no trash frames for kits yet: they crouch instead
                else if (cute)
                {
                    if(a.transT <= 0.001f) a.sr.sprite = a.cuteIdle[(int)((Time.time + a.phase) * 8f) % a.cuteIdle.Length];
                }
                else
                {
                    var tr = a.ballTrash ? wolfBall : wolfBox;
                    if (a.transT <= 0.001f) a.sr.sprite = wolfIdle[(int)((Time.time + a.phase) * 8f) % wolfIdle.Length];
                    else a.sr.sprite = tr[Mathf.RoundToInt(a.transT * (tr.Length - 1))];
                }
            }
            if (anim)
            {
                a.curlT=Mathf.MoveTowards(a.curlT, wantCurl ? 1f : 0f, dt * (wantCurl ? 4.5f : 3f)); 
                if (a.curlT <= 0.001f) a.sr.sprite = hogIdle[(int)(Time.time * 9f) % hogIdle.Length];
                else a.sr.sprite = hogCurlAnim[Mathf.RoundToInt(a.curlT * (hogCurlAnim.Length - 1))];
            }
            bool spinning = !anim || a.curlT >= 0.999f;
            a.punch = Mathf.MoveTowards(a.punch, 0, dt * 4f);
            a.squash = Mathf.MoveTowards(a.squash, 0, dt * 5f);

            if (a.hog)
            {
                if (state == State.Aim || state == State.Strike) a.facing = Mathf.LerpAngle(a.facing, Angle(aimDir), dt * 12f);
                if(a.curled)
                { 
                    float speed = a.vel.magnitude;
                    a.spin -= speed / R*Mathf.Rad2Deg*dt*0.6f*(a.vel.x >= 0 ? 1 : -1);
                    if (state == State.Returning) a.spin -= 900f * dt;
                }
            }
            else a.facing = Mathf.LerpAngle(a.facing, Angle(hog.pos - a.pos), dt * 5f);

            bool hopping = a.hog && state == State.Returning && retFrom != returnTo;
            float hop = hopping ? 1f + 0.35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(returnT)) : 1f;
            float bob = a.curled ? 1f : 1f + 0.03f * Mathf.Sin(Time.time * 3f + a.phase);
            float scale = (anim || wolfAnim ? 1f : (a.curled ? CurlScale : StandScale))*(1f - 0.2f*a.punch)*hop*(anim || wolfAnim ? 1f : bob);

            // Nervous trembling while the stick is being pulled back: stronger the harder you pull.
            float power = dragging ? pull.magnitude / maxPull : 0f;
            Vector2 drawPos = a.pos;
            if(power > 0.05f)
            {
                float amt=a.hog ? 0.07f * power * power : 0.05f * power;
                drawPos += new Vector2(Mathf.Sin(Time.time*61f + a.phase), Mathf.Cos(Time.time*53f + a.phase*2f))*amt;
                if (a.hog) drawPos -= aimDir * power * 0.25f;   // leans back into the stick
            }

            float speedK = a.curled && spinning ? Mathf.Clamp01(a.vel.magnitude / maxShotSpeed) : 0f;
            float stretch = 1f + 0.3f * speedK - 0.35f * a.squash;
            float along = scale * stretch, across = scale / Mathf.Max(0.5f, stretch);
            float rootAngle=a.curled && spinning && a.vel.sqrMagnitude > 0.01f ? Angle(a.vel) : 0f;

            a.t.position = new Vector3(drawPos.x, drawPos.y + (hop - 1f) * 1.2f + (a.hog ? HogLift : 0f), 0);
            a.t.rotation = Quaternion.Euler(0, 0, rootAngle);
            a.t.localScale = new Vector3(along, across,1);

            if (anim) 
            {
                // the drawn hedgehog faces right; mirror it when aiming left. It only spins once it's a full ball. 
                bool faceLeft=Mathf.Cos(a.facing * Mathf.Deg2Rad) < 0f;
                a.body.localRotation = Quaternion.Euler(0, 0, spinning && a.curled ? a.spin - rootAngle : 0f);
                a.body.localScale = new Vector3(faceLeft ? -1f : 1f, 1f, 1f);
            }
            else if (wolfAnim)
            {
                a.body.localRotation = Quaternion.identity;
                //(a running fixer looks where it's going instead)
                bool faceRight = a.human && a.fixing && a.fixTarget != null ? a.fixTarget.pos.x > a.pos.x   // a fixer looks at the wolf it's fixing
                               : a.human && Mathf.Abs(a.runDir.x) > 0.1f ? a.runDir.x > 0f : hog.pos.x > a.pos.x;
                float crouch = cute ? 1f - 0.12f * a.transT : 1f;
                a.body.localScale=new Vector3((faceRight ? -1f : 1f)*(cute ? 1f + 0.06f*a.transT : 1f), crouch, 1f);
            }
            else if(a.curled)
            {
                a.body.localRotation = Quaternion.Euler(0, 0, a.spin - rootAngle);
                a.body.localScale = Vector3.one; 
            }
            else
            {
                bool left = Mathf.Cos(a.facing * Mathf.Deg2Rad) < 0f;
                a.body.localRotation = Quaternion.Euler(0, 0, a.facing);
                a.body.localScale = new Vector3(1f, left ? -1f : 1f, 1f);
            }
            int order = a.hog && state == State.Returning ? FxLayer - 1 : YOrder(a.pos.y) + (a.hog ? 1 : 0);
            if (!envReady) order = a.hog ? (state == State.Returning ? 25 : 12) : 10;
            a.sr.sortingOrder = order;
            if (a.group != null) a.group.sortingOrder=order; 

            if (envReady)
            {
                //a soft flat shadow on the ground under each cut-out
                float w=(a.hog ? 2.2f * R : a.human ? 1.3f * HumanScale : WolfLen * 0.85f) / (1f + (hop - 1f) * 0.8f);
                a.shadow.transform.position = new Vector3(drawPos.x + 0.08f, a.pos.y - 0.02f, 0);
                a.shadow.transform.localScale = new Vector3(w, w * (a.hog ? 0.35f : 0.22f), 1);
                a.shadow.sortingOrder = -20;
            }
            else
            {
                float shS = 1.5f * R * 2f / (1f + (hop - 1f) * 0.8f);
                a.shadow.transform.position=new Vector3(drawPos.x + 0.12f, drawPos.y - 0.16f, 0);
                a.shadow.transform.localScale = new Vector3(shS, shS, 1);
            }
        }

        // ---- bounce preview: while you pull back, dots show where the hedgehog will roll, its first bounce,
        // and a short bit after it (like the guide line in pool)
        readonly List<SpriteRenderer> aimDots = new List<SpriteRenderer>();
        const float AimDotGap = 0.4f, AfterBounceLen = 3f;
        const int AimDotMax = 90;

        void UpdateAimPreview()
        {
            int used = 0;
            float power = dragging && state == State.Aim ? pull.magnitude / maxPull : 0f;
            if (power > 0.06f)
            {
                Vector2 p = hog.pos, v = aimDir * power * maxShotSpeed;
                const float h = 1f / 240f;
                float sinceDot = 0f, afterBounce = -1f;
                for (int i = 0; i < 4000 && used < AimDotMax; i++)
                {
                    Vector2 before = p;
                    p += v * h;
                    bool hit = false; 
                    if (p.x > halfW - R)  { p.x = halfW - R;  if (v.x > 0) { v.x = -v.x; hit = true; } }
                    if(p.x < -halfW + R) { p.x = -halfW + R; if(v.x < 0) { v.x = -v.x; hit = true; } }
                    if (p.y > halfH - R)  { p.y = halfH - R;  if (v.y > 0) { v.y = -v.y; hit = true; } }
                    if(p.y < -halfH + R) { p.y = -halfH + R; if(v.y < 0) { v.y = -v.y; hit = true; } }
                    if (arena && CollideWalls(ref p, ref v, R)) hit = true;
                    if (arena && CollideMask(ref p, ref v, R)) hit = true;
                    if (hit && v.magnitude >= 1.5f)
                    {
                        if (afterBounce >= 0f) break;   // stop the guide at the second bounce
                        v *= WallBounce;
                        afterBounce = 0f; 
                        PlaceAimDot(used++, p, 1);   // a bigger dot where it bounces
                        sinceDot = 0f;
                    }
                    float sp = v.magnitude;
                    float ns = Mathf.Max(0, sp - rollingDecel * h) * Mathf.Exp(-drag * h);
                    if (ns < 0.05f) break;                // it stops here
                    v *= ns / sp;
                    float moved = (p - before).magnitude;
                    sinceDot += moved;
                    if (afterBounce >= 0f) { afterBounce += moved; if (afterBounce > AfterBounceLen) break; }
                    if (sinceDot >= AimDotGap) { sinceDot = 0f; PlaceAimDot(used++, p, afterBounce >= 0f ? 2 : 0); }
                }
            }
            for (int i = used; i < aimDots.Count; i++)
                if (aimDots[i] != null) foreach (var c in aimDots[i].GetComponentsInChildren<SpriteRenderer>(true)) c.enabled=false;
        }

        //kind 0 = path before the bounce (white), 1 = the bounce spot (big yellow), 2 = path after the bounce (red)
        // every dot sits on a dark outline so it stands out on the yellow grass
        void PlaceAimDot(int i, Vector2 p, int kind)
        {
            if (i >= aimDots.Count) aimDots.Add(null);
            var d = aimDots[i];
            if (d == null)
            {
                aimDots[i] = d = AddSprite(levelRoot, dot, p, 0.1f, Color.white, FxLayer - 5);
                var o = AddSprite(d.transform, dot, Vector2.zero,0.1f, new Color(0f,0f,0f,0.7f), FxLayer - 6);
                o.transform.localPosition = Vector3.zero;
                o.transform.localScale = new Vector3(1.45f, 1.45f, 1f);
            }
            d.enabled = true;
            foreach(var c in d.GetComponentsInChildren<SpriteRenderer>(true)) c.enabled=true;
            d.transform.position = p;
            float s = kind == 1 ? 0.32f : kind == 2 ? 0.13f : 0.16f;
            d.transform.localScale = new Vector3(s, s * 0.6f,1);   // flat: lying on the ground
            d.color=kind == 1 ? new Color(1f,0.88f,0.15f,1f) : kind == 2 ? new Color(1f,0.3f,0.25f,1f) : new Color(1f,1f,1f,1f);
        }

        void UpdateStick(float dt)
        {
            UpdateAimPreview();
            bool visible = state == State.Aim || state == State.Strike;
            float target = visible ? 1f : 0f;
            stickA = Mathf.MoveTowards(stickA, target, dt*(visible ? 5f : 3f));
            SetStickAlpha(stickA);
            if(stickA <= 0f) return; 

            float gap;
            if (state == State.Strike) gap = Mathf.Lerp(strikeFromGap, R - 0.05f, strikeT*strikeT);
            else if (state == State.Aim) gap=StickGap() + (dragging ? 0f : 0.15f * Mathf.Sin(Time.time * 4f) + 0.15f);
            else gap = R + 0.1f;

            Vector2 tip = HogVis - aimDir*gap; 
            if (dragging)
            {
                float p = pull.magnitude / maxPull;
                Vector2 side = new Vector2(-aimDir.y, aimDir.x);
                tip += side * Mathf.Sin(Time.time * 70f) * 0.05f * p * p;
            }
            stick.position=new Vector3(tip.x, tip.y, 0);
            stick.rotation = Quaternion.Euler(0, 0, Angle(aimDir));
        }

        void SetStickAlpha(float a)
        {
            foreach (var p in stickParts)
            {
                var c = p.color;
                float baseA = p.sortingOrder == 14 + FxLayer ? 0.22f : 1f;
                c.a = baseA * a;
                p.color = c;
            }
        }

        void UpdateFx(float dt)
        {
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                var f = fx[i];
                if (f.t == null) { fx.RemoveAt(i); continue; }
                f.life += dt;
                float k = Mathf.Clamp01(f.life / f.max);

                if (f.grow)
                {
                    float s = f.size * (1f - (1f - k) * (1f - k));
                    f.t.localScale = new Vector3(s, s, 1);
                    if(k >= 1f) fx.RemoveAt(i);
                    continue;
                }

                f.t.position += (Vector3)(f.v * dt);
                f.v *= Mathf.Exp(-6f * dt);
                f.t.Rotate(0, 0, f.spin * dt);

                if (f.shrink)
                {
                    float s = f.size * (1f - 0.5f * k);
                    f.t.localScale = new Vector3(s, s, 1);
                    var c = f.sr.color; c.a = (1f - k) * f.startAlpha; f.sr.color = c;
                    if (k >= 1f) { Destroy(f.t.gameObject); fx.RemoveAt(i); }
                }
                else if (f.stainAtEnd)
                {
                    f.t.localScale = new Vector3(f.size, f.size, 1);
                    if (k >= 1f)
                    {
                        // Land on the grass and stay there.
                        f.sr.sortingOrder = -1;
                        var c = f.sr.color; c.a = 0.9f; f.sr.color = c;
                        fx.RemoveAt(i);
                    }
                }
                else
                {
                    float s=f.size * (0.4f + k);
                    f.t.localScale = new Vector3(s, s, 1);
                    var c = f.sr.color; c.a = (1f - k) * f.startAlpha; f.sr.color = c;
                    if(k >= 1f) { Destroy(f.t.gameObject); fx.RemoveAt(i); }
                }
            }
        }

        // puff of dry plains dust. dir = zero for a ring, otherwise mostly that way
        void Dust(Vector2 p, int count, Vector2 dir)
        {
            for (int i = 0; i < count; i++)
            {
                float a = UnityEngine.Random.value*Mathf.PI*2;
                Vector2 v=new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(1.5f, 4.5f) + dir * 4f;
                float g = UnityEngine.Random.Range(0.85f, 1f);
                var sr = AddSprite(levelRoot, dot, p, 0.3f, new Color(0.93f * g, 0.82f * g, 0.58f * g, 0.8f), FxLayer + 8);
                fx.Add(new Fx { t = sr.transform, sr = sr, v = v, max = UnityEngine.Random.Range(0.3f, 0.55f), size = UnityEngine.Random.Range(0.3f, 0.6f), startAlpha = 0.8f }); 
            }
        }

        // win: a fountain of stars from the home circle
        void celebrate()
        {
            shake = Mathf.Max(shake, 0.25f); 
            zoomPunch = 1f;
            hog.punch = 1f;
            for(int i=0; i < 24; i++)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2;
                var sr = AddSprite(levelRoot, starSpr, hog.pos, 0.5f, Color.HSVToRGB(UnityEngine.Random.Range(0.08f, 0.16f), 0.8f, 1f), FxLayer + 45);
                fx.Add(new Fx
                {
                    t = sr.transform, sr = sr,
                    v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(4f, 11f),
                    max = UnityEngine.Random.Range(0.7f, 1.2f), spin = UnityEngine.Random.Range(-500f, 500f),
                    size = UnityEngine.Random.Range(0.4f, 0.8f), shrink = true, startAlpha = 1f
                });
            }
        }

        void ShowToast(string s) { toast = s; toastT = 2.0f; }

        static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
    }
}
