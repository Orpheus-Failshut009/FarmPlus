using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// 調査用：養豚場（と牛舎・養鮫場）の見た目がどうできているかを調べて書き出す。
    ///  - 置いた物体の中身（子の物体・絵の部品・絵の名前と大きさ）を art_dump\farm_parts.txt に
    ///  - 使われている絵とアイコンを PNG で art_dump に
    /// 絵の読み取り方は Fish Trap Plus と同じ（直接読めなければカメラで描いて読む）
    /// </summary>
    internal static class Art
    {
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
            var root = new GameObject("FP_ArtCam");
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

        private static string DumpDir => System.IO.Path.Combine(BepInEx.Paths.PluginPath, "FarmPlus", "art_dump");
        private static readonly HashSet<string> done = new HashSet<string>();

        internal static void DumpSprite(string name, Sprite s)
        {
            if (s == null || !done.Add("png:" + name)) return;
            try
            {
                var im = Read(s);
                if (im == null) { Plugin.Log.LogInfo($"art: {name} not readable"); return; }
                System.IO.Directory.CreateDirectory(DumpDir);
                var t = ToTexture(im, FilterMode.Bilinear);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(DumpDir, name + ".png"), t.EncodeToPNG());
                UnityEngine.Object.Destroy(t);
                Plugin.Log.LogInfo($"art: dumped {name} ({s.name} {s.rect.width}x{s.rect.height} ppu={s.pixelsPerUnit} pivot={s.pivot} tex={s.texture?.name} packed={s.packed})");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"art: dump {name} failed: {e.Message}"); }
        }

        /// <summary>置いてある物体の中身を書き出す（物体の種類ごとに1回）</summary>
        internal static void Probe(GameObject obj, string key)
        {
            if (obj == null || !done.Add("obj:" + key)) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine($"# {key}  ({obj.name})");
                sb.AppendLine("# depth name [active] / components / sprite: name size ppu pivot color sortingLayer order");
                Walk(obj.transform, 0, sb, key);
                System.IO.Directory.CreateDirectory(DumpDir);
                System.IO.File.AppendAllText(System.IO.Path.Combine(DumpDir, "farm_parts.txt"), sb.ToString() + "\n");
                Plugin.Log.LogInfo($"art: probed {key}");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"art: probe {key} failed: {e.Message}"); }
        }

        private static void Walk(Transform t, int depth, StringBuilder sb, string key)
        {
            var comps = new List<string>();
            foreach (var c in t.GetComponents<Component>()) if (c != null && !(c is Transform)) comps.Add(c.GetType().Name);
            string line = $"{new string(' ', depth * 2)}{t.name} [{(t.gameObject.activeSelf ? "on" : "off")}] pos={t.localPosition} scale={t.localScale} / {string.Join(",", comps.ToArray())}";
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                var s = sr.sprite;
                line += $" / sprite: {s.name} {s.rect.width}x{s.rect.height} ppu={s.pixelsPerUnit} pivot={s.pivot} color={sr.color} layer={sr.sortingLayerName} order={sr.sortingOrder}";
                DumpSprite(key + "__" + t.name + "__" + s.name, s);
            }
            sb.AppendLine(line);
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), depth + 1, sb, key);
        }
    }

    /// <summary>置いてある養豚場・牛舎・養鮫場を見つけて、1種類につき1回調べる</summary>
    internal class FarmProbe : MonoBehaviour
    {
        private float next; private bool extra;
        private void Update()
        {
            if (!Plugin.DumpArt.Value || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 10f;
            try
            {
                if (!extra && Plugin.MN?.itemMN != null && Plugin.MN?.npcMN?.npcPrefab != null)
                {
                    extra = true;
                    foreach (var k in new[] { "deco_pool_02", "block_water_01" })
                    {
                        var o = Plugin.MN.itemMN.FindItem(k)?.itemObj;
                        if (o != null) Art.Probe(o, "item_" + k);
                    }
                    var sb = new System.Text.StringBuilder("# animals (npcID: data asset / skin / animation / size)\n");
                    foreach (int id in new[] { Animals.Pig, Animals.Milky, Animals.Shark })
                    {
                        var a = Animals.Anim(id);
                        if (a == null) { sb.AppendLine($"{id}: -"); continue; }
                        var d = a.skeletonDataAsset?.GetSkeletonData(true);
                        var names = new List<string>();
                        if (d != null) foreach (var an in d.Animations) names.Add(an.Name);
                        sb.AppendLine($"{id}: {a.skeletonDataAsset?.name} / skin '{a.initialSkinName}' / anim '{a.AnimationName}' / size {Animals.Size(a):0.000} / anims [{string.Join(",", names.ToArray())}]");
                    }
                    System.IO.Directory.CreateDirectory(System.IO.Path.Combine(BepInEx.Paths.PluginPath, "FarmPlus", "art_dump"));
                    System.IO.File.AppendAllText(System.IO.Path.Combine(BepInEx.Paths.PluginPath, "FarmPlus", "art_dump", "farm_parts.txt"), sb.ToString() + "\n");
                }
                var list = Plugin.MN?.buildMN?.workPlaceList;
                if (list == null) return;
                foreach (var wp in list)
                {
                    var key = wp != null ? HarvestBox.KeyOf(wp) : null;
                    if (key != null && Items.IsAnyFarm(key)) Art.Probe(wp.gameObject, key);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("art probe: " + e.Message); }
        }
    }
}
