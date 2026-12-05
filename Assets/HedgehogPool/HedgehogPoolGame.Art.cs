using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    public partial class HedgehogPoolGame
    {
        // ------------------------------------------------------------------ sprite helpers

        SpriteRenderer AddSprite(Transform parent, Sprite spr, Vector2 pos, float size, Color c, int order)
        {
            var go = new GameObject(spr != null ? spr.name : "Sprite");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size, size,1);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr; sr.color = c; sr.sortingOrder = order;
            if (mat != null) sr.sharedMaterial = mat;
            return sr;
        }

        void AddRect(Transform parent, Vector2 center, Vector2 size, Color c, int order)
        {
            var sr=AddSprite(parent, square, center,1f, c, order);
            sr.transform.localScale=new Vector3(size.x, size.y,1);
        }

        // ------------------------------------------------------------------ procedural art

        void BuildSprites()
        {
            var t = new Texture2D(4, 4) { filterMode = FilterMode.Point };
            var white = new Color[16]; for (int i = 0; i < 16; i++) white[i] = Color.white;
            t.SetPixels(white); t.Apply();
            square = UnityEngine.Sprite.Create(t, new UnityEngine.Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f); 

            dot = Make("Dot", 64, p => p.Fill(Circle(Vector2.zero, 0.9f), Color.white));
            shadowSpr = Make("Shadow", 64, p => p.Soft(new Color(0, 0, 0, 0.3f)));
            ringSpr = Make("HomeRing", 128, p => p.Fill(q => Mathf.Abs(q.magnitude - 0.94f) - 0.04f, Color.white));
            starSpr = Make("Star", 96, p =>
            {
                Func<Vector2, float> star = q =>
                {
                    float a = Mathf.Atan2(q.y, q.x) - Mathf.PI / 2f;
                    float k = (Mathf.Cos(a*5f) + 1f)*0.5f;
                    return (q.magnitude - Mathf.Lerp(0.42f, 0.92f, k * k)) * 0.6f;
                };
                p.Fill(star, Color.white, 0.05f);
            });
            boulderSpr = Make("Boulder", 128, p => 
            {
                p.Fill(Union(Circle(new Vector2(-0.1f, 0), 0.78f), Circle(new Vector2(0.25f, -0.1f), 0.62f)), new Color(0.52f, 0.42f, 0.33f), 0.05f);
                p.Fill(Ellipse(new Vector2(-0.2f, 0.25f), 0.45f, 0.3f), new Color(0.68f, 0.58f, 0.46f));
                p.Fill(Ellipse(new Vector2(-0.3f,0.35f),0.18f,0.1f), new Color(0.8f,0.72f,0.6f));
                p.Fill(Seg(new Vector2(0.1f, -0.1f), new Vector2(0.4f, -0.4f), 0.025f), new Color(0.3f, 0.22f, 0.16f));
            });
            tuftSpr = Make("GrassTuft", 64, p =>
            {
                var dark=new Color(0.63f,0.47f,0.16f);
                var light = new Color(0.90f, 0.76f, 0.34f);
                for (int i = 0; i < 7; i++)
                {
                    float a = Mathf.Lerp(-0.9f, 0.9f, i / 6f);
                    var tip = new Vector2(Mathf.Sin(a)*0.85f, Mathf.Cos(a)*0.75f + 0.1f);
                    p.Fill(Poly(new Vector2(-0.07f + a * 0.15f, -0.5f), new Vector2(0.07f + a * 0.15f, -0.5f), tip), i % 2 == 0 ? dark : light);
                }
            });
            splatSpr = new Sprite[3];
            for(int v = 0; v < splatSpr.Length; v++)
            {
                int seed = v * 31 + 5;
                splatSpr[v] = Make("BloodSplat" + v, 128, p =>
                {
                    var rng = new System.Random(seed);
                    Func<Vector2, float> shape = Circle(Vector2.zero, 0.42f);
                    for(int i = 0; i < 14; i++)
                    {
                        float a = (float)rng.NextDouble() * Mathf.PI * 2;
                        float dd = Mathf.Lerp(0.3f, 0.82f, (float)rng.NextDouble());
                        float rr = Mathf.Lerp(0.05f,0.18f, (float)rng.NextDouble()) * (1.1f - dd * 0.5f);
                        var c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * dd;
                        var prev = shape;
                        var blob = Circle(c, rr);
                        var streak = Seg(Vector2.zero, c, rr*0.5f);
                        shape = q => Mathf.Min(prev(q), Mathf.Min(blob(q), streak(q))); 
                    } 
                    p.Fill(shape, Color.white);
                });
            }

            // Ground: golden plains grass with soft noise.
            const int gw = 192, gh = 104;
            var gt = new Texture2D(gw, gh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var gp = new Color[gw * gh];
            var lo = new Color(0.80f,0.63f,0.26f);
            var hi = new Color(0.95f, 0.82f, 0.42f);
            for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                float n = Mathf.PerlinNoise(x*0.045f + 3.1f, y*0.045f + 7.7f)*0.65f + Mathf.PerlinNoise(x*0.18f + 20f, y*0.18f + 11f)*0.35f;
                gp[y * gw + x] = Color.Lerp(lo, hi, n);
            }
            gt.SetPixels(gp); gt.Apply();
            groundSpr = UnityEngine.Sprite.Create(gt, new UnityEngine.Rect(0, 0, gw, gh), new Vector2(0.5f, 0.5f), gw / 2f);
            groundSpr.name = "Ground";

            //hedgehog doodle (Resources/HedgehogDoodle.png) 
            var doodle = Resources.Load<Texture2D>("HedgehogDoodle");
            if (doodle != null)
            {
                hogStand = UnityEngine.Sprite.Create(doodle, new UnityEngine.Rect(0, 0, doodle.width, doodle.height), new Vector2(0.5f, 0.5f), doodle.width);
                hogStand.name = "HedgehogDoodle";
            }
            else hogStand = Make("HedgehogStanding", 256, DrawHogStand);
            hogCurl = Make("HedgehogCurled", 256, DrawHogCurl);
            LoadHogAnimations();
            wolfStand = Make("WolfStanding", 192, DrawWolfStand);
            LoadWolfAnimations();
            LoadExtraArt();
            LoadCuteWolves();
            LoadEnvironment();
        }

        // "canvasW canvasH ballCentreX ballCentreY ballRadius groundY" in pixels. Every frame shares one pivot
        // (the ball's centre) so it curls and spins on the spot.
        void LoadHogAnimations()
        {
            var info = Resources.Load<TextAsset>("HedgehogAnim/anim_info");
            if (info == null) return;
            var n = info.text.Trim().Split(' ');
            float cw = float.Parse(n[0], System.Globalization.CultureInfo.InvariantCulture);
            float ch = float.Parse(n[1], System.Globalization.CultureInfo.InvariantCulture);
            float bx = float.Parse(n[2], System.Globalization.CultureInfo.InvariantCulture);
            float by = float.Parse(n[3], System.Globalization.CultureInfo.InvariantCulture);
            float br = float.Parse(n[4], System.Globalization.CultureInfo.InvariantCulture);
            var pivot=new Vector2(bx / cw, 1f - by / ch);
            float ppu = br / (R * 1.05f);                       // the curled ball is about the size of the physics ball
            Sprite[] Load(string prefix)
            {
                var list = new List<Sprite>();
                for (int i = 0; i < 100; i++)
                {
                    var tex = Resources.Load<Texture2D>($"HedgehogAnim/{prefix}_{i:00}");
                    if (tex == null) break;
                    var s = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), pivot, ppu);
                    s.name = $"{prefix}_{i:00}";
                    list.Add(s);
                }
                return list.Count > 0 ? list.ToArray() : null;
            } 
            hogIdle = Load("idle"); 
            hogCurlAnim = Load("curl");
        }

        //"canvasW canvasH pivotX pivotY wolfWidth" in pixels
        void LoadWolfAnimations()
        {
            kitReady=Resources.Load<Texture2D>("WolfKit/robot/body__robot") != null;
            var info=Resources.Load<TextAsset>("WolfAnim/anim_info");
            if (info == null) return;
            var n = info.text.Trim().Split(' ');
            float F(int i) => float.Parse(n[i], System.Globalization.CultureInfo.InvariantCulture);
            var pivot = new Vector2(F(2) / F(0), 1f - GroundPx / F(1));   // pivot on the feet line: they stand on the ground
            float ppu = F(4) / WolfLen;
            wolfPivotPx = new Vector2(F(2), GroundPx);          // the kit wolves use the same canvas, pivot and size
            wolfPpu = ppu;
            Sprite[] Load(string prefix)
            {
                var list = new List<Sprite>();
                for (int i = 0; i < 100; i++)
                {
                    var tex = Resources.Load<Texture2D>($"WolfAnim/{prefix}_{i:00}");
                    if (tex == null) break;
                    var s = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0,0, tex.width, tex.height), pivot, ppu);
                    s.name = $"wolf_{prefix}_{i:00}";
                    list.Add(s);
                }
                return list.Count > 0 ? list.ToArray() : null;
            }
            wolfIdle = Load("idle");
            wolfBox=Load("box");
            wolfBall = Load("ball");
        }
        static Sprite Make(string name, int n, Action<Painter> draw)
        {
            var p = new Painter(n);
            draw(p);
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = name };
            tex.SetPixels(p.px);
            tex.Apply();
            var s = UnityEngine.Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            s.name = name;
            return s;
        }

        static readonly Color Ink = new Color(0.20f, 0.15f, 0.13f);   // soft pencil, not pure black
        static readonly Color Pink = new Color(0.92f, 0.62f, 0.55f);
        static readonly Color WolfGrey = new Color(0.56f, 0.60f, 0.67f), WolfDark = new Color(0.36f, 0.39f, 0.46f), WolfLight = new Color(0.86f, 0.87f, 0.89f);
        static readonly Color WolfEye = new Color(1f, 0.80f, 0.15f);
        const float OL = 0.035f;

        // ---- The hedgehog, from the pencil sketch (Art/YourHedgehogSketch.png),
        // flipped to face right, coloured in, with a wobbly pencil line so it still looks hand drawn.
        static readonly Color DoodleSpikeDark = new Color(0.40f, 0.25f, 0.15f);
        static readonly Color DoodleSpike = new Color(0.60f, 0.40f, 0.24f);   // same brown as the traced drawing
        static readonly Color DoodleTip = new Color(0.98f, 0.90f, 0.72f);
        static readonly Color DoodleFur = new Color(0.99f, 0.88f, 0.70f);
        static readonly Color DoodleFoot=new Color(0.90f,0.64f,0.48f);

        static void DrawHogStand(Painter p)
        {
            p.wobble=0.018f; p.seed=3;
            var mantleC = new Vector2(-0.2f, 0.06f);

            // Far-side feet, then near-side feet.
            p.Fill(Ellipse(new Vector2(0.12f,-0.47f),0.09f,0.06f), new Color(0.78f,0.54f,0.40f),0.025f);
            p.Fill(Ellipse(new Vector2(-0.48f, -0.44f), 0.09f, 0.06f), new Color(0.78f, 0.54f, 0.40f), 0.025f);
            p.Fill(Ellipse(new Vector2(0.3f, -0.46f), 0.1f, 0.065f), DoodleFoot, 0.025f);
            p.Fill(Ellipse(new Vector2(-0.3f,-0.47f),0.1f,0.065f), DoodleFoot,0.025f);

            //back row of long dark spikes, swept backwards like in the sketch
            var rng=new System.Random(11);
            for (int k = 0; k < 19; k++)
            {
                float th = Mathf.Lerp(28f, 212f, k / 18f) * Mathf.Deg2Rad;
                var basePt = mantleC + new Vector2(Mathf.Cos(th) * 0.5f, Mathf.Sin(th) * 0.36f);
                float dirA=th + Mathf.Lerp(0.55f,0.75f, (float)rng.NextDouble());
                float len = (k % 2 == 0 ? 0.44f : 0.34f) * Mathf.Lerp(0.85f, 1.1f, (float)rng.NextDouble()) * (k < 3 ? 0.7f : 1f);
                var tip = basePt + new Vector2(Mathf.Cos(dirA), Mathf.Sin(dirA)) * len;
                p.Fill(Taper(basePt, tip, 0.075f, 0.01f), DoodleSpikeDark, 0.022f);
            }

            p.Fill(Ellipse(mantleC,0.56f,0.42f), DoodleSpike,0.03f);

            // belly and long pointy snout (one shape, like the single pencil line in the sketch)
            var belly=Union(Ellipse(new Vector2(0.06f, -0.16f), 0.52f, 0.29f), Taper(new Vector2(0.28f, -0.06f), new Vector2(0.86f, -0.08f), 0.24f, 0.06f));
            p.Fill(belly, DoodleFur, 0.03f); 
            //soft pencil hatching on the underside
            p.Hatch(q => Mathf.Max(belly(q), q.y + 0.26f), new Color(0.75f,0.55f,0.40f,0.45f),0.06f,50f,0.012f);

            // Front row of shorter spikes with cream tips. 
            for (int k = 0; k < 15; k++)
            {
                float th = Mathf.Lerp(45f,200f, k / 14f) * Mathf.Deg2Rad;
                var basePt = mantleC + new Vector2(Mathf.Cos(th) * 0.3f, Mathf.Sin(th) * 0.2f);
                float dirA = th + 0.7f;
                float len = (k % 2 == 0 ? 0.3f : 0.24f);
                var tip = basePt + new Vector2(Mathf.Cos(dirA), Mathf.Sin(dirA)) * len;
                p.Fill(Taper(basePt, tip, 0.06f, 0.01f), DoodleSpike * 1.08f, 0.018f);
                p.Fill(Taper(Vector2.Lerp(basePt, tip,0.65f), tip,0.025f,0.006f), DoodleTip);
            }
            // a few loose pencil flicks on the spikes (like the little marks in the sketch)
            for (int k = 0; k < 6; k++)
            {
                var a = mantleC + new Vector2(-0.25f + k * 0.09f, 0.12f - (k % 2) * 0.12f);
                p.Fill(Taper(a, a + new Vector2(-0.08f, 0.05f), 0.012f, 0.004f), new Color(Ink.r, Ink.g, Ink.b, 0.55f));
            }

            p.Fill(Circle(new Vector2(0.16f, 0.12f), 0.075f), Pink, 0.022f);
            p.Fill(Circle(new Vector2(0.165f,0.115f),0.035f), new Color(0.80f,0.45f,0.42f));

            // face: big shiny eye, blush, nose blob, tiny smile
            p.Fill(Ellipse(new Vector2(0.43f, 0.01f), 0.055f, 0.072f), Ink);
            p.Fill(Circle(new Vector2(0.445f,0.035f),0.022f), Color.white);
            p.Fill(Circle(new Vector2(0.42f, -0.02f), 0.01f), Color.white);
            p.Fill(Ellipse(new Vector2(0.44f, -0.13f), 0.075f, 0.045f), new Color(1f, 0.55f, 0.55f, 0.55f));
            p.Fill(Circle(new Vector2(0.885f, -0.075f), 0.07f), Ink);
            p.Fill(Circle(new Vector2(0.9f, -0.055f), 0.02f), new Color(1, 1, 1, 0.8f));
            p.Fill(Curve(new Vector2(0.6f, -0.17f), new Vector2(0.66f, -0.2f), new Vector2(0.72f, -0.16f), 0.013f, 0.008f), Ink); 

            p.Grain();
        }

        static void DrawHogCurl(Painter p)
        {
            p.wobble = 0.02f; p.seed = 7;
            var rng = new System.Random(5);
            // spiky ball: dark outer spikes swirling one way
            const int N = 26;
            for (int k = 0; k < N; k++)
            {
                float th = k*Mathf.PI*2 / N;
                var basePt = new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * 0.5f;
                float dirA = th + 0.5f;
                float len = (k % 2 == 0 ? 0.42f : 0.33f) * Mathf.Lerp(0.9f,1.08f, (float)rng.NextDouble());
                var tip=basePt + new Vector2(Mathf.Cos(dirA), Mathf.Sin(dirA))*len;
                p.Fill(Taper(basePt, tip, 0.08f, 0.01f), DoodleSpikeDark, 0.022f);
            }
            p.Fill(Circle(Vector2.zero,0.56f), DoodleSpike,0.03f);
            // Same pencil spike strokes as the drawing, swirled round the ball.
            for (int k = 0; k < 16; k++)
            {
                float th = (k + 0.5f) * Mathf.PI * 2 / 16; 
                var basePt = new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * 0.2f;
                float dirA = th + 0.55f;
                var tip = basePt + new Vector2(Mathf.Cos(dirA), Mathf.Sin(dirA)) * 0.32f;
                p.Fill(Taper(basePt, tip, 0.02f, 0.006f), Ink);
            }
            p.Fill(Taper(new Vector2(0.3f, -0.33f), new Vector2(0.58f, -0.42f), 0.12f, 0.05f), DoodleFur, 0.026f);
            p.Fill(Circle(new Vector2(0.6f, -0.43f), 0.06f), Ink);
            p.Grain();
        }

        static void DrawWolfStand(Painter p)
        {
            p.wobble = 0.014f; p.seed = 21;   // same hand-drawn pencil feel as the hedgehog
            p.Fill(Seg(new Vector2(-0.45f, 0), new Vector2(-0.88f, 0.14f), 0.17f), WolfGrey, OL);
            p.Fill(Circle(new Vector2(-0.9f,0.15f),0.1f), WolfLight);
            foreach (var f in new[] { new Vector2(0.28f, 0.42f), new Vector2(0.28f, -0.42f), new Vector2(-0.38f, 0.4f), new Vector2(-0.38f, -0.4f) })
                p.Fill(Ellipse(f, 0.13f, 0.1f), WolfDark, OL);
            p.Fill(Ellipse(new Vector2(-0.12f,0),0.58f,0.43f), WolfGrey, OL);
            p.Fill(Ellipse(new Vector2(-0.22f, 0), 0.42f, 0.15f), WolfDark);
            foreach (float sy in new[] { 1f, -1f })
            { 
                p.Fill(Poly(new Vector2(0.28f,0.14f * sy), new Vector2(0.52f,0.2f * sy), new Vector2(0.27f,0.52f * sy)), WolfGrey, OL);
                p.Fill(Poly(new Vector2(0.32f, 0.21f * sy), new Vector2(0.45f, 0.24f * sy), new Vector2(0.31f, 0.42f * sy)), Pink);
            }
            p.Fill(Union(Circle(new Vector2(0.45f, 0), 0.31f), Poly(new Vector2(0.6f, 0.18f), new Vector2(0.6f, -0.18f), new Vector2(0.98f, 0))), WolfGrey, OL);
            p.Fill(Poly(new Vector2(0.63f, 0.12f), new Vector2(0.63f, -0.12f), new Vector2(0.94f, 0)), WolfLight);
            p.Fill(Circle(new Vector2(0.94f,0),0.068f), Ink);
            foreach (float sy in new[] { 1f, -1f })
            {
                p.Fill(Circle(new Vector2(0.55f,0.12f * sy),0.062f), WolfEye,0.022f);
                p.Fill(Circle(new Vector2(0.575f, 0.12f * sy), 0.03f), Ink);
                p.Fill(Seg(new Vector2(0.49f, 0.21f * sy), new Vector2(0.63f, 0.14f * sy), 0.024f), Ink);
            }
            p.Grain();
        }

        // Tapered stroke: thick at a, thin at b (spikes, pencil flicks).
        static Func<Vector2, float> Taper(Vector2 a, Vector2 b, float wa, float wb) => q =>
        {
            Vector2 pa = q - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
            return (pa - ba * h).magnitude - Mathf.Lerp(wa, wb, h);
        };

        //curved pencil stroke along a quadratic bezier
        static Func<Vector2, float> Curve(Vector2 p0, Vector2 p1, Vector2 p2, float w0, float w1)
        { 
            const int segs = 8;
            var parts = new Func<Vector2, float>[segs];
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs, t1 = (i + 1) / (float)segs;
                Vector2 Bz(float t) => (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
                parts[i] = Taper(Bz(t0), Bz(t1), Mathf.Lerp(w0, w1, t0), Mathf.Lerp(w0, w1, t1));
            } 
            return q => { float m = float.MaxValue; foreach (var f in parts) m = Mathf.Min(m, f(q)); return m; };
        }

        static Func<Vector2, float> Circle(Vector2 c, float r) => q => (q - c).magnitude - r;
        static Func<Vector2, float> Ellipse(Vector2 c, float a, float b) => q =>
        {
            var e = new Vector2((q.x - c.x) / a, (q.y - c.y) / b);
            return (e.magnitude - 1f) * Mathf.Min(a, b);
        };
        static Func<Vector2, float> Seg(Vector2 a, Vector2 b, float r) => q =>
        {
            Vector2 pa = q - a, ba = b - a;
            float h=Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
            return (pa - ba * h).magnitude - r;
        };
        static Func<Vector2, float> Union(Func<Vector2, float> a, Func<Vector2, float> b) => q => Mathf.Min(a(q), b(q));
        static Func<Vector2, float> Poly(params Vector2[] v)
        {
            float area = 0;
            for (int i = 0; i < v.Length; i++) { var a = v[i]; var b = v[(i + 1) % v.Length]; area += a.x*b.y - b.x*a.y; }
            float sg = area >= 0 ? 1f : -1f;
            var normals = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++) { var e = v[(i + 1) % v.Length] - v[i]; normals[i] = new Vector2(e.y, -e.x).normalized*sg; }
            return q => 
            {
                float best = float.MinValue;
                for (int i = 0; i < v.Length; i++) best = Mathf.Max(best, Vector2.Dot(q - v[i], normals[i]));
                return best;
            };
        } 
        static Func<Vector2, float> Spike(Vector2 c, float angle, float rBase, float rTip, float halfWidthRad)
        {
            Vector2 Dir(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            return Poly(c + Dir(angle - halfWidthRad)*rBase, c + Dir(angle)*rTip, c + Dir(angle + halfWidthRad)*rBase);
        }

        class Painter
        {
            readonly int n; readonly float pix;
            public readonly Color[] px;
            public Painter(int n) { this.n = n; pix = 2f / n; px = new Color[n * n]; }

            // so it never sits perfectly on the colour, like a pencil line over coloured-in paper
            public float wobble;
            public int seed;
            float Wob(Vector2 q, int salt)
            {
                if (wobble <= 0f) return 0f;
                const float f = 7f;
                return (Mathf.PerlinNoise(q.x * f + seed * 13.1f + salt * 7.7f + 50f, q.y * f + seed * 3.7f + salt * 1.3f + 50f) - 0.5f) * 2f * wobble;
            }

            public void Fill(Func<Vector2, float> sdf, Color c, float outline = 0f) 
            {
                if (outline > 0f)
                {
                    FillRaw(q => sdf(q) - outline, Ink, 1);
                    if(wobble > 0f) FillRaw(q => sdf(q) - outline * 0.7f, new Color(Ink.r, Ink.g, Ink.b, 0.35f), 3); // second sketchy pass
                }
                FillRaw(sdf, c, 2);
            }

            void FillRaw(Func<Vector2, float> sdf, Color c, int salt)
            {
                if (c.a <= 0f) return;
                for (int y = 0; y < n; y++)
                for (int x=0; x < n; x++)
                {
                    var q=new Vector2((x + 0.5f) * pix - 1f, (y + 0.5f) * pix - 1f);
                    float a = Mathf.Clamp01(0.5f - (sdf(q) + Wob(q, salt)) / pix) * c.a;
                    if (a <= 0f) continue;
                    Blend(y * n + x, c, a);
                }
            }

            public void Hatch(Func<Vector2, float> region, Color c, float spacing, float angleDeg, float width)
            {
                float ang = angleDeg * Mathf.Deg2Rad;
                var dir=new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                for (int y=0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var q = new Vector2((x + 0.5f) * pix - 1f, (y + 0.5f) * pix - 1f);
                    if(region(q) > 0f) continue;
                    float u=Vector2.Dot(q, dir) / spacing + (Mathf.PerlinNoise(q.x * 9f, q.y * 9f) - 0.5f) * 0.6f;
                    float dLine = Mathf.Abs(u - Mathf.Round(u)) * spacing;
                    float a = Mathf.Clamp01(0.5f - (dLine - width) / pix) * c.a;
                    if (a > 0f) Blend(y * n + x, c, a);
                }
            }

            // Paper / coloured-pencil grain over everything drawn so far.
            public void Grain()
            {
                for(int y = 0; y < n; y++)
                for(int x = 0; x < n; x++) 
                {
                    int i = y * n + x;
                    var c = px[i];
                    if(c.a <= 0f) continue;
                    float g = 0.93f + 0.07f * Mathf.PerlinNoise(x * 0.4f + seed, y * 0.4f) + (Hash(x, y) - 0.5f) * 0.05f;
                    px[i] = new Color(Mathf.Clamp01(c.r * g), Mathf.Clamp01(c.g * g), Mathf.Clamp01(c.b * g), c.a);
                }
            }

            static float Hash(int x, int y)
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13))*1274126177u;
                return (h & 0xFFFF) / 65535f;
            }

            public void Soft(Color c)
            {
                for(int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) 
                {
                    var q = new Vector2((x + 0.5f)*pix - 1f, (y + 0.5f)*pix - 1f);
                    float k = Mathf.Clamp01(1f - q.magnitude);
                    Blend(y * n + x, c, c.a * k * k * 2f);
                }
            }

            void Blend(int i, Color c, float a)
            {
                a = Mathf.Clamp01(a);
                var d = px[i];
                float oa = a + d.a * (1f - a);
                if(oa <= 0f) return;
                px[i] = new Color((c.r * a + d.r * d.a * (1f - a)) / oa,
                                  (c.g*a + d.g*d.a*(1f - a)) / oa,
                                  (c.b * a + d.b * d.a * (1f - a)) / oa, oa);
            }
        }
    }
}
