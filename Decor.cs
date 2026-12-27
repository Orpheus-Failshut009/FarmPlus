using System;
using System.Collections.Generic;
using System.Text;
using Spine.Unity;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// 設備ごとの見た目の指定（床・柵・草・樽・飾り・動物の並び）。
    /// 「見た目の元」は文字で書き、左から順に試して最初に見つかったものを使う：
    ///   layer:desert / layer:forest      … 島（地上）の地面の模様（砂漠・森）
    ///   stage:go=stage_cave01           … その名前のステージ（洞窟など）の床
    ///   stage:npc=31,22                 … その番号の動物・敵がいるステージの床
    ///   stage:name=山                   … 名前にその文字を含むステージの床
    ///   item:res_cactus                 … アイテムの置いたときの姿
    ///   icon:ore_chaos_01               … アイテムのアイコンの絵
    ///   bg:go=stage_cave01:web,thread   … ステージの飾りの絵のうち、名前にその文字を含むもの
    /// </summary>
    internal sealed class Look
    {
        public string[] Ground;
        /// <summary>床の明るさ（1 = 元の模様のまま）</summary>
        public float GroundBright = 1f;
        public bool NoFence, NoWeed, NoBarrel;
        /// <summary>草の代わりに置く物と、その高さ（元の草の高さの何倍か）</summary>
        public string[] Weed; public float WeedH = 1f;
        /// <summary>樽の代わりに置く物と、その高さ（元の樽の高さの何倍か）</summary>
        public string[] Barrel; public float BarrelH = 1f;
        /// <summary>柵のあった奥の2か所に足す飾りと、その高さ（ワールドの長さ）</summary>
        public string[] Extra; public float ExtraH = 1f;
        /// <summary>中の動物の大きさ（今の大きさに掛ける）</summary>
        public float AnimalScale = 1f;
        /// <summary>中の動物の並び（無ければ元の位置で順番に割り当て）</summary>
        public Slot[] Slots;
        /// <summary>消す動物（養豚場の中の何番目か、0 から）</summary>
        public int[] HideAnimals;
        /// <summary>動き（無ければ元の豚の動きに近いもの）</summary>
        public string AnimName;
        /// <summary>何番目かごとの動きの指定（AnimName より優先。null の所は AnimName）</summary>
        public string[] AnimPerIndex;
        /// <summary>表情の動き（3 番目の段で流す。例：Face_rut ＝ 媚薬・指輪のときの顔）</summary>
        public string FaceAnim;
    }

    internal struct Slot
    {
        public int Animal; public float X, Z;
        public Slot(int animal, float x, float z) { Animal = animal; X = x; Z = z; }
    }

    internal static class Decor
    {
        private static ManagersScript MN => Plugin.MN;

        // ---------- 置き換え ----------

        internal static void Apply(Transform farm, Look look, string key)
        {
            var log = new List<string>();
            var ground = farm.Find("farm_01_ground")?.GetComponent<SpriteRenderer>();

            if (look.Ground != null && ground != null)
            {
                var spr = GroundSprite(look.Ground, look.GroundBright, ground.sprite, ground.transform.lossyScale, out string from);
                if (spr != null) { ground.sprite = spr; ground.color = Color.white; log.Add("ground<-" + from); }
                else log.Add("ground: not found (" + string.Join(" / ", look.Ground) + ")");
            }

            var weeds = new List<Transform>(); var fences = new List<Transform>(); Transform barrel = null;
            foreach (Transform t in farm)
            {
                if (t.name.StartsWith("bg_tree_01")) weeds.Add(t);
                else if (t.name.StartsWith("farm_01_fence") || t.name.StartsWith("bridge_01_width")) fences.Add(t);
                else if (t.name.StartsWith("woodbox_01")) barrel = t;
            }

            if (look.Weed != null)
            {
                int n = 0; string from = null;
                foreach (var w in weeds)
                {
                    var r = w.GetComponent<Renderer>();
                    if (r == null || !w.gameObject.activeSelf) continue;
                    var g = Place(look.Weed, farm, r.bounds, r.bounds.size.y * look.WeedH, w, out from);
                    if (g != null) { n++; w.gameObject.SetActive(false); }
                }
                log.Add(n > 0 ? $"weed<-{from} x{n}" : "weed: not found (" + string.Join(" / ", look.Weed) + ")");
            }
            if (look.NoWeed) foreach (var w in weeds) w.gameObject.SetActive(false);

            if (look.Barrel != null && barrel != null && barrel.gameObject.activeSelf)
            {
                var r = barrel.GetComponent<Renderer>();
                string from = null;
                var g = r != null ? Place(look.Barrel, farm, r.bounds, r.bounds.size.y * look.BarrelH, barrel, out from) : null;
                if (g != null) { barrel.gameObject.SetActive(false); log.Add("barrel<-" + from); }
                else log.Add("barrel: not found (" + string.Join(" / ", look.Barrel) + ")");
            }
            if (look.NoBarrel && barrel != null) barrel.gameObject.SetActive(false);

            // 奥の柵の位置（消す前に覚えておく）
            var backs = new List<Bounds>();
            foreach (var f in fences)
                if (f.name.StartsWith("farm_01_fence") && !f.name.StartsWith("farm_01_fence2") && f.GetComponent<Renderer>() != null)
                    backs.Add(f.GetComponent<Renderer>().bounds);
            if (look.NoFence && !Plugin.KeepFences.Value) foreach (var f in fences) f.gameObject.SetActive(false);

            if (look.Extra != null)
            {
                int n = 0; string from = null;
                foreach (var b in backs)
                    if (Place(look.Extra, farm, b, look.ExtraH, null, out from) != null) n++;
                log.Add(n > 0 ? $"extra<-{from} x{n}" : "extra: not found (" + string.Join(" / ", look.Extra) + ")");
            }
            Plugin.Log.LogInfo($"look {key}: {string.Join(", ", log.ToArray())}");
        }

        /// <summary>
        /// 元の物（草・樽など）の位置に、指定の物を置く。高さ h に合わせて縮め、足元を元の物の足元にそろえる
        /// </summary>
        private static GameObject Place(string[] specs, Transform farm, Bounds at, float h, Transform like, out string from)
        {
            from = null;
            foreach (var spec in specs)
            {
                GameObject g = null;
                try { g = Make(spec, farm, like); }
                catch (Exception e) { Plugin.Log.LogWarning($"look: {spec}: {e.Message}"); }
                if (g == null) continue;
                if (!Visual(g, out var b) || b.size.y < 1e-4f) { UnityEngine.Object.Destroy(g); continue; }
                float k = h / b.size.y;
                g.transform.localScale = g.transform.localScale * k;
                Visual(g, out b);
                g.transform.position += new Vector3(at.center.x - b.center.x, at.min.y - b.min.y, at.center.z - b.center.z);
                from = spec;
                return g;
            }
            return null;
        }

        internal static GameObject Make(string spec, Transform farm, Transform like)
        {
            int c = spec.IndexOf(':'); if (c < 0) return null;
            string kind = spec.Substring(0, c), arg = spec.Substring(c + 1);
            switch (kind)
            {
                case "item":
                {
                    var obj = MN?.itemMN?.FindItem(arg)?.itemObj;
                    if (obj == null) return null;
                    bool was = obj.activeSelf;
                    obj.SetActive(false);   // 複製した瞬間にゲームの処理が動き出さないように
                    GameObject g;
                    try { g = UnityEngine.Object.Instantiate(obj, farm); }
                    finally { obj.SetActive(was); }
                    g.name = "FP_" + arg;
                    g.transform.localPosition = Vector3.zero;
                    g.transform.localRotation = Quaternion.identity;
                    Strip(g);
                    g.SetActive(true);
                    return g;
                }
                case "icon":
                {
                    var s = MN?.itemMN?.FindItem(arg)?.itemSprite;
                    return s != null ? SpriteObj(s, null, farm, like) : null;
                }
                case "bg":
                {
                    int c2 = arg.LastIndexOf(':'); if (c2 < 0) return null;
                    int id = Stages.Find(arg.Substring(0, c2));
                    var src = Stages.FindSprite(id, arg.Substring(c2 + 1).Split(','));
                    return src != null ? SpriteObj(src.sprite, src, farm, like) : null;
                }
            }
            return null;
        }

        /// <summary>絵1枚だけの物体を作る（向きは元の物 like か、ステージの絵 src にそろえる）</summary>
        private static GameObject SpriteObj(Sprite s, SpriteRenderer src, Transform farm, Transform like)
        {
            var g = new GameObject("FP_" + s.name);
            g.transform.SetParent(farm, false);
            var sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            if (src != null) { sr.sharedMaterial = src.sharedMaterial; sr.color = src.color; sr.flipX = src.flipX; g.transform.rotation = src.transform.rotation; }
            else if (like != null)
            {
                g.transform.localRotation = like.localRotation;
                var lr = like.GetComponent<SpriteRenderer>();
                if (lr != null) sr.sharedMaterial = lr.sharedMaterial;
            }
            return g;
        }

        // ---------- 床 ----------

        private static readonly Dictionary<string, Sprite> groundCache = new Dictionary<string, Sprite>();

        /// <summary>元の床の形（不透明な所）のまま、模様だけ指定の地面に塗り替えた絵を作る</summary>
        private static Sprite GroundSprite(string[] specs, float bright, Sprite baseSprite, Vector3 lossy, out string from)
        {
            from = null;
            foreach (var spec in specs)
            {
                string ck = spec + "|" + bright.ToString("0.00");
                if (groundCache.TryGetValue(ck, out var cached)) { if (cached != null) { from = spec; return cached; } continue; }
                Sprite made = null;
                try
                {
                    var src = Stages.GroundTexture(spec, out Vector2 tile, out string what);
                    if (src != null)
                    {
                        made = Paint(baseSprite, src, tile, lossy, spec, bright);
                        if (made != null) Plugin.Log.LogInfo($"look: ground {spec} = {what}");
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning($"look: ground {spec}: {e.Message}"); }
                groundCache[ck] = made;
                if (made != null) { from = spec; return made; }
            }
            return null;
        }

        private static Sprite Paint(Sprite baseSprite, Texture src, Vector2 tile, Vector3 lossy, string name, float bright)
        {
            var mask = Art.Read(baseSprite);
            var tex = ReadTex(src, 1024);
            if (mask == null || tex == null) return null;
            // 床の大きさ（ワールドの長さ）。地面の模様は、島の地面と同じ縮尺で敷く
            float gw = baseSprite.rect.width / baseSprite.pixelsPerUnit * Mathf.Abs(lossy.x);
            float gh = baseSprite.rect.height / baseSprite.pixelsPerUnit * Mathf.Abs(lossy.y);
            float tx = Mathf.Max(0.05f, tile.x), ty = Mathf.Max(0.05f, tile.y);
            var outImg = new Art.Img(mask.W, mask.H);
            for (int y = 0; y < mask.H; y++)
                for (int x = 0; x < mask.W; x++)
                {
                    var m = mask[x, y];
                    if (m.a <= 0f) continue;
                    float u = (x + 0.5f) / mask.W * gw / tx, v = (y + 0.5f) / mask.H * gh / ty;
                    var c = tex.Wrap(u, v);
                    // 元の床の明るさの陰影を少しだけ残す（縁の影など）
                    float lum = 0.299f * m.r + 0.587f * m.g + 0.114f * m.b;
                    float shade = Mathf.Lerp(0.8f, 1.1f, Mathf.Clamp01(lum * 1.6f)) * bright;
                    outImg[x, y] = new Color(Mathf.Clamp01(c.r * shade), Mathf.Clamp01(c.g * shade), Mathf.Clamp01(c.b * shade), m.a);
                }
            var t = Art.ToTexture(outImg, FilterMode.Bilinear);
            t.name = "fp_ground_" + name;
            var r = baseSprite.rect;
            var piv = new Vector2(baseSprite.pivot.x / r.width, baseSprite.pivot.y / r.height);
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), piv, baseSprite.pixelsPerUnit * t.width / r.width);
        }

        /// <summary>読み取り禁止の絵でも、いったん描き写して色を読む（大きい絵は max まで縮める）</summary>
        internal static Tex ReadTex(Texture src, int max)
        {
            if (src == null) return null;
            float k = Mathf.Min(1f, (float)max / Mathf.Max(src.width, src.height));
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t.Apply();
                var px = t.GetPixels();
                UnityEngine.Object.Destroy(t);
                return new Tex { W = w, H = h, P = px };
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
        }

        internal sealed class Tex
        {
            public int W, H; public Color[] P;   // 下の行から
            /// <summary>繰り返し模様として色を取る（u・v は絵1枚 = 1）</summary>
            public Color Wrap(float u, float v)
            {
                float fx = (u - Mathf.Floor(u)) * W - 0.5f, fy = (v - Mathf.Floor(v)) * H - 0.5f;
                int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
                float ax = fx - x0, ay = fy - y0;
                Color c00 = At(x0, y0), c10 = At(x0 + 1, y0), c01 = At(x0, y0 + 1), c11 = At(x0 + 1, y0 + 1);
                return Color.Lerp(Color.Lerp(c00, c10, ax), Color.Lerp(c01, c11, ax), ay);
            }
            private Color At(int x, int y) { x = ((x % W) + W) % W; y = ((y % H) + H) % H; return P[y * W + x]; }
        }

        // ---------- 共通 ----------

        /// <summary>見た目（絵・メッシュ）以外の部品を外す。当たり判定・アイテムの情報・ゲームの処理など</summary>
        internal static void Strip(GameObject go)
        {
            var keep = new HashSet<Type> { typeof(Transform), typeof(SpriteRenderer), typeof(MeshRenderer), typeof(MeshFilter), typeof(SkeletonAnimation) };
            foreach (var cr in go.GetComponentsInChildren<CanvasRenderer>(true)) if (cr != null) UnityEngine.Object.DestroyImmediate(cr.gameObject);
            for (int pass = 0; pass < 3; pass++)
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || keep.Contains(c.GetType())) continue;
                    if (c is Collider || c is Rigidbody || c is MonoBehaviour || c is Behaviour)
                        try { UnityEngine.Object.DestroyImmediate(c); } catch { }
                }
        }

        /// <summary>絵・メッシュの範囲（ワールド座標、表示中の物だけ）</summary>
        internal static bool Visual(GameObject go, out Bounds b)
        {
            b = new Bounds(); bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (!(r is SpriteRenderer) && !(r is MeshRenderer)) continue;
                if (r is SpriteRenderer s && s.sprite == null) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }
    }

    /// <summary>ステージ（洞窟・研究所など）と島の地面を調べる</summary>
    internal static class Stages
    {
        private static ManagersScript MN => Plugin.MN;
        private static TerrainManager TM => MN?.gameMN?.mapGen?.terrainMN ?? UnityEngine.Object.FindObjectOfType<TerrainManager>();

        private static GameObject[] Roots(int id)
        {
            var list = MN?.gameMN?.stageList;
            if (list == null || id < 0 || id >= list.Length || list[id] == null) return new GameObject[0];
            return list[id].active ?? new GameObject[0];
        }

        private static string Name(int id)
        {
            var n = MN?.textMN?.stageNames;
            return n != null && id >= 0 && id < n.Length ? n[id] : "";
        }

        private static HashSet<int> Npcs(int id)
        {
            var s = new HashSet<int>();
            foreach (var r in Roots(id))
                if (r != null) foreach (var c in r.GetComponentsInChildren<CommonStates>(true)) s.Add(c.npcID);
            return s;
        }

        /// <summary>「go=名前」「npc=番号,番号」「name=文字」「数字」からステージ番号を探す（無ければ -1）</summary>
        internal static int Find(string q)
        {
            var list = MN?.gameMN?.stageList;
            if (list == null || string.IsNullOrEmpty(q)) return -1;
            if (int.TryParse(q, out int direct)) return direct;
            int e = q.IndexOf('='); if (e < 0) return -1;
            string k = q.Substring(0, e), v = q.Substring(e + 1);
            for (int i = 1; i < list.Length; i++)
            {
                switch (k)
                {
                    case "go":
                        foreach (var r in Roots(i)) if (r != null && r.name == v) return i;
                        break;
                    case "name":
                        if (Name(i).Contains(v)) return i;
                        break;
                    case "npc":
                        var have = Npcs(i);
                        foreach (var p in v.Split(',')) if (int.TryParse(p, out int n) && have.Contains(n)) return i;
                        break;
                }
            }
            return -1;
        }

        /// <summary>地面の模様と、その模様1枚の大きさ（ワールドの長さ）</summary>
        internal static Texture GroundTexture(string spec, out Vector2 tile, out string what)
        {
            tile = new Vector2(4f, 4f); what = null;
            int c = spec.IndexOf(':'); if (c < 0) return null;
            string kind = spec.Substring(0, c), arg = spec.Substring(c + 1);
            if (kind == "layer")
            {
                int layer = OverworldLayer(arg);
                return Layer(TM?.terrains != null && TM.terrains.Length > 0 ? TM.terrains[0] : null, layer, out tile, out what);
            }
            if (kind == "itemfloor")
            {
                // itemfloor:<アイテム> … 置き物（ラボのプラットフォームなど）の床の絵を、その大きさで敷き詰める
                var obj = MN?.itemMN?.FindItem(arg)?.itemObj;
                if (obj == null) return null;
                Renderer best = null; float area = 0f;
                foreach (var r in obj.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is SpriteRenderer sr0 && sr0.sprite != null) && !(r is MeshRenderer)) continue;
                    var b = r.bounds; float ar = b.size.x * Mathf.Max(b.size.z, b.size.y);
                    if (ar > area) { area = ar; best = r; }
                }
                if (best is SpriteRenderer sr)
                {
                    var im = Art.Read(sr.sprite);
                    if (im == null) return null;
                    var b = sr.bounds;
                    tile = new Vector2(Mathf.Max(0.3f, b.size.x), Mathf.Max(0.3f, b.size.z > 0.05f ? b.size.z : b.size.y));
                    var t = Art.ToTexture(im, FilterMode.Bilinear);
                    what = $"item {arg} sprite {sr.sprite.name} {im.W}x{im.H} tile {tile}";
                    return t;
                }
                if (best is MeshRenderer mr)
                {
                    var t = Shoot(mr, out tile);
                    if (t != null) what = $"item {arg} mesh '{mr.name}' tile {tile}";
                    return t;
                }
                return null;
            }
            if (kind == "floor")
            {
                // floor:<ステージ>:<名前の一部> … ステージの床の部品（メッシュ）を上から写して、その模様を使う
                int c2 = arg.LastIndexOf(':'); if (c2 < 0) return null;
                int id = Find(arg.Substring(0, c2));
                string pat = arg.Substring(c2 + 1).ToLowerInvariant();
                foreach (var root in Roots(id))
                {
                    if (root == null) continue;
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (!r.name.ToLowerInvariant().Contains(pat)) continue;
                        var tex = Shoot(r, out tile);
                        if (tex != null) { what = $"stage {id} '{Name(id)}' floor '{r.name}' {tex.width}x{tex.height} tile {tile}"; return tex; }
                    }
                }
                return null;
            }
            if (kind == "stage")
            {
                int id = Find(arg);
                if (id < 0) return null;
                // ステージの地面（Terrain）があれば、いちばん広く塗られている模様
                Terrain t = TM?.terrains != null && id < TM.terrains.Length ? TM.terrains[id] : null;
                if (t == null) foreach (var r in Roots(id)) if (r != null && (t = r.GetComponentInChildren<Terrain>(true)) != null) break;
                if (t != null)
                {
                    var tex = Layer(t, Dominant(t), out tile, out what);
                    if (tex != null) { what = $"stage {id} '{Name(id)}' terrain {what} [{LastSums}]"; return tex; }
                }
                // 無ければ、ステージの中でいちばん広い床の絵
                var fl = Floor(id, out tile, out what);
                if (fl != null) what = $"stage {id} '{Name(id)}' {what}";
                return fl;
            }
            return null;
        }

        /// <summary>島の地面の模様の番号：砂漠・森（その土地に出る生き物から調べる）</summary>
        private static int OverworldLayer(string arg)
        {
            if (int.TryParse(arg, out int n)) return n;
            int[] npc; string obj; int fallback;
            switch (arg)
            {
                case "desert": npc = new[] { 37 }; obj = "cactus"; fallback = 9; break;
                case "forest": npc = new[] { 30, 24 }; obj = null; fallback = 10; break;
                default: return -1;
            }
            var mg = MN?.gameMN?.mapGen;
            if (mg?.animals != null)
                foreach (int id in npc)
                    foreach (var a in mg.animals)
                    {
                        var cs = a?.genObj != null ? a.genObj.GetComponentInChildren<CommonStates>(true) : null;
                        if (cs != null && cs.npcID == id && a.terrainTexValue != null && a.terrainTexValue.Length > 0) return a.terrainTexValue[0];
                    }
            if (obj != null && mg?.genList != null)
                foreach (var g in mg.genList)
                    if (g?.genObj != null && g.genObj.name.IndexOf(obj, StringComparison.OrdinalIgnoreCase) >= 0 && g.terrainTexValue != null && g.terrainTexValue.Length > 0)
                        return g.terrainTexValue[0];
            return fallback;
        }

        private static Texture Layer(Terrain t, int i, out Vector2 tile, out string what)
        {
            tile = new Vector2(4f, 4f); what = null;
            var layers = t != null && t.terrainData != null ? t.terrainData.terrainLayers : null;
            if (layers == null || i < 0 || i >= layers.Length || layers[i] == null || layers[i].diffuseTexture == null) return null;
            tile = layers[i].tileSize;
            what = $"{t.name} layer {i} {layers[i].diffuseTexture.name} tile {tile}";
            return layers[i].diffuseTexture;
        }

        /// <summary>最後に調べた地面の、模様ごとの塗られている割合（ログ用）</summary>
        internal static string LastSums = "";

        private static int Dominant(Terrain t)
        {
            var d = t.terrainData;
            if (d == null || d.alphamapLayers == 0) return -1;
            // 全体を一度に読むと大きすぎるので、64×64 か所だけ見る
            var sum = new float[d.alphamapLayers];
            const int N = 64;
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int x = Mathf.Min(d.alphamapWidth - 1, (int)((i + 0.5f) / N * d.alphamapWidth));
                    int y = Mathf.Min(d.alphamapHeight - 1, (int)((j + 0.5f) / N * d.alphamapHeight));
                    var a = d.GetAlphamaps(x, y, 1, 1);
                    for (int l = 0; l < sum.Length; l++) sum[l] += a[0, 0, l];
                }
            // 「black」（洞窟の壁の外の真っ黒な所）は床ではないので選ばない
            var layers = d.terrainLayers;
            var parts = new List<string>();
            for (int l = 0; l < sum.Length; l++) parts.Add($"{(layers != null && l < layers.Length ? layers[l]?.name : "?")}={sum[l] / (N * N):0.00}");
            LastSums = string.Join(" ", parts.ToArray());
            int best = -1;
            for (int l = 0; l < sum.Length; l++)
            {
                bool black = layers != null && l < layers.Length && layers[l] != null && layers[l].name.StartsWith("black");
                if (black) continue;
                if (best < 0 || sum[l] > sum[best]) best = l;
            }
            return best;
        }

        /// <summary>
        /// 床の部品（メッシュ）を真上からカメラで写す。部品は複製して離れた所で写す（ステージが表示されていなくても写せるように）
        /// </summary>
        private static Texture2D Shoot(MeshRenderer src, out Vector2 tile)
        {
            tile = new Vector2(4f, 4f);
            var mf = src.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return null;
            const int layer = 31;
            var root = new GameObject("FP_FloorCam");
            var prev = RenderTexture.active;
            RenderTexture rt = null;
            try
            {
                root.transform.position = new Vector3(-30000f, 30000f, 0f);
                var go = new GameObject("floor"); go.layer = layer;
                go.transform.SetParent(root.transform, false);
                go.transform.rotation = src.transform.rotation;
                go.transform.localScale = src.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = src.sharedMaterials;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var b = mr.bounds;
                if (b.size.x < 0.05f || b.size.z < 0.05f) return null;
                tile = new Vector2(b.size.x, b.size.z);
                int w = 512, h = Mathf.Max(1, Mathf.RoundToInt(512 * b.size.z / b.size.x));
                rt = RenderTexture.GetTemporary(w, h, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var lg = new GameObject("light"); lg.transform.SetParent(root.transform, false);
                lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var light = lg.AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = 1f; light.cullingMask = 1 << layer; light.shadows = LightShadows.None;
                var camGo = new GameObject("cam"); camGo.transform.SetParent(root.transform, false);
                camGo.transform.position = new Vector3(b.center.x, b.max.y + 20f, b.center.z);
                camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 真下を向く（画面の上 = 奥）
                var cam = camGo.AddComponent<Camera>();
                cam.enabled = false; cam.orthographic = true;
                cam.orthographicSize = b.size.z / 2f; cam.aspect = b.size.x / b.size.z;
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 100f;
                cam.allowHDR = false; cam.allowMSAA = false;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t.Apply();
                t.wrapMode = TextureWrapMode.Repeat;
                t.name = "fp_floor_" + src.name;
                return t;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>ステージの中で、地面として敷かれていそうな、いちばん広い（横に寝た）絵・メッシュ</summary>
        private static Texture Floor(int id, out Vector2 tile, out string what)
        {
            tile = new Vector2(4f, 4f); what = null;
            Renderer best = null; float area = 0f;
            foreach (var root in Roots(id))
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is SpriteRenderer) && !(r is MeshRenderer)) continue;
                    if (r.GetComponentInParent<CommonStates>() != null) continue;
                    var b = r.bounds;
                    if (b.size.y > Mathf.Min(b.size.x, b.size.z) * 0.3f) continue;   // 立っている物は除く
                    float ar = b.size.x * b.size.z;
                    if (ar > area && Tex(r) != null) { area = ar; best = r; }
                }
            }
            if (best == null) return null;
            var tex = Tex(best);
            if (best is SpriteRenderer sr) { var sb = sr.bounds; tile = new Vector2(Mathf.Max(0.5f, sb.size.x), Mathf.Max(0.5f, sb.size.z)); }
            else { var s = best.sharedMaterial.mainTextureScale; var b = best.bounds; tile = new Vector2(b.size.x / Mathf.Max(0.01f, s.x), b.size.z / Mathf.Max(0.01f, s.y)); }
            what = $"floor '{best.name}' {tex.name} tile {tile}";
            return tex;
        }

        private static Texture Tex(Renderer r)
        {
            if (r is SpriteRenderer sr) return sr.sprite != null ? sr.sprite.texture : null;
            return r.sharedMaterial != null ? r.sharedMaterial.mainTexture : null;
        }

        /// <summary>ステージの飾りの絵のうち、絵か物体の名前にどれかの文字を含むもの（いちばん多く使われている絵）</summary>
        internal static SpriteRenderer FindSprite(int id, string[] pats)
        {
            var count = new Dictionary<Sprite, int>(); var first = new Dictionary<Sprite, SpriteRenderer>();
            foreach (var root in Roots(id))
            {
                if (root == null) continue;
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.sprite == null) continue;
                    string n1 = sr.sprite.name.ToLowerInvariant(), n2 = sr.name.ToLowerInvariant();
                    bool hit = false;
                    foreach (var p in pats) { var q = p.Trim().ToLowerInvariant(); if (q.Length > 0 && (n1.Contains(q) || n2.Contains(q))) { hit = true; break; } }
                    if (!hit) continue;
                    count.TryGetValue(sr.sprite, out int c); count[sr.sprite] = c + 1;
                    if (!first.ContainsKey(sr.sprite)) first[sr.sprite] = sr;
                }
            }
            SpriteRenderer best = null; int bc = 0;
            foreach (var kv in count) if (kv.Value > bc) { bc = kv.Value; best = first[kv.Key]; }
            return best;
        }

        // ---------- 調査用の書き出し ----------

        private static bool dumped;

        /// <summary>ステージ・地面の模様・ステージの飾りの絵の一覧を art_dump\stage_dump.txt に書き出す（1回だけ）</summary>
        internal static void Dump()
        {
            if (dumped) return;
            dumped = true;
            try
            {
                var sb = new StringBuilder();
                var tm = TM;
                sb.AppendLine("# terrains (index: name / layers)");
                if (tm?.terrains != null)
                    for (int i = 0; i < tm.terrains.Length; i++)
                    {
                        var t = tm.terrains[i];
                        sb.AppendLine($"terrain {i}: {(t == null ? "-" : t.name)}");
                        var ls = t != null && t.terrainData != null ? t.terrainData.terrainLayers : null;
                        if (ls != null) for (int l = 0; l < ls.Length; l++)
                                sb.AppendLine($"   layer {l}: {ls[l]?.name} tex={ls[l]?.diffuseTexture?.name} tile={ls[l]?.tileSize}");
                        if (t != null) sb.AppendLine($"   dominant layer {Dominant(t)}");
                    }
                var mg = MN?.gameMN?.mapGen;
                sb.AppendLine("# overworld animals (genObj npcID : layers)");
                if (mg?.animals != null)
                    foreach (var a in mg.animals)
                    {
                        var cs = a?.genObj != null ? a.genObj.GetComponentInChildren<CommonStates>(true) : null;
                        sb.AppendLine($"  {a?.genObj?.name} npc={(cs != null ? cs.npcID : -1)} : {(a?.terrainTexValue != null ? string.Join(",", Array.ConvertAll(a.terrainTexValue, x => x.ToString())) : "")}");
                    }
                sb.AppendLine("# overworld objects (genObj : layers)");
                if (mg?.genList != null)
                    foreach (var g in mg.genList)
                        sb.AppendLine($"  {g?.genObj?.name} : {(g?.terrainTexValue != null ? string.Join(",", Array.ConvertAll(g.terrainTexValue, x => x.ToString())) : "")}");
                var list = MN?.gameMN?.stageList;
                if (list != null)
                    for (int i = 0; i < list.Length; i++)
                    {
                        var roots = Roots(i);
                        var names = new List<string>(); foreach (var r in roots) names.Add(r == null ? "-" : r.name);
                        var npcs = new List<int>(Npcs(i)); npcs.Sort();
                        sb.AppendLine($"# stage {i} '{Name(i)}' roots=[{string.Join(",", names.ToArray())}] npc=[{string.Join(",", npcs.ConvertAll(x => x.ToString()).ToArray())}]");
                        var cnt = new Dictionary<string, int>();
                        foreach (var r in roots)
                        {
                            if (r == null) continue;
                            foreach (var rr in r.GetComponentsInChildren<Renderer>(true))
                            {
                                if (rr.GetComponentInParent<CommonStates>() != null) continue;
                                string k;
                                if (rr is SpriteRenderer sr) k = sr.sprite != null ? $"sprite {sr.sprite.name} ({rr.name}) {rr.bounds.size}" : null;
                                else if (rr is MeshRenderer) k = $"mesh {rr.sharedMaterial?.name} tex={rr.sharedMaterial?.mainTexture?.name} ({rr.name}) {rr.bounds.size}";
                                else k = null;
                                if (k == null) continue;
                                // 大きさの細かい違いはまとめる
                                string key2 = k.Substring(0, k.IndexOf(" (") > 0 ? k.IndexOf(" (") : k.Length);
                                if (!cnt.ContainsKey(key2)) cnt[key2] = 0;
                                cnt[key2]++;
                                if (cnt[key2] == 1) cnt["@" + key2 + "|" + k] = 0;
                            }
                        }
                        foreach (var kv in cnt) if (kv.Key.StartsWith("@")) { var p = kv.Key.Substring(1).Split('|'); sb.AppendLine($"  {cnt[p[0]]}x {p[1]}"); }
                    }
                var dir = System.IO.Path.Combine(BepInEx.Paths.PluginPath, "FarmPlus", "art_dump");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "stage_dump.txt"), sb.ToString());
                Plugin.Log.LogInfo("look: wrote art_dump\\stage_dump.txt");
            }
            catch (Exception e) { Plugin.Log.LogWarning("look: stage dump failed: " + e); }
        }
    }
}
