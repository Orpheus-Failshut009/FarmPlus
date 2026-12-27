using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmPlus.FishTrap
{
    /// <summary>
    /// 見た目づくり。ゲームの絵（魚取り・薬草・赤薬草・ヒル）を組み合わせて、新しい絵をその場で作る。
    /// 絵のファイルは同梱しない（ゲームの絵をもとに、起動中に作る）。
    ///  改 = 魚取りをオレンジにして、薬草・赤薬草を6本編み込む
    ///  極 = ヒルに、左右反転した改を体の曲線に沿わせてかぶせ、全体を紫（上が明るく下が濃いグラデーション）に
    /// </summary>
    internal static class Art
    {
        // ---------- 画像（左上が原点、y は下向き） ----------
        internal sealed class Img
        {
            public int W, H; public Color[] P;
            public Img(int w, int h) { W = w; H = h; P = new Color[w * h]; }
            public Color this[int x, int y] { get => P[y * W + x]; set => P[y * W + x] = value; }
            public Img Copy() { var c = new Img(W, H); Array.Copy(P, c.P, P.Length); return c; }

            /// <summary>a がしきい値より大きい所の範囲（x0,y0,x1,y1：x1・y1 は含まない）</summary>
            public RectInt BBox(float th = 0f)
            {
                int x0 = W, y0 = H, x1 = -1, y1 = -1;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        if (P[y * W + x].a > th) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                return x1 < 0 ? new RectInt(0, 0, W, H) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            }

            /// <summary>双一次補間で色を取る（範囲外は透明）</summary>
            public Color Sample(float u, float v)
            {
                float fx = u * W - 0.5f, fy = v * H - 0.5f;
                int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
                float tx = fx - x0, ty = fy - y0;
                Color c00 = Get(x0, y0), c10 = Get(x0 + 1, y0), c01 = Get(x0, y0 + 1), c11 = Get(x0 + 1, y0 + 1);
                // 色は不透明度で重み付け（透明な所の色がにじまないように）
                float w00 = (1 - tx) * (1 - ty) * c00.a, w10 = tx * (1 - ty) * c10.a, w01 = (1 - tx) * ty * c01.a, w11 = tx * ty * c11.a;
                float a = w00 + w10 + w01 + w11;
                if (a <= 1e-5f) return new Color(0, 0, 0, 0);
                var c = (c00 * w00 + c10 * w10 + c01 * w01 + c11 * w11) / a;
                c.a = a;
                return c;
            }
            private Color Get(int x, int y) => (x < 0 || y < 0 || x >= W || y >= H) ? new Color(0, 0, 0, 0) : P[y * W + x];
        }

        /// <summary>dst の上に src を重ねる（普通のアルファ合成）</summary>
        private static Color Over(Color d, Color s)
        {
            if (s.a <= 0f) return d;
            float a = s.a + d.a * (1f - s.a);
            if (a <= 0f) return d;
            return new Color(
                (s.r * s.a + d.r * d.a * (1f - s.a)) / a,
                (s.g * s.a + d.g * d.a * (1f - s.a)) / a,
                (s.b * s.a + d.b * d.a * (1f - s.a)) / a, a);
        }

        private static void Over(Img dst, Img src)
        {
            for (int i = 0; i < dst.P.Length; i++) dst.P[i] = Over(dst.P[i], src.P[i]);
        }

        /// <summary>
        /// src を、中心 (cx, cy)（ピクセル）・幅 w・高さ h・angle 度（反時計回り）で dst に重ねる。
        /// 縮小がきれいになるよう 3×3 で取って平均する。
        /// </summary>
        private static void Paste(Img dst, Img src, float cx, float cy, float w, float h, float angle)
        {
            float rad = angle * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            int r = Mathf.CeilToInt(Mathf.Sqrt(w * w + h * h) / 2f) + 1;
            for (int y = Mathf.Max(0, (int)cy - r); y < Mathf.Min(dst.H, (int)cy + r + 1); y++)
                for (int x = Mathf.Max(0, (int)cx - r); x < Mathf.Min(dst.W, (int)cx + r + 1); x++)
                {
                    Color acc = new Color(0, 0, 0, 0); float wa = 0f;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float px = x + (sx + 0.5f) / 3f - cx, py = y + (sy + 0.5f) / 3f - cy;
                            // 画面上で反時計回りに回した絵 → 元の絵の点へ戻す（y 下向き）
                            float qx = px * cos - py * sin, qy = px * sin + py * cos;
                            float u = qx / w + 0.5f, v = qy / h + 0.5f;
                            if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                            var c = src.Sample(u, v);
                            acc.r += c.r * c.a; acc.g += c.g * c.a; acc.b += c.b * c.a; wa += c.a;
                        }
                    if (wa <= 1e-5f) continue;
                    var col = new Color(acc.r / wa, acc.g / wa, acc.b / wa, wa / 9f);
                    dst[x, y] = Over(dst[x, y], col);
                }
        }

        private static Img Mirror(Img s)
        {
            var m = new Img(s.W, s.H);
            for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) m[x, y] = s[s.W - 1 - x, y];
            return m;
        }

        // ---------- 色 ----------
        /// <summary>色相を hue に、彩度を satMin 以上に、明るさを vMul 倍に（改のオレンジ）</summary>
        private static void Recolor(Img im, float hue, float satMin, float vMul)
        {
            for (int i = 0; i < im.P.Length; i++)
            {
                var c = im.P[i];
                if (c.a < 3f / 255f) continue;
                Color.RGBToHSV(c, out _, out var s, out var v);
                var n = Color.HSVToRGB(hue, Mathf.Max(s, satMin), Mathf.Min(1f, v * vMul));
                n.a = c.a; im.P[i] = n;
            }
        }

        /// <summary>紫のグラデーション（上が明るく、下が濃い）。範囲は絵の見えている所</summary>
        private static void PurpleGradient(Img im)
        {
            var bb = im.BBox(30f / 255f);
            for (int y = 0; y < im.H; y++)
                for (int x = 0; x < im.W; x++)
                {
                    var c = im[x, y];
                    if (c.a < 3f / 255f) continue;
                    float w = Mathf.Clamp01((y - bb.y) / (float)Mathf.Max(1, bb.height - 1));
                    Color.RGBToHSV(c, out _, out var s, out var v);
                    float sat = Mathf.Lerp(0.45f, 0.80f, w);
                    if (s < 0.12f) sat *= 0.6f;
                    var n = Color.HSVToRGB(0.79f, Mathf.Clamp01(sat), Mathf.Min(1f, v * Mathf.Lerp(1.2f, 0.75f, w)));
                    n.a = c.a; im[x, y] = n;
                }
        }

        // ---------- 改 ----------
        // 葉の置き方：魚取りの見えている範囲を 0〜1 とした位置・幅に対する大きさ・角度（反時計回り）
        // 薬草=0 / 赤薬草=1
        private static readonly (int herb, float cx, float cy, float size, float angle)[] PlusLeaves =
        {
            (0, 0.27f, 0.50f,   0.46f, -80f),
            (1, 0.45f, 0.50f,   0.42f, -98f),
            (0, 0.63f, 0.4733f, 0.42f, -82f),
            (1, 0.80f, 0.50f,   0.38f, -96f),
            (1, 0.50f, 0.1133f, 0.34f, -92f),   // 上の縁
            (0, 0.48f, 0.9133f, 0.3502f, -88f), // 下の縁
        };

        /// <summary>魚取りの絵を改にする：オレンジにして、葉を編み込む（葉ごとに縦の帯で魚取りを上に戻す）</summary>
        internal static Img MakePlus(Img trap, Img[] herbs, float sizeRef = 256f)
        {
            var baseImg = trap.Copy();
            Recolor(baseImg, 0.075f, 0.75f, 1.15f);
            var bb = baseImg.BBox();
            float k = bb.width / sizeRef;               // アイコン（幅256）と同じ見た目になるよう、帯の幅も合わせる
            int band = Mathf.Max(1, Mathf.RoundToInt(10 * k)), gap = Mathf.Max(1, Mathf.RoundToInt(22 * k));
            var im = baseImg.Copy();
            for (int i = 0; i < PlusLeaves.Length; i++)
            {
                var (hi, cx, cy, size, ang) = PlusLeaves[i];
                var herb = herbs[hi];
                if (herb == null) continue;
                var layer = new Img(im.W, im.H);
                float w = size * bb.width, h = w * herb.H / herb.W;
                Paste(layer, herb, bb.x + cx * bb.width, bb.y + cy * bb.height, w, h, ang);
                Over(im, layer);
                int off = i % 2 == 0 ? 0 : band;
                for (int y = 0; y < im.H; y++)
                    for (int x = 0; x < im.W; x++)
                    {
                        int m = x - off;
                        if (m < 0 || m % (band + gap) >= band) continue;
                        if (layer[x, y].a <= 10f / 255f) continue;
                        im[x, y] = Over(im[x, y], baseImg[x, y]);
                    }
            }
            return im;
        }

        // ---------- 極 ----------
        /// <summary>ヒルの絵に、左右反転した改をヒルの体の曲線に沿わせてかぶせ、紫のグラデーションに</summary>
        internal static Img MakeMax(Img leech, Img plus)
        {
            int W = leech.W, H = leech.H;
            float S = W / 256f;
            // 改（反転）を、幅 0.52・高さ 0.65 の比率で (0.52, 0.48) に
            var layer = new Img(W, H);
            var p = Mirror(plus);
            float w = W * 0.52f, h = W * 0.65f * p.H / p.W;
            Paste(layer, p, W * 0.52f, H * 0.48f, w, h, 0f);

            // ヒルの体：列ごとの中心と太さ（いちばん長い不透明の並び）、31 列の移動平均でなめらかに
            var cen = new float[W]; var thk = new float[W]; var has = new bool[W];
            for (int x = 0; x < W; x++)
            {
                int bs = -1, bl = 0, s = -1;
                for (int y = 0; y <= H; y++)
                {
                    bool on = y < H && leech[x, y].a > 200f / 255f;
                    if (on && s < 0) s = y;
                    if (!on && s >= 0) { if (y - s > bl) { bl = y - s; bs = s; } s = -1; }
                }
                if (bl >= 2) { has[x] = true; cen[x] = bs + (bl - 1) / 2f; thk[x] = bl - 1; }
            }
            Fill(cen, has); Fill(thk, has);
            int rad = Mathf.Max(1, Mathf.RoundToInt(15 * S));
            cen = Smooth(cen, rad); thk = Smooth(thk, rad);

            float cy0 = H * 0.48f, t0 = Mathf.Max(1f, thk[Mathf.Min(W - 1, Mathf.RoundToInt(100 * S))]);
            var warped = new Img(W, H);
            for (int x = 0; x < W; x++)
            {
                bool any = false;
                for (int y = 0; y < H; y++) if (layer[x, y].a > 0f) { any = true; break; }
                if (!any) continue;
                float dy = cen[x] - cy0;
                float sc = Mathf.Clamp(thk[x] / t0 * 0.6f + 0.4f, 0.55f, 1f);   // 尻尾側ほど細く
                for (int y = 0; y < H; y++)
                {
                    int iy = Mathf.RoundToInt((y - dy - cy0) / sc + cy0);
                    if (iy >= 0 && iy < H) warped[x, y] = layer[x, iy];
                }
            }
            var im = leech.Copy();
            Over(im, warped);
            PurpleGradient(im);
            return im;
        }

        private static void Fill(float[] a, bool[] has)
        {
            int n = a.Length, first = Array.IndexOf(has, true);
            if (first < 0) return;
            float last = a[first]; int li = first;
            for (int i = 0; i < n; i++)
            {
                if (has[i]) { if (i > li + 1) for (int j = li + 1; j < i; j++) a[j] = Mathf.Lerp(last, a[i], (j - li) / (float)(i - li)); last = a[i]; li = i; }
                else if (i < first) a[i] = a[first];
            }
            for (int i = li + 1; i < n; i++) a[i] = last;
        }

        private static float[] Smooth(float[] a, int r)
        {
            var o = new float[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                float s = 0; for (int j = -r; j <= r; j++) s += a[Mathf.Clamp(i + j, 0, a.Length - 1)];
                o[i] = s / (2 * r + 1);
            }
            return o;
        }

        // ---------- ゲームの絵との行き来 ----------
        /// <summary>読めない絵（ゲームの絵）を、読み書きできる形に写す。絵がまだ読み込まれていなければ null</summary>
        internal static Img Read(Sprite s)
        {
            if (s == null || s.texture == null) return null;
            try
            {
                var im = ReadBlit(s);
                if (im != null) return im;
            }
            catch (Exception e)
            {
                Plugin.Log.LogInfo($"art: {s.name} direct read failed ({e.Message.Split('\n')[0]}), tex={s.texture.name} {s.texture.width}x{s.texture.height} {s.texture.graphicsFormat} rect={s.rect} packed={s.packed} — drawing with a camera instead");
            }
            return ReadCamera(s);
        }

        /// <summary>
        /// 絵をカメラで描いて読み取る（まとめ絵・詰め込み配置の絵でも読める）。
        /// Sprites/Default は色に不透明度を掛けて書くので、読んだあとで割り戻す。
        /// </summary>
        private static Img ReadCamera(Sprite s)
        {
            int w = Mathf.Max(1, Mathf.RoundToInt(s.rect.width)), h = Mathf.Max(1, Mathf.RoundToInt(s.rect.height));
            const int layer = 31;
            var root = new GameObject("FTP_ArtCam");
            var prevActive = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                root.transform.position = new Vector3(20000f, 20000f, 0f);
                var go = new GameObject("spr"); go.layer = layer;
                go.transform.SetParent(root.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = s;
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) sr.sharedMaterial = new Material(sh);
                // 絵の四角全体（基準点から見た範囲、ワールド単位）。詰め込み配置の絵は bounds が四角より小さいので使わない
                float ppu = s.pixelsPerUnit;
                float left = -s.pivot.x / ppu, bottom = -s.pivot.y / ppu, ww = s.rect.width / ppu, hh = s.rect.height / ppu;
                var camGo = new GameObject("cam"); camGo.transform.SetParent(root.transform, false);
                camGo.transform.localPosition = new Vector3(left + ww / 2f, bottom + hh / 2f, -10f);
                var cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = hh / 2f;
                cam.aspect = ww / Mathf.Max(1e-5f, hh);
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 100f;
                cam.allowHDR = false; cam.allowMSAA = false;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t.Apply();
                var px = t.GetPixels();
                UnityEngine.Object.Destroy(t);
                if (sr.sharedMaterial != null) UnityEngine.Object.Destroy(sr.sharedMaterial);
                var im = new Img(w, h);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var c = px[(h - 1 - y) * w + x];
                        if (c.a > 1e-4f) { c.r = Mathf.Clamp01(c.r / c.a); c.g = Mathf.Clamp01(c.g / c.a); c.b = Mathf.Clamp01(c.b / c.a); }
                        im[x, y] = c;
                    }
                Plugin.Log.LogInfo($"art: {s.name} read with camera {w}x{h}");
                return im;
            }
            finally
            {
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                // すぐ消す（Destroy だとこのフレームの終わりまで残り、続けて読む次の絵のカメラに写り込む）
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Img ReadBlit(Sprite s)
        {
            var src = s.texture;
            var rect = s.textureRect;
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(Mathf.RoundToInt(rect.width), Mathf.RoundToInt(rect.height), TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(rect.x, rect.y, t.width, t.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels();
            UnityEngine.Object.Destroy(t);
            var im = new Img(Mathf.RoundToInt(rect.width), Mathf.RoundToInt(rect.height));
            for (int y = 0; y < im.H; y++) Array.Copy(px, (im.H - 1 - y) * im.W, im.P, y * im.W, im.W);   // 上下を入れ替え
            return im;
        }

        internal static Texture2D ToTexture(Img im, FilterMode filter)
        {
            var t = new Texture2D(im.W, im.H, TextureFormat.RGBA32, false);
            var px = new Color[im.P.Length];
            for (int y = 0; y < im.H; y++) Array.Copy(im.P, y * im.W, px, (im.H - 1 - y) * im.W, im.W);
            t.SetPixels(px);
            t.Apply();
            t.filterMode = filter;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        /// <summary>元の絵と同じ基準点・大きさの Sprite にする</summary>
        internal static Sprite ToSprite(Img im, Sprite like, string name)
        {
            var t = ToTexture(im, like.texture != null ? like.texture.filterMode : FilterMode.Bilinear);
            var pivot = new Vector2(like.pivot.x / like.rect.width, like.pivot.y / like.rect.height);
            var sp = Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, like.pixelsPerUnit * t.width / like.rect.width);
            sp.name = name;
            return sp;
        }

        // ---------- アイコン ----------
        internal static Img Herb1, Herb2, PlusIcon, MaxIcon;

        internal static Sprite PlusIconSprite(Sprite trap, Sprite herb1, Sprite herb2)
        {
            var t = Read(trap);
            Herb1 = Read(herb1); Herb2 = Read(herb2);
            if (t == null) return null;
            PlusIcon = MakePlus(t, new[] { Herb1, Herb2 });
            return ToSprite(PlusIcon, trap, trap.name + "_ftp_plus");
        }

        internal static Sprite MaxIconSprite(Sprite leech)
        {
            var l = Read(leech);
            if (l == null || PlusIcon == null) return null;
            MaxIcon = Mirror(MakeMax(l, PlusIcon));   // 口を右向きに（置いたときと同じ向き）
            return ToSprite(MaxIcon, leech, leech.name + "_ftp_ex");
        }

        // ---------- 置いたときの物体 ----------
        private static readonly Dictionary<string, Sprite> worldCache = new Dictionary<string, Sprite>();

        /// <summary>
        /// 置いた魚取りの絵を差し替える。改 = オレンジ＋前側の絵に葉を編み込み、極 = それをさらに紫のグラデーションに。
        /// 置いた物体の絵は、置かれるまで読み込まれていないことがあるので、置かれた物体の側で呼ぶ（WorldSkin）。
        /// </summary>
        internal static bool Reskin(GameObject obj, int grade)
        {
            bool all = true;
            foreach (var r in obj.GetComponentsInChildren<SpriteRenderer>(true))
            {
                var s = r.sprite;
                if (s == null || !s.name.StartsWith("trap_fish_01")) continue;   // 中の魚などは触らない
                string key = s.name + "#" + grade;
                if (!worldCache.TryGetValue(key, out var ns))
                {
                    var im = Read(s);
                    if (im == null) { all = false; continue; }
                    bool front = s.name.EndsWith("_front");
                    if (grade >= 2 && MaxIcon != null)
                    {
                        // 極：手前の絵をアイコンと同じ「改をかぶったヒル」に、奥の絵は消す
                        ns = front ? MaxWorld(im, s) : Blank(s);
                    }
                    else
                    {
                        Img o;
                        if (front && Herb1 != null) o = MakePlus(im, new[] { Herb1, Herb2 });
                        else { o = im.Copy(); Recolor(o, 0.075f, 0.75f, 1.15f); }
                        if (grade >= 2) PurpleGradient(o);
                        ns = ToSprite(o, s, s.name + (grade >= 2 ? "_ftp_ex" : "_ftp_plus"));
                    }
                    worldCache[key] = ns;
                    Plugin.Log.LogInfo($"art: world {key} {im.W}x{im.H} made");
                    Dump("out_world_" + key.Replace('#', '_'), ns);
                }
                r.sprite = ns;
            }
            return all;
        }

        /// <summary>
        /// 極の置いたときの絵：アイコン（改をかぶったヒル、口が右向き）を、魚取りの手前の絵の幅の 1.15 倍に合わせ、
        /// 下端をそろえて置く。はみ出す分だけ絵を広げ、基準点は元の絵と同じ場所に保つ。
        /// </summary>
        private static Sprite MaxWorld(Img front, Sprite like)
        {
            var icon = MaxIcon;   // もう口が右向き
            var fb = front.BBox(0.1f);
            var ib = icon.BBox(0.1f);
            float k = fb.width * 1.15f / ib.width;
            float w = icon.W * k, h = icon.H * k;
            // アイコン全体を置く中心（左上原点・手前の絵の座標）
            float cx = fb.x + fb.width / 2f + (icon.W / 2f - (ib.x + ib.width / 2f)) * k;
            float cy = (fb.y + fb.height) - (ib.y + ib.height - icon.H / 2f) * k;
            int ml = Mathf.CeilToInt(Mathf.Max(0f, w / 2f - cx)) + 2, mr = Mathf.CeilToInt(Mathf.Max(0f, cx + w / 2f - front.W)) + 2;
            int mt = Mathf.CeilToInt(Mathf.Max(0f, h / 2f - cy)) + 2, mb = Mathf.CeilToInt(Mathf.Max(0f, cy + h / 2f - front.H)) + 2;
            var o = new Img(front.W + ml + mr, front.H + mt + mb);
            Paste(o, icon, cx + ml, cy + mt, w, h, 0f);
            // 余白を切り詰める（基準点のずれも合わせる）
            var ob = o.BBox(0f);
            var c = new Img(ob.width, ob.height);
            for (int y = 0; y < ob.height; y++) for (int x = 0; x < ob.width; x++) c[x, y] = o[ob.x + x, ob.y + y];
            // 元の基準点（左下原点のピクセル）を新しい絵の座標へ
            float px = like.pivot.x + ml - ob.x;
            float pyTop = (like.rect.height - like.pivot.y) + mt - ob.y;   // 上からの距離
            float py = c.H - pyTop;
            var t = ToTexture(c, like.texture != null ? like.texture.filterMode : FilterMode.Bilinear);
            var sp = Sprite.Create(t, new Rect(0, 0, c.W, c.H), new Vector2(px / c.W, py / c.H), like.pixelsPerUnit);
            sp.name = like.name + "_ftp_ex";
            return sp;
        }

        private static Sprite Blank(Sprite like)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.SetPixels(new[] { Color.clear, Color.clear, Color.clear, Color.clear }); t.Apply();
            var sp = Sprite.Create(t, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), like.pixelsPerUnit);
            sp.name = like.name + "_ftp_blank";
            return sp;
        }

        // ---------- 確認用 ----------
        private static string DumpDir => System.IO.Path.Combine(BepInEx.Paths.PluginPath, "FarmPlus", "art_dump", "fishtrap");

        /// <summary>確認用：絵を PNG に書き出す（BepInEx\plugins\FarmPlus\art_dump\fishtrap）</summary>
        internal static void Dump(string name, Sprite s)
        {
            if (s == null || !Plugin.DumpArt.Value) return;
            try
            {
                var im = Read(s);
                if (im == null) { Plugin.Log.LogInfo($"art: dump {name} skipped (texture not loaded yet)"); return; }
                System.IO.Directory.CreateDirectory(DumpDir);
                var t = ToTexture(im, FilterMode.Bilinear);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(DumpDir, name + ".png"), t.EncodeToPNG());
                UnityEngine.Object.Destroy(t);
                Plugin.Log.LogInfo($"art: dumped {name} ({s.name} {s.rect.width}x{s.rect.height}, pivot {s.pivot.x:0},{s.pivot.y:0})");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"art: dump {name} failed: {e.Message}"); }
        }
    }

    /// <summary>置いた改・極に付ける。絵が読み込まれたら差し替える（読めるまで数回やり直す）</summary>
    internal class WorldSkin : MonoBehaviour
    {
        public int grade;
        private int tries;

        private void Start() => Try();
        private void Update() { if (tries > 0 && tries < 30) Try(); }

        private void Try()
        {
            tries++;
            bool ok;
            try { ok = Art.Reskin(gameObject, grade); }
            catch (Exception e) { Plugin.Log.LogWarning("art: reskin failed: " + e.Message); ok = true; }
            if (ok) { tries = 1000; enabled = false; }
            else if (tries == 29) Plugin.Log.LogWarning("art: world sprite not readable, keeping original look");
        }
    }
}
