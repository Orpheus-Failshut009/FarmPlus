using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// 花と光る実のプランター。
    ///  - 赤い花・青い花・黄色い花のプランター：薬草プランター（farm_herb_01）を複製。外でも育つ
    ///  - 光る実のプランター：キノコの原木（farm_mushroom_01）を複製。キノコと同じで屋内（家の中・洞窟などのステージ）でだけ育つ
    /// ゲームの育つ処理（FarmCheck）は「プランターのアイテム名」で作物を決めているので、自分のプランターのときだけ
    /// 作物を入れる処理を差し込む。育った作物の絵は、置き場所（pos_00 …）の下に作物と同じ名前の絵を足しておけば、
    /// ゲームの表示処理がそのまま見つけて出す。
    /// </summary>
    internal static class Planters
    {
        internal sealed class Def
        {
            public string Key, Ja, En, TipsJa, TipsEn, BaseKey, Crop, WorldItem;
            public Color Tint;          // プランターの色（色相と鮮やかさだけ使う）
            public bool Indoor;         // 屋内でだけ育つ
            public ItemData Item;
        }

        internal static readonly Def[] All =
        {
            new Def { Key = "fp_planter_flower_red_01", Ja = "赤い花のプランター", En = "Red Flower Planter",
                TipsJa = "置くと赤い花が育つ。", TipsEn = "If you set it up, red flowers will grow.",
                BaseKey = "farm_herb_01", Crop = "flower_red_01", WorldItem = "res_flower_red_01", Tint = new Color(0.90f, 0.18f, 0.18f) },
            new Def { Key = "fp_planter_flower_blue_01", Ja = "青い花のプランター", En = "Blue Flower Planter",
                TipsJa = "置くと青い花が育つ。", TipsEn = "If you set it up, blue flowers will grow.",
                BaseKey = "farm_herb_01", Crop = "flower_blue_01", WorldItem = "res_flower_blue_01", Tint = new Color(0.20f, 0.42f, 0.95f) },
            new Def { Key = "fp_planter_flower_yellow_01", Ja = "黄色い花のプランター", En = "Yellow Flower Planter",
                TipsJa = "置くと黄色い花が育つ。", TipsEn = "If you set it up, yellow flowers will grow.",
                BaseKey = "farm_herb_01", Crop = "flower_yellow_01", WorldItem = "res_flower_yellow_01", Tint = new Color(0.98f, 0.85f, 0.15f) },
            new Def { Key = "fp_planter_glow_01", Ja = "光る実のプランター", En = "Glowing Fruit Planter",
                TipsJa = "屋内に置くと光る実が育つ。", TipsEn = "If installed indoors, glowing fruit can be cultivated.",
                BaseKey = "farm_herb_01", Crop = "berry_corrupt_01", WorldItem = null, Tint = new Color(0.62f, 0.25f, 0.90f), Indoor = true },
        };

        internal static Def ByKey(string k)
        {
            if (string.IsNullOrEmpty(k)) return null;
            foreach (var d in All) if (d.Key == k) return d;
            return null;
        }

        private static GameObject holder;
        private static bool built, failed, building;

        // ---- アイテム表への割り込み（Items と同じやり方）----
        [HarmonyPrefix]
        [HarmonyPatch(typeof(ItemManager), nameof(ItemManager.FindItem))]
        private static bool FindItem_Prefix(ItemManager __instance, string __0, ref ItemData __result)
        {
            var d = ByKey(__0);
            if (d == null) return true;
            EnsureBuilt(__instance);
            __result = d.Item;
            return false;
        }

        // ---- 作業台を開く直前に、元のプランターと同じ作業台へ作り方を足す ----
        [HarmonyPrefix]
        [HarmonyPriority(200)]
        [HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.CraftOpen))]
        private static void CraftOpen_Prefix()
        {
            var m = Plugin.MN;
            EnsureBuilt(m?.itemMN);
            var data = m?.craftMN?.craftData;
            if (!built || data == null) return;
            foreach (var d in All)
            {
                int bench = BenchOf(data, d.BaseKey);
                if (bench < 0) { Plugin.Log.LogWarning($"planter: bench of {d.BaseKey} not found"); continue; }
                AddRecipe(data, bench, d.Item);
            }
        }

        // ---- 育つ：自分のプランターなら、空いた枠に作物を入れる（ゲームの処理は通さない）----
        [HarmonyPrefix]
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.FarmCheck))]
        private static bool FarmCheck_Prefix(GameManager __instance, InventorySlot tmpInventory, BreedInfo breedInfo, int slotID, bool breed)
        {
            if (!breed || tmpInventory == null) return true;
            var d = ByKey(tmpInventory.GetComponent<ItemInfo>()?.itemKey);
            if (d == null) return true;
            try
            {
                var mn = Plugin.MN;
                var slot = mn.inventory.GetCurrentItemSlot(tmpInventory, slotID);
                if (slot == null || !string.IsNullOrEmpty(slot.itemKey)) return false;
                // 光る実：キノコと同じく、家の中（houseID が 0 以外。洞窟などのステージは -1）でだけ育つ
                if (d.Indoor && tmpInventory.GetComponent<ItemInfo>().houseID == 0) return false;
                var crop = mn.itemMN.FindItem(d.Crop);
                if (crop == null) return false;
                mn.itemMN.ItemToSlot(crop, slot, UnityEngine.Random.Range(1, 3));   // ゲームの薬草・キノコと同じ 1〜2 個
                __instance.FarmCheck(tmpInventory, breedInfo, slotID, breed: false);  // 絵を出す
            }
            catch (Exception e) { Plugin.Log.LogWarning("planter: grow failed: " + e.Message); }
            return false;
        }

        // ---- 表示のあと：育った枠の植物を（子の絵まで）出し、空の枠は隠す ----
        [HarmonyPostfix]
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.FarmCheck))]
        private static void FarmCheck_Postfix(InventorySlot tmpInventory, int slotID)
        {
            if (tmpInventory == null || ByKey(tmpInventory.GetComponent<ItemInfo>()?.itemKey) == null) return;
            try { Plants.Show(tmpInventory, slotID); }
            catch (Exception e) { Plugin.Log.LogWarning("planter: show failed: " + e.Message); }
        }

        // ---- 仲間の採取の対象にする：作物が入っている枠を返す ----
        [HarmonyPostfix]
        [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.HarvestableCheck))]
        private static void HarvestableCheck_Postfix(InventorySlot tmpInventory, ref int __result)
        {
            if (__result != -1 || tmpInventory == null) return;
            var d = ByKey(tmpInventory.GetComponent<ItemInfo>()?.itemKey);
            if (d == null) return;
            for (int i = 0; i < tmpInventory.size; i++)
                if (Plugin.MN.inventory.GetCurrentItemSlot(tmpInventory, i)?.itemKey == d.Crop) { __result = i; return; }
        }

        // ---- 仲間が採取したあと、絵を更新する（ゲームは自分の知っているプランターだけ更新するため）----
        [HarmonyPostfix]
        [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.WorkResult))]
        private static void WorkResult_Postfix(WorkPlace subWorkPlace)
        {
            if (subWorkPlace == null) return;
            var inv = subWorkPlace.GetComponent<InventorySlot>();
            var bi = subWorkPlace.GetComponent<BreedInfo>();
            if (inv == null || bi == null || ByKey(inv.GetComponent<ItemInfo>()?.itemKey) == null) return;
            for (int i = 0; i < inv.size; i++)
            {
                try
                {
                    // 空の枠はゲームの FarmCheck に渡さない（中身の名前が null だと Transform.Find(null) で止まる）。
                    // 空の枠は植物を隠すだけでよい
                    if (string.IsNullOrEmpty(Plugin.MN.inventory.GetCurrentItemSlot(inv, i)?.itemKey)) Plants.Show(inv, i);
                    else Plugin.MN.gameMN.FarmCheck(inv, bi, i, breed: false);
                }
                catch (Exception e) { Plugin.Log.LogWarning($"planter: refresh slot {i} failed: " + e.Message); }
            }
        }

        // ---- 置いたとき：キノコの原木と同じく、洞窟などのステージに置いたら「屋内」扱いにする ----
        [HarmonyPostfix]
        [HarmonyPatch(typeof(BuildManager), nameof(BuildManager.UniqueBuildCheck))]
        private static void UniqueBuildCheck_Postfix(BuildManager __instance, ItemInfo tmpInfo, bool load)
        {
            var d = ByKey(tmpInfo?.itemKey);
            if (d == null || !d.Indoor) return;
            var bi = tmpInfo.GetComponent<BreedInfo>();
            if (bi == null) return;
            bi.groundID = __instance.SetGround(tmpInfo.transform.position);
            var mn = Plugin.MN;
            if (!load && mn.gameMN.tmpStage != 0)
            {
                tmpInfo.houseID = -1;
                bi.groundID = mn.gameMN.tmpStage;
            }
        }

        // ---------- 作る ----------

        private static void EnsureBuilt(ItemManager im)
        {
            if (built || failed || building || im == null) return;
            building = true;
            try
            {
                holder = new GameObject("FarmPlus_planters");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                built = true;
                foreach (var d in All)
                {
                    d.Item = Make(im, d);
                    if (d.Item == null) built = false;
                }
                if (!built) failed = true;
            }
            catch (Exception e) { failed = true; Plugin.Log.LogError("planter: build failed: " + e); }
            finally { building = false; }
        }

        private static ItemData Make(ItemManager im, Def def)
        {
            var baseItem = im.FindItem(def.BaseKey);
            if (baseItem == null) { Plugin.Log.LogWarning($"planter: {def.BaseKey} not found"); return null; }
            var go = UnityEngine.Object.Instantiate(baseItem.gameObject, holder.transform);
            go.name = def.Key;
            var d = go.GetComponent<ItemData>();
            d.itemName = def.Ja;
            d.TipsText = def.TipsJa;
            d.localizeName = ByLang(baseItem.localizeName, def.Ja, def.En);
            d.localizedTipsText = ByLang(baseItem.localizedTipsText, def.TipsJa, def.TipsEn);

            if (baseItem.itemObj != null)
            {
                var obj = UnityEngine.Object.Instantiate(baseItem.itemObj, holder.transform);
                obj.name = baseItem.itemObj.name;
                var info = obj.GetComponent<ItemInfo>();
                if (info != null) info.itemKey = def.Key;
                obj.AddComponent<PlanterSkin>().Key = def.Key;
                d.itemObj = obj;
                if (Plugin.DumpArt.Value) Art.Probe(baseItem.itemObj, "planter_" + def.BaseKey);
                else ProbeText(baseItem.itemObj, def.BaseKey);
            }

            // アイコン：元のプランターの絵をプランターの色に染めて、右下に作物のアイコンを重ねる
            try
            {
                var icon = Recolor.Icon(baseItem.itemSprite, def, "icon_" + def.Key);
                if (icon != null) d.itemSprite = icon;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"planter: icon {def.Key} failed: {e.Message}"); }

            // 作り方：元のプランターの材料のうち、薬草・キノコ（育つ作物）を、このプランターの作物に置きかえる
            var ci = go.GetComponent<CraftInfo>() ?? go.AddComponent<CraftInfo>();
            var baseCi = baseItem.GetComponent<CraftInfo>();
            var crop = im.FindItem(def.Crop);
            var req = new List<CraftInfo.Required>();
            var names = new List<string>();
            bool replaced = false;
            if (baseCi?.required != null)
                foreach (var r in baseCi.required)
                {
                    if (r?.itemData == null) continue;
                    var item = r.itemData;
                    string n = item.name;
                    if (crop != null && (n == "herb_01" || n == "herb_02" || n.StartsWith("mushroom_")))
                    { item = crop; replaced = true; }
                    req.Add(new CraftInfo.Required { itemData = item, count = r.count });
                    names.Add($"{item.itemName}x{r.count}");
                }
            if (crop != null && !replaced) { req.Add(new CraftInfo.Required { itemData = crop, count = 3 }); names.Add($"{crop.itemName}x3"); }
            ci.required = req.ToArray();
            ci.shopTrade = new CraftInfo.Required[0];

            Cache(im)[def.Key] = d;
            Plugin.Log.LogInfo($"planter: {def.Ja} = {string.Join(" + ", names.ToArray())}  [base {def.BaseKey}]");
            return d;
        }

        /// <summary>元のプランターの中身（子の物体と絵）をログに出す（見た目の調整用・1回だけ）</summary>
        private static readonly HashSet<string> probed = new HashSet<string>();
        private static void ProbeText(GameObject obj, string key)
        {
            if (!probed.Add(key)) return;
            var sb = new System.Text.StringBuilder();
            void Walk(Transform t, int depth)
            {
                var sr = t.GetComponent<SpriteRenderer>();
                sb.Append($"\n  {new string(' ', depth * 2)}{t.name} [{(t.gameObject.activeSelf ? "on" : "off")}] pos={t.localPosition} rot={t.localEulerAngles} scale={t.localScale}");
                if (sr != null) sb.Append($" sprite={sr.sprite?.name} size={sr.bounds.size}");
                var mr = t.GetComponent<MeshRenderer>();
                if (mr != null) sb.Append($" mesh={mr.sharedMaterial?.name}");
                for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), depth + 1);
            }
            Walk(obj.transform, 0);
            Plugin.Log.LogInfo($"planter: parts of {key}:{sb}");
        }

        private static int BenchOf(CraftManager.CraftData[] data, string productKey)
        {
            for (int i = 0; i < data.Length; i++)
            {
                var infos = data[i]?.craftInfo;
                if (infos == null) continue;
                foreach (var ci in infos)
                    if (ci != null && ci.gameObject.name == productKey) return i;
            }
            return -1;
        }

        private static void AddRecipe(CraftManager.CraftData[] data, int bench, ItemData item)
        {
            try
            {
                if (item == null || bench < 0 || bench >= data.Length || data[bench] == null) return;
                var ci = item.GetComponent<CraftInfo>();
                var list = new List<CraftInfo>(data[bench].craftInfo ?? new CraftInfo[0]);
                if (ci == null || list.Contains(ci)) return;
                // 元のプランターのすぐ後ろに並べる
                int at = list.FindIndex(c => c != null && ByKey(item.name)?.BaseKey == c.gameObject.name);
                if (at >= 0) list.Insert(at + 1, ci); else list.Add(ci);
                data[bench].craftInfo = list.ToArray();
                Plugin.Log.LogInfo($"planter: {item.itemName} added to craft {bench} ({data[bench].craftName})");
            }
            catch (Exception e) { Plugin.Log.LogWarning("planter: recipe add failed: " + e.Message); }
        }

        private static string[] ByLang(string[] src, string ja, string en)
        {
            var a = new string[Math.Max(3, src?.Length ?? 0)];
            for (int i = 0; i < a.Length; i++) a[i] = i == 0 ? ja : en;
            return a;
        }

        private static Dictionary<string, ItemData> Cache(ItemManager im) =>
            (Dictionary<string, ItemData>)AccessTools.Field(typeof(ItemManager), "itemDataCache").GetValue(im);
    }

    /// <summary>
    /// 置いたプランターの見た目：本体をプランターの色に染め、各置き場所（pos_00 …）の下に作物の絵を用意する。
    /// 作物の絵は最初は隠しておき、育ったらゲームの表示処理が名前で見つけて出す。
    /// </summary>
    internal class PlanterSkin : MonoBehaviour
    {
        public string Key;
        private bool done;

        private void Start() { Apply(); }

        internal void Apply()
        {
            if (done) return;
            done = true;
            var def = Planters.ByKey(Key);
            if (def == null) return;
            try
            {
                var pos = new List<Transform>();
                for (int i = 0; i < 32; i++)
                {
                    var p = transform.Find("pos_" + i.ToString("00"));
                    if (p == null) break;
                    pos.Add(p);
                }

                // 本体：鉢を染め、描かれている薬草（緑の部分）を消す
                int tinted = 0, planted = 0;
                SpriteRenderer body = null;
                foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.sprite == null || UnderAny(sr.transform, pos) || sr.name.StartsWith("FP_")) continue;
                    var pot = Recolor.Pot(sr.sprite, def.Tint, out Rect green);
                    if (pot == null) continue;
                    sr.sprite = pot; tinted++;
                    if (body == null) body = sr;
                }

                // 植物：置き場所（pos_00 …＝ゲームが育った薬草を出す、鉢の土の上の位置）ごとに1つ、作物と同じ名前で用意する。
                // 育つまでは隠しておき、育ったらゲームの表示処理が名前で見つけて出す（収穫すると消える）
                if (body != null)
                    foreach (var p in pos)
                    {
                        if (p.Find(def.Crop) != null) continue;
                        var g = Plants.Make(def, transform, body, p.position);
                        if (g == null) continue;
                        g.name = def.Crop;
                        g.transform.SetParent(p, true);
                        g.SetActive(false);
                        planted++;
                    }
                Plugin.Log.LogInfo($"planter: skin {Key}: tinted {tinted}, plants {planted}/{pos.Count}");

                // 今の中身に合わせて、植物を出す・隠す
                var inv = GetComponent<InventorySlot>();
                if (inv != null) for (int i = 0; i < inv.size && i < pos.Count; i++) Plants.Show(inv, i);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"planter: skin {Key} failed: {e}"); }
        }

        private static bool UnderAny(Transform t, List<Transform> roots)
        {
            foreach (var r in roots) if (t == r || t.IsChildOf(r)) return true;
            return false;
        }

        /// <summary>作物の絵の置き方の見本：その置き場所の下にある元の作物（薬草など）の絵、無ければゲームのキノコの絵</summary>
        private static SpriteRenderer Template(Transform p)
        {
            foreach (var sr in p.GetComponentsInChildren<SpriteRenderer>(true))
                if (sr.sprite != null) return sr;
            var ms = Plugin.MN?.buildMN?.mushrooms;
            if (ms != null)
                foreach (var m in ms)
                {
                    var sr = m != null ? m.GetComponentInChildren<SpriteRenderer>(true) : null;
                    if (sr != null && sr.sprite != null) return sr;
                }
            return null;
        }
    }

    /// <summary>絵の色を、明るさを保ったまま指定の色相・鮮やかさに染める</summary>
    internal static class Recolor
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        internal static Color Mul(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, s * 0.6f, 1f);
        }

        internal static Art.Img Tint(Art.Img src, Color tint)
        {
            Color.RGBToHSV(tint, out float th, out float ts, out float tv);
            var o = src.Copy();
            for (int i = 0; i < o.P.Length; i++)
            {
                var c = o.P[i];
                if (c.a <= 0.01f) continue;
                Color.RGBToHSV(c, out float h, out float s, out float v);
                // 明るさはそのまま（黄色は少し明るく）、色相を差し替え、鮮やかさは元の鮮やかさを少し残して強める
                float ns = Mathf.Clamp01(Mathf.Lerp(s, ts, 0.7f) * (s < 0.08f ? 0.5f : 1f));
                float nv = Mathf.Clamp01(v * (0.85f + 0.4f * tv * (th > 0.1f && th < 0.2f ? 1f : 0.5f)));
                var n = Color.HSVToRGB(th, ns, nv);
                n.a = c.a;
                o.P[i] = n;
            }
            return o;
        }

        /// <summary>薬草の葉（緑）とみなす色か</summary>
        internal static bool Green(Color c)
        {
            if (c.a <= 0.05f) return false;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return h > 0.13f && h < 0.50f && s > 0.22f && v > 0.12f;
        }

        /// <summary>
        /// 鉢の絵：緑（描かれた薬草）を透明にし、残り（鉢と土）をプランターの色に染める。
        /// green には消した薬草の範囲を 0〜1（左下が原点）で返す
        /// </summary>
        internal static Art.Img PotImg(Art.Img img, Color tint, out Rect green)
        {
            var o = img.Copy();
            int x0 = o.W, y0 = o.H, x1 = -1, y1 = -1;
            for (int y = 0; y < o.H; y++)
                for (int x = 0; x < o.W; x++)
                    if (Green(o[x, y]))
                    {
                        o[x, y] = new Color(0, 0, 0, 0);
                        if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
            // 葉のふちに残る緑がかった半透明の画素も消す
            for (int i = 0; i < o.P.Length; i++) { var c = o.P[i]; if (c.a > 0f && c.a < 0.6f && c.g > c.r && c.g > c.b) o.P[i] = new Color(0, 0, 0, 0); }
            o = Tint(o, tint);
            // Img は上の行から並ぶので、下からの位置に直す
            green = x1 < 0 ? new Rect(0, 0, 0, 0)
                : new Rect((float)x0 / o.W, 1f - (float)(y1 + 1) / o.H, (float)(x1 - x0 + 1) / o.W, (float)(y1 - y0 + 1) / o.H);
            return o;
        }

        private static readonly Dictionary<string, Rect> greenCache = new Dictionary<string, Rect>();

        internal static Sprite Pot(Sprite s, Color tint, out Rect green)
        {
            string key = s.name + "|" + ColorUtility.ToHtmlStringRGB(tint);
            if (cache.TryGetValue(key, out var hit)) { greenCache.TryGetValue(key, out green); return hit; }
            green = new Rect(0, 0, 0, 0);
            var img = Art.Read(s);
            Sprite r = null;
            if (img != null)
            {
                var o = PotImg(img, tint, out green);
                var t = Art.ToTexture(o, s.texture != null ? s.texture.filterMode : FilterMode.Bilinear);
                var pv = new Vector2(s.pivot.x / Mathf.Max(1f, s.rect.width), s.pivot.y / Mathf.Max(1f, s.rect.height));
                r = Sprite.Create(t, new Rect(0, 0, t.width, t.height), pv, s.pixelsPerUnit * (t.width / Mathf.Max(1f, s.rect.width)));
                r.name = s.name + "_fp_" + ColorUtility.ToHtmlStringRGB(tint);
                Plugin.Log.LogInfo($"planter: pot {r.name} {o.W}x{o.H}, herbs removed in {green}");
            }
            cache[key] = r; greenCache[key] = green;
            return r;
        }

        /// <summary>重ねる（src を dst の 0〜1 の範囲 r に、縦横比を保って下ぞろえで描く）</summary>
        internal static void Draw(Art.Img dst, Art.Img src, Rect r)
        {
            if (src == null) return;
            var bb = src.BBox(0.05f);
            float sw = bb.width, sh = bb.height;
            float tw = r.width * dst.W, th = r.height * dst.H;
            float k = Mathf.Min(tw / sw, th / sh);
            int w = Mathf.Max(1, Mathf.RoundToInt(sw * k)), h = Mathf.Max(1, Mathf.RoundToInt(sh * k));
            int left = Mathf.RoundToInt(r.x * dst.W + (tw - w) / 2f);
            int bottomRow = Mathf.RoundToInt((1f - r.y) * dst.H) - 1;   // 下ぞろえ（Img は上から並ぶ）
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int dx = left + x, dy = bottomRow - (h - 1 - y);
                    if (dx < 0 || dy < 0 || dx >= dst.W || dy >= dst.H) continue;
                    var c = src.Sample((bb.x + (x + 0.5f) / k) / src.W, (bb.y + (y + 0.5f) / k) / src.H);
                    if (c.a <= 0f) continue;
                    var d = dst[dx, dy];
                    float a = c.a + d.a * (1 - c.a);
                    var mix = a > 0 ? (c * c.a + d * d.a * (1 - c.a)) / a : c;
                    mix.a = a;
                    dst[dx, dy] = mix;
                }
        }

        /// <summary>アイコン：鉢を染め、薬草を消して、花（3本）か混沌の茂みを描く</summary>
        internal static Sprite Icon(Sprite baseIcon, Planters.Def def, string name)
        {
            if (baseIcon == null) return null;
            var img = Art.Read(baseIcon);
            if (img == null) return null;
            var o = PotImg(img, def.Tint, out Rect g);
            if (g.width <= 0) g = new Rect(0.15f, 0.45f, 0.7f, 0.5f);
            var plants = new Art.Img(o.W, o.H);   // 植物は鉢の後ろに描く
            if (def.Indoor)
            {
                var bush = Plants.BushSprite();
                Draw(plants, bush != null ? Art.Read(bush) : null, new Rect(g.x - g.width * 0.1f, g.y, g.width * 1.2f, g.height * 1.25f));
                var fruit = Plugin.MN?.itemMN?.FindItem(def.Crop)?.itemSprite;
                var fi = fruit != null ? Art.Read(fruit) : null;
                Draw(plants, fi, new Rect(g.x + g.width * 0.18f, g.y + g.height * 0.45f, g.width * 0.28f, g.height * 0.4f));
                Draw(plants, fi, new Rect(g.x + g.width * 0.55f, g.y + g.height * 0.30f, g.width * 0.28f, g.height * 0.4f));
            }
            else
            {
                var flower = Plugin.MN?.itemMN?.FindItem(def.Crop)?.itemSprite;
                var fi = flower != null ? Art.Read(flower) : null;
                for (int i = 0; i < 3; i++)
                    Draw(plants, fi, new Rect(g.x + g.width * (i / 3f) - g.width * 0.05f, g.y, g.width * 0.43f, g.height * 1.1f));
            }
            // 植物の上に鉢を重ねる（鉢のふちが茎の根元を隠す）
            for (int i = 0; i < o.P.Length; i++)
            {
                var c = o.P[i]; var d = plants.P[i];
                float a = c.a + d.a * (1 - c.a);
                var mix = a > 0 ? (c * c.a + d * d.a * (1 - c.a)) / a : d;
                mix.a = a;
                plants.P[i] = mix;
            }
            var t = Art.ToTexture(plants, FilterMode.Bilinear);
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), baseIcon.pixelsPerUnit * (t.width / Mathf.Max(1f, baseIcon.rect.width)));
            s.name = name;
            return s;
        }

        /// <summary>育った作物の絵：島に生えている花の絵（あれば）、無ければ作物のアイコン</summary>
        internal static Sprite CropSprite(Planters.Def def)
        {
            var mn = Plugin.MN;
            if (!string.IsNullOrEmpty(def.WorldItem))
            {
                var obj = mn?.itemMN?.FindItem(def.WorldItem)?.itemObj;
                if (obj != null)
                {
                    Sprite best = null; float area = 0f;
                    foreach (var sr in obj.GetComponentsInChildren<SpriteRenderer>(true))
                    {
                        if (sr.sprite == null) continue;
                        float a = sr.sprite.rect.width * sr.sprite.rect.height;
                        if (a > area) { area = a; best = sr.sprite; }
                    }
                    if (best != null) return best;
                }
            }
            return mn?.itemMN?.FindItem(def.Crop)?.itemSprite;
        }
    }
}

