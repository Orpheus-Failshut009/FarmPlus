using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// 人工素材：「人工乳房」「人工の管」。
    ///  - 肉の作業台で、血肉と魚油から作る（人体の部位は使わない）
    ///  - 乳房・管（種類を問わない）を材料に使うゲームの作り方を、人工素材で作れる作り方として横に足す
    ///    （元の作り方はそのまま残す。子どもの原住民の部位を使う作り方には足さない）
    /// </summary>
    internal static class Synth
    {
        internal const string OppaiKey = "fp_synth_oppai", TinkoKey = "fp_synth_tinko";
        /// <summary>原住民の養殖所で取れる、重ねられる手足・頭（元の部位の代わりに作り方へ使える）</summary>
        internal const string ArmKey = "fp_farm_arm", LegKey = "fp_farm_leg", HeadKey = "fp_farm_head";
        private static ItemData oppai, tinko, arm, leg, head;
        private static GameObject holder;
        private static bool built, failed, recipesDone;

        /// <summary>子どもに見えるキャラの番号（この子たちから出る部位を使う作り方には、人工素材の作り方を足さない）</summary>
        private static readonly int[] ChildNpc = { 14, 16, 140, 141, 142, 143, 144, 145 };
        /// <summary>名前から見て子どもの部位と分かるもの（念のため。落とす物の表で見つからなくても外す）</summary>
        private static readonly string[] ChildKeyParts = { "01girl", "01boy", "g3girl", "g3boy", "g2_", "mb_" };
        private static readonly string[] ChildNameParts = { "女の子", "男の子", "娘", "息子", "少女", "少年" };

        internal static bool IsOurs(string key) => key == OppaiKey || key == TinkoKey || key == ArmKey || key == LegKey || key == HeadKey;
        internal static ItemData Get(string key) =>
            key == OppaiKey ? oppai : key == TinkoKey ? tinko : key == ArmKey ? arm : key == LegKey ? leg : key == HeadKey ? head : null;

        private static bool IsOppai(string k) => k != null && k.StartsWith("parts_") && k.EndsWith("_oppai");
        private static bool IsTinko(string k) => k != null && k.StartsWith("parts_") && k.EndsWith("_tinko");
        /// <summary>人以外（トナカイ・試作タイプ＝人造人間）の部位は、原住民の部位では置きかえない</summary>
        private static bool Human(string k) => !k.Contains("santadeer") && !k.Contains("failure");
        private static bool IsArm(string k) => k != null && k.StartsWith("parts_") && (k.EndsWith("_L_arm") || k.EndsWith("_R_arm")) && Human(k);
        private static bool IsLeg(string k) => k != null && k.StartsWith("parts_") && (k.EndsWith("_L_leg") || k.EndsWith("_R_leg")) && Human(k);
        private static bool IsHead(string k) => k != null && k.StartsWith("parts_") && k.EndsWith("_head") && Human(k);
        private static bool IsPart(string k) => IsOppai(k) || IsTinko(k) || IsArm(k) || IsLeg(k) || IsHead(k);

        /// <summary>この部位の代わりに使える物（無ければ null）</summary>
        private static ItemData Sub(string k) =>
            IsOppai(k) ? oppai : IsTinko(k) ? tinko : IsArm(k) ? arm : IsLeg(k) ? leg : IsHead(k) ? head : null;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ItemManager), nameof(ItemManager.FindItem))]
        private static bool FindItem_Prefix(ItemManager __instance, string __0, ref ItemData __result)
        {
            if (!IsOurs(__0)) return true;
            Build(__instance);
            __result = Get(__0);
            return __result == null;   // 作れなかったときはゲームに任せる
        }

        [HarmonyPrefix]
        [HarmonyPriority(190)]
        [HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.CraftOpen))]
        private static void CraftOpen_Prefix()
        {
            var m = Plugin.MN;
            if (!Plugin.SynthParts.Value || m?.itemMN == null || m.craftMN?.craftData == null) return;
            Build(m.itemMN);
            if (!built || recipesDone) return;
            recipesDone = true;
            try { AddRecipes(m.craftMN.craftData, m.itemMN); }
            catch (Exception e) { Plugin.Log.LogError("synth: recipes failed: " + e); }
        }

        // ---------- アイテム ----------

        internal static void Build(ItemManager im)
        {
            if (built || failed || im == null) return;
            try
            {
                holder = new GameObject("FarmPlus_synth");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                oppai = MakeItem(im, "parts_g_oppai", OppaiKey, "人工乳房", "Artificial Breast",
                    "血肉と魚油を練り固めて作った、乳房の代わりになる素材。乳房を使う作り方に使える。",
                    "A substitute made by kneading blood meat and fish oil. Can be used in recipes that need a breast.",
                    new Color(0.80f, 0.90f, 1.00f));
                tinko = MakeItem(im, "parts_m_tinko", TinkoKey, "人工の管", "Artificial Tube",
                    "血肉と魚油を練り固めて作った、管の代わりになる素材。管を使う作り方に使える。",
                    "A substitute made by kneading blood meat and fish oil. Can be used in recipes that need a tube.",
                    new Color(0.80f, 0.90f, 1.00f));
                arm = MakeItem(im, "parts_m_L_arm", ArmKey, "原住民の腕", "Native Arm",
                    "原住民の養殖所で取れた腕。左右どちらの腕の代わりにも使える。",
                    "An arm from the Native Farm. Can be used in place of either arm.", null, false);
                leg = MakeItem(im, "parts_m_L_leg", LegKey, "原住民の脚", "Native Leg",
                    "原住民の養殖所で取れた脚。左右どちらの脚の代わりにも使える。",
                    "A leg from the Native Farm. Can be used in place of either leg.", null, false);
                head = MakeItem(im, "parts_m_head", HeadKey, "原住民の頭", "Native Head",
                    "原住民の養殖所で取れた頭。頭を使う作り方に使える。",
                    "A head from the Native Farm. Can be used in recipes that need a head.", null, false);
                built = oppai != null && tinko != null && arm != null && leg != null && head != null;
                if (!built) failed = true;
            }
            catch (Exception e) { failed = true; Plugin.Log.LogError("synth: build failed: " + e); }
        }

        private static ItemData MakeItem(ItemManager im, string baseKey, string key, string ja, string en, string tipsJa, string tipsEn, Color? tint, bool recipe = true)
        {
            var b = im.FindItem(baseKey);
            if (b == null) { Plugin.Log.LogWarning($"synth: {baseKey} not found"); return null; }
            var go = UnityEngine.Object.Instantiate(b.gameObject, holder.transform);
            go.name = key;
            var d = go.GetComponent<ItemData>();
            d.itemName = ja;
            d.TipsText = tipsJa;
            d.localizeName = ByLang(b.localizeName, ja, en);
            d.localizedTipsText = ByLang(b.localizedTipsText, tipsJa, tipsEn);
            // 部位のアイテムは1個ずつ（重ならない）。人工素材は血肉と同じ数まで重ねられるようにする
            var flesh = im.FindItem("food_flesh_01");
            d.maxStack = Math.Max(99, flesh != null ? flesh.maxStack : 0);
            // 地面に落としたときの物体も複製して、拾ったときに人工素材のままになるようにする
            if (b.itemObj != null)
            {
                var obj = UnityEngine.Object.Instantiate(b.itemObj, holder.transform);
                obj.name = b.itemObj.name;
                var info = obj.GetComponent<ItemInfo>();
                if (info != null) info.itemKey = key;
                d.itemObj = obj;
            }
            // アイコン：元の部位の絵を、人工物らしく青白く塗り直す（読めなければ元の絵のまま）
            if (tint.HasValue) try
            {
                var tc = tint.Value;
                var im2 = b.itemSprite != null ? Art.Read(b.itemSprite) : null;
                if (im2 != null)
                {
                    for (int i = 0; i < im2.P.Length; i++)
                    {
                        var c = im2.P[i];
                        float l = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                        im2.P[i] = new Color(Mathf.Clamp01((l * 0.6f + 0.35f) * tc.r), Mathf.Clamp01((l * 0.6f + 0.35f) * tc.g), Mathf.Clamp01((l * 0.6f + 0.35f) * tc.b), c.a);
                    }
                    var t = Art.ToTexture(im2, FilterMode.Bilinear);
                    var s = b.itemSprite;
                    d.itemSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), s.pixelsPerUnit * t.width / s.rect.width);
                    d.itemSprite.name = "icon_" + key;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning($"synth: icon {key}: {e.Message}"); }
            Cache(im)[key] = d;
            if (!recipe) { Plugin.Log.LogInfo($"synth: {ja} (stack {d.maxStack})"); return d; }
            // 作り方：血肉×2 + 魚油×1
            var ci = go.GetComponent<CraftInfo>() ?? go.AddComponent<CraftInfo>();
            var req = new List<CraftInfo.Required>();
            foreach (var (k, n) in new[] { ("food_flesh_01", 2f), ("fish_fishoil_01", 1f) })
            {
                var it = im.FindItem(k);
                if (it == null) { Plugin.Log.LogWarning($"synth: material {k} not found"); return null; }
                req.Add(new CraftInfo.Required { itemData = it, count = n });
            }
            ci.required = req.ToArray();
            ci.shopTrade = new CraftInfo.Required[0];
            Cache(im)[key] = d;
            Plugin.Log.LogInfo($"synth: {ja} = 血肉x2 + 魚油x1 (stack {d.maxStack}, base {baseKey} stack {b.maxStack})");
            return d;
        }

        // ---------- 作り方 ----------

        private static void AddRecipes(CraftManager.CraftData[] data, ItemManager im)
        {
            var child = ChildParts(im);
            Plugin.Log.LogInfo($"synth: child parts (not substituted): {string.Join(", ", new List<string>(child).ToArray())}");

            // 人工素材そのものは、付け乳を作れる作業台（肉の作業台）に置く
            int meat = BenchOf(data, "cloth_109");
            if (meat < 0) meat = BenchOf(data, "gen_tinko_pot");
            if (meat >= 0) { Add(data, meat, oppai.GetComponent<CraftInfo>(), -1); Add(data, meat, tinko.GetComponent<CraftInfo>(), -1); }
            else Plugin.Log.LogWarning("synth: meat workbench not found");

            int added = 0, skipped = 0;
            for (int b = 0; b < data.Length; b++)
            {
                var infos = data[b]?.craftInfo;
                if (infos == null) continue;
                foreach (var ci in new List<CraftInfo>(infos))
                {
                    if (ci?.required == null || ci.GetComponent<ItemData>() == null) continue;
                    if (IsOurs(ci.gameObject.name)) continue;
                    bool uses = false, kid = false;
                    foreach (var r in ci.required)
                    {
                        var k = r?.itemData?.name;
                        if (IsPart(k)) { uses = true; if (child.Contains(k) || ChildByName(r.itemData)) kid = true; }
                    }
                    if (!uses) continue;
                    if (kid) { skipped++; Plugin.Log.LogInfo($"synth: skip {ci.gameObject.name} ({ci.GetComponent<ItemData>().itemName}) — uses a child part"); continue; }

                    // 作り方を複製し、乳房・管を人工素材に置きかえる（同じ物が2つ以上あれば数を足す）
                    var copy = UnityEngine.Object.Instantiate(ci.gameObject, holder.transform);
                    copy.name = ci.gameObject.name;   // 作った物はゲームの元のアイテムと同じ名前になる
                    var cc = copy.GetComponent<CraftInfo>();
                    var req = new List<CraftInfo.Required>();
                    var names = new List<string>();
                    foreach (var r in ci.required)
                    {
                        if (r?.itemData == null) continue;
                        var it = Sub(r.itemData.name) ?? r.itemData;
                        var same = req.Find(x => x.itemData == it);
                        if (same != null) same.count += r.count;
                        else req.Add(new CraftInfo.Required { itemData = it, count = r.count });
                    }
                    foreach (var r in req) names.Add($"{r.itemData.itemName}x{r.count}");
                    cc.required = req.ToArray();
                    Add(data, b, cc, Array.IndexOf(data[b].craftInfo, ci));
                    added++;
                    Plugin.Log.LogInfo($"synth: {ci.GetComponent<ItemData>().itemName} ({ci.gameObject.name}) = {string.Join(" + ", names.ToArray())}  [craft {b}]");
                }
            }
            Plugin.Log.LogInfo($"synth: {added} recipes added, {skipped} skipped");
        }

        /// <summary>子どもに見えるキャラが落とす部位（乳房・管）＋名前から子どもの部位と分かるもの</summary>
        private static HashSet<string> ChildParts(ItemManager im)
        {
            var s = new HashSet<string>();
            var prefabs = Plugin.MN?.npcMN?.npcPrefab;
            if (prefabs != null)
                foreach (int id in ChildNpc)
                {
                    if (id < 0 || id >= prefabs.Length || prefabs[id] == null) continue;
                    var drop = prefabs[id].GetComponent<DropItem>();
                    if (drop?.drop != null) foreach (var d in drop.drop) AddIfPart(s, d?.item);
                    if (drop?.randomDrop != null) foreach (var rd in drop.randomDrop) AddIfPart(s, rd?.drop?.item);
                }
            var cache = Cache(im);
            foreach (var kv in cache)
            {
                if (kv.Value == null || !IsPart(kv.Key)) continue;
                foreach (var p in ChildKeyParts) if (kv.Key.Contains(p)) s.Add(kv.Key);
                foreach (var p in ChildNameParts) if ((kv.Value.itemName ?? "").Contains(p)) s.Add(kv.Key);
            }
            return s;
        }

        private static bool ChildByName(ItemData it)
        {
            foreach (var p in ChildKeyParts) if (it.name.Contains(p)) return true;
            foreach (var p in ChildNameParts) if ((it.itemName ?? "").Contains(p)) return true;
            return false;
        }

        private static void AddIfPart(HashSet<string> s, ItemData it)
        {
            if (it != null && IsPart(it.name)) s.Add(it.name);
        }

        private static void Add(CraftManager.CraftData[] data, int bench, CraftInfo ci, int after)
        {
            var list = new List<CraftInfo>(data[bench].craftInfo ?? new CraftInfo[0]);
            if (list.Contains(ci)) return;
            if (after >= 0 && after < list.Count) list.Insert(after + 1, ci); else list.Add(ci);
            data[bench].craftInfo = list.ToArray();
        }

        private static int BenchOf(CraftManager.CraftData[] data, string productKey)
        {
            for (int i = 0; i < data.Length; i++)
            {
                var infos = data[i]?.craftInfo;
                if (infos == null) continue;
                foreach (var ci in infos) if (ci != null && ci.gameObject.name == productKey) return i;
            }
            return -1;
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
}
