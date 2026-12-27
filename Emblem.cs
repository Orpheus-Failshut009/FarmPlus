using System.Collections.Generic;
using System;
using Spine.Unity;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// 牛舎・養鮫場のアイコンを、養豚場のアイコン（灰色の丸に、金縁・黒塗りの豚の顔の紋章）から作る。
    ///  1. 丸の内側を、まわりの灰色のグラデーションで塗りつぶして豚の顔を消す
    ///  2. ミルキー・サメの姿（ゲームの絵）を切り抜いて、黒塗り＋金の縁取り＋金の線（模様）の紋章にして描き込む
    /// 絵のファイルは同梱しない（ゲームの絵から、起動中に作る）
    /// </summary>
    internal static class Emblem
    {
        private static readonly Color Black = new Color(0.10f, 0.08f, 0.06f, 1f);
        private static readonly Color Dark = new Color(0.28f, 0.17f, 0.05f, 1f);
        private static readonly Color GoldTop = new Color(1.00f, 0.86f, 0.25f, 1f);
        private static readonly Color GoldBottom = new Color(0.88f, 0.55f, 0.06f, 1f);

        internal static Sprite Make(Sprite baseIcon, Art.Img figure, bool faceRight, string name)
        {
            var bg = Art.Read(baseIcon);
            if (bg == null || figure == null) return null;
            var o = bg.Copy();
            int W = o.W, H = o.H;
            float cx = W / 2f, cy = H / 2f;
            var bb = o.BBox(0.5f);
            float R = Math.Max(bb.width, bb.height) / 2f;
            float rIn = R * 0.80f;

            // ---- 1. 丸の内側を灰色で塗りなおす（行ごとに、灰色の画素の平均色を取ってグラデーションに）----
            var rowCol = new Color[H]; var has = new bool[H];
            for (int y = 0; y < H; y++)
            {
                Color sum = Color.clear; int n = 0;
                for (int x = 0; x < W; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy > rIn * rIn) continue;
                    var c = o[x, y];
                    Color.RGBToHSV(c, out _, out float sat, out float v);
                    if (c.a > 0.9f && sat < 0.12f && v > 0.35f && v < 0.92f) { sum += c; n++; }
                }
                if (n > 3) { rowCol[y] = sum / n; has[y] = true; }
            }
            Fill(rowCol, has);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d > rIn) continue;
                    float t = Mathf.Clamp01(rIn - d);   // 縁は1画素ぶん、元の絵となじませる
                    var g = rowCol[y]; g.a = 1f;
                    o[x, y] = Color.Lerp(o[x, y], g, t);
                }

            // ---- 2. 姿を切り抜いて紋章にする ----
            var fig = faceRight ? figure : Mirror(figure);
            var fb = fig.BBox(0.3f);
            float box = rIn * 1.45f;                                   // 紋章の大きさ（丸の内側に収める）
            float k = box / Math.Max(fb.width, fb.height);
            int fw = Math.Max(1, Mathf.RoundToInt(fb.width * k)), fh = Math.Max(1, Mathf.RoundToInt(fb.height * k));
            int ox = Mathf.RoundToInt(cx - fw / 2f), oy = Mathf.RoundToInt(cy - fh / 2f);
            // 紋章の大きさに縮めた姿（不透明度と明るさ）
            var mask = new float[W * H]; var lum = new float[W * H];
            for (int y = 0; y < fh; y++)
                for (int x = 0; x < fw; x++)
                {
                    int X = ox + x, Y = oy + y;
                    if (X < 0 || Y < 0 || X >= W || Y >= H) continue;
                    var c = fig.Sample((fb.x + (x + 0.5f) / k) / fig.W, (fb.y + (y + 0.5f) / k) / fig.H);
                    mask[Y * W + X] = c.a;
                    lum[Y * W + X] = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                }
            var gold = Dilate(mask, W, H, 5);
            var edge = Dilate(mask, W, H, 8);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    var goldC = Color.Lerp(GoldTop, GoldBottom, (float)y / H);
                    if (edge[i] > 0.5f) o[x, y] = Color.Lerp(o[x, y], Dark, Mathf.Clamp01(edge[i]));
                    if (gold[i] > 0.5f) o[x, y] = Color.Lerp(o[x, y], goldC, Mathf.Clamp01(gold[i]));
                    if (mask[i] > 0.5f)
                    {
                        // 姿の中は黒。元の絵の線（明るさが急に変わる所）を金で描いて、形が分かるようにする
                        float gx = L(lum, mask, W, H, x + 1, y) - L(lum, mask, W, H, x - 1, y);
                        float gy = L(lum, mask, W, H, x, y + 1) - L(lum, mask, W, H, x, y - 1);
                        float e = Mathf.Clamp01((Mathf.Sqrt(gx * gx + gy * gy) - 0.18f) * 4f);
                        o[x, y] = Color.Lerp(Black, goldC, e * 0.9f);
                    }
                }
            var t2 = Art.ToTexture(o, FilterMode.Bilinear);
            var sp = Sprite.Create(t2, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), baseIcon.pixelsPerUnit * W / baseIcon.rect.width);
            sp.name = name;
            return sp;
        }

        private static float L(float[] lum, float[] mask, int W, int H, int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return 0f;
            int i = y * W + x;
            return mask[i] > 0.5f ? lum[i] : 0f;   // 姿の外は暗い扱い（輪郭の内側にも線が出る）
        }

        private static float[] Dilate(float[] m, int W, int H, int r)
        {
            var o = new float[m.Length];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float best = 0f;
                    for (int dy = -r; dy <= r && best < 1f; dy++)
                    {
                        int Y = y + dy; if (Y < 0 || Y >= H) continue;
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int X = x + dx; if (X < 0 || X >= W) continue;
                            if (dx * dx + dy * dy > r * r) continue;
                            float v = m[Y * W + X]; if (v > best) best = v;
                        }
                    }
                    o[y * W + x] = best;
                }
            return o;
        }

        private static void Fill(Color[] a, bool[] has)
        {
            int first = Array.IndexOf(has, true);
            if (first < 0) { for (int i = 0; i < a.Length; i++) a[i] = new Color(0.6f, 0.6f, 0.6f, 1f); return; }
            int prev = -1;
            for (int i = 0; i < a.Length; i++)
            {
                if (!has[i]) continue;
                if (prev < 0) for (int j = 0; j < i; j++) a[j] = a[i];
                else for (int j = prev + 1; j < i; j++) a[j] = Color.Lerp(a[prev], a[i], (float)(j - prev) / (i - prev));
                prev = i;
            }
            for (int j = prev + 1; j < a.Length; j++) a[j] = a[prev];
        }

        private static Art.Img Mirror(Art.Img s)
        {
            var o = new Art.Img(s.W, s.H);
            for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) o[s.W - 1 - x, y] = s[x, y];
            return o;
        }

        /// <summary>
        /// Spine のキャラ（動物）の姿をカメラで描いて読み取る。
        /// 画面外に一時的に出して、決まったポーズ（立ち姿など）にしてから写す
        /// </summary>
        internal static Art.Img RenderSpine(SkeletonDataAsset asset, string skin, string anim, int size = 512)
        {
            if (asset == null) return null;
            const int layer = 31;
            var root = new GameObject("FP_SpineCam");
            var prev = RenderTexture.active;
            RenderTexture rt = null;
            try
            {
                root.transform.position = new Vector3(30000f, 30000f, 0f);
                var sa = SkeletonAnimation.NewSkeletonAnimationGameObject(asset);
                sa.transform.SetParent(root.transform, false);
                sa.gameObject.layer = layer;
                // まず元のやり方（作ったままの骨組みにスキンを当てる）。絵が出なければ、絵のあるほかのスキンを順に試す（クモなど）
                var mr = sa.GetComponent<MeshRenderer>();
                var cands = new List<string> { skin };
                foreach (var sk in sa.Skeleton.Data.Skins) if (sk.Attachments.Count > 0 && !cands.Contains(sk.Name)) cands.Add(sk.Name);
                if (!string.IsNullOrEmpty(anim) && sa.Skeleton.Data.FindAnimation(anim) != null) sa.AnimationState.SetAnimation(0, anim, true);
                Bounds b = default;
                bool found = false;
                foreach (var cand in cands)
                {
                    if (!string.IsNullOrEmpty(cand) && sa.Skeleton.Data.FindSkin(cand) != null) { sa.Skeleton.SetSkin(cand); sa.Skeleton.SetSlotsToSetupPose(); }
                    sa.Update(0f);
                    sa.LateUpdate();
                    b = mr.bounds;
                    if (b.size.x > 0f && b.size.y > 0f) { found = true; if (cand != skin) Plugin.Log.LogInfo($"art: spine {asset.name} drawn with skin '{cand}'"); break; }
                }
                if (!found) { Plugin.Log.LogWarning($"art: spine bounds empty ({asset.name}, skins tried: {string.Join(",", cands.ToArray())})"); return null; }
                float aspect = b.size.x / b.size.y;
                int w = aspect >= 1f ? size : Mathf.Max(1, Mathf.RoundToInt(size * aspect));
                int h = aspect >= 1f ? Mathf.Max(1, Mathf.RoundToInt(size / aspect)) : size;
                rt = RenderTexture.GetTemporary(w, h, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var camGo = new GameObject("cam"); camGo.transform.SetParent(root.transform, false);
                camGo.transform.position = new Vector3(b.center.x, b.center.y, b.center.z - 50f);
                var cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = b.size.y / 2f * 1.04f;
                cam.aspect = aspect;
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 200f;
                cam.allowHDR = false; cam.allowMSAA = false;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t.Apply();
                var px = t.GetPixels();
                UnityEngine.Object.Destroy(t);
                var im = new Art.Img(w, h);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var c = px[(h - 1 - y) * w + x];
                        if (c.a > 1e-4f) { c.r = Mathf.Clamp01(c.r / c.a); c.g = Mathf.Clamp01(c.g / c.a); c.b = Mathf.Clamp01(c.b / c.a); }
                        im[x, y] = c;
                    }
                Plugin.Log.LogInfo($"art: spine {asset.name} ({anim}) rendered {w}x{h}");
                return im;
            }
            catch (Exception e) { Plugin.Log.LogWarning("art: spine render failed: " + e.Message); return null; }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