namespace FarmPlus
{
    /// <summary>置いたプランターに植物を植える：花は島に生えている花（3本）、光る実は混沌の洞窟の光る茂み</summary>
    internal static class Plants
    {
        private static SpriteRenderer bushSrc;
        private static List<SpriteRenderer> seedSrc;
        private static bool looked;

        /// <summary>混沌の洞窟の茂み（props_08_bush_01）と、その茂みに付いている光る実（props_08_seed_02a/b）</summary>
        private static void Look()
        {
            if (looked) return;
            looked = true;
            int id = Stages.Find("go=stage_cave_corrupt");
            bushSrc = Stages.FindSprite(id, new[] { "props_08_bush_01" });
            seedSrc = new List<SpriteRenderer>();
            if (bushSrc == null) { Plugin.Log.LogWarning("planter: chaos bush not found"); return; }
            // 茂みの絵の範囲に入っている光る実の絵を、茂みの子か、近くの物から集める
            var b = bushSrc.bounds;
            var root = bushSrc.transform.parent != null ? bushSrc.transform.parent : bushSrc.transform;
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr == bushSrc || sr.sprite == null || !sr.sprite.name.Contains("seed")) continue;
                var c = sr.bounds.center;
                if (Mathf.Abs(c.x - b.center.x) <= b.extents.x && c.y >= b.min.y - 0.1f && c.y <= b.max.y + 0.1f && Mathf.Abs(c.z - b.center.z) <= b.extents.z + 0.3f)
                    seedSrc.Add(sr);
            }
            Plugin.Log.LogInfo($"planter: chaos bush '{bushSrc.name}' (parent '{bushSrc.transform.parent?.name}', children {bushSrc.transform.childCount}), glowing seeds {seedSrc.Count}");
        }

        internal static Sprite BushSprite() { Look(); return bushSrc?.sprite; }

        /// <summary>植物を1つ作り、根元が foot に来るように置く（花は島に生えている花、光る実は混沌の洞窟の光る茂み）</summary>
        internal static GameObject Make(Planters.Def def, Transform root, SpriteRenderer body, Vector3 foot)
        {
            // 高さの目安：鉢の絵（薬草込み）の高さ
            float potH = body.bounds.size.y;
            GameObject g = null;
            float h;
            if (def.Indoor)
            {
                Look();
                if (bushSrc == null) return null;
                g = new GameObject("FP_chaos_bush");
                g.transform.SetParent(root, false);
                Copy(bushSrc, g.transform);
                foreach (var sd in seedSrc) Copy(sd, g.transform, bushSrc.transform);
                h = potH * 1.1f;
            }
            else
            {
                if (!string.IsNullOrEmpty(def.WorldItem)) g = Decor.Make("item:" + def.WorldItem, root, body.transform);
                if (g == null)
                {
                    var icon = Plugin.MN?.itemMN?.FindItem(def.Crop)?.itemSprite;
                    if (icon == null) return null;
                    g = new GameObject("FP_" + def.Crop);
                    g.transform.SetParent(root, false);
                    g.transform.rotation = body.transform.rotation;
                    var sr = g.AddComponent<SpriteRenderer>();
                    sr.sprite = icon; sr.sharedMaterial = body.sharedMaterial;
                }
                h = potH * 1.0f;
            }
            g.SetActive(true);
            Fit(g, foot, h, body);
            return g;
        }

        /// <summary>slot の枠に作物があれば植物（子の絵まで全部）を出し、無ければ隠す</summary>
        internal static void Show(InventorySlot inv, int slot)
        {
            var def = Planters.ByKey(inv.GetComponent<ItemInfo>()?.itemKey);
            var p = inv.transform.Find("pos_" + slot.ToString("00"));
            if (def == null || p == null) return;
            var plant = p.Find(def.Crop);
            if (plant == null) return;
            bool grown = Plugin.MN.inventory.GetCurrentItemSlot(inv, slot)?.itemKey == def.Crop;
            if (grown)
            {
                p.gameObject.SetActive(true);
                foreach (var t in plant.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            }
            else plant.gameObject.SetActive(false);
        }

        /// <summary>絵1枚を写す（rel があれば、rel からの位置関係も保つ）</summary>
        private static SpriteRenderer Copy(SpriteRenderer src, Transform parent, Transform rel = null)
        {
            var g = new GameObject("FP_" + src.sprite.name);
            g.transform.SetParent(parent, false);
            var sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = src.sprite; sr.sharedMaterial = src.sharedMaterial; sr.color = src.color; sr.flipX = src.flipX;
            sr.sortingLayerID = src.sortingLayerID; sr.sortingOrder = src.sortingOrder;
            g.transform.rotation = src.transform.rotation;
            g.transform.localScale = src.transform.lossyScale;
            if (rel != null)
            {
                g.transform.position = parent.position + (src.transform.position - rel.position);   // 茂みとの位置関係を保つ（あとで Fit でまとめて動かす）
            }
            return sr;
        }

        /// <summary>植物 g を、下の真ん中が foot に来て高さ h になるように縮め、鉢の少し奥に置く</summary>
        private static void Fit(GameObject g, Vector3 foot, float h, SpriteRenderer body)
        {
            if (!Decor.Visual(g, out Bounds b) || b.size.y <= 1e-4f) return;
            float k = h / b.size.y;
            g.transform.localScale *= k;
            Decor.Visual(g, out b);
            var bottom = new Vector3(b.center.x, b.min.y, b.center.z);
            // 鉢の縁で根元が隠れるように、少しだけ奥（画面の上方向に傾いた面の奥）へ
            g.transform.position += foot - bottom;
            g.SetActive(true);
        }
    }
}
