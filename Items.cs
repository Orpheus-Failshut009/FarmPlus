using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// 牛舎・養鮫場：養豚場（factory_breed_01）を複製した、新しい設備。
    ///  - ゲームの養豚場の動き（仲間の飼育で育ち、豚が生まれる）はアイテム名で分けていないので、複製してもそのまま動く
    ///  - 豚が生まれる瞬間に ChestPatch が、牛舎ならミルキー、養鮫場ならサメを解体して出る物に置きかえる
    ///  - 作り方：養豚場と同じ作業台（木の作業台）で、養豚場の材料のブタを 牛舎はミルキー（同じ数）/ 養鮫場は赤身魚×10 に置きかえたもの
    /// 作り方の流れは Fish Trap Plus の魚取り・改と同じ（ゲームのアイテム表に割り込んで、複製したアイテムを返す）
    /// </summary>
    internal static class Items
    {
        internal const string BaseKey = "factory_breed_01";   // 養豚場
        internal static string CowKey => Farms.Cow.Key;       // 牛舎
        internal static string SharkKey => Farms.Shark.Key;   // 養鮫場

        private static GameObject holder;
        internal static Sprite baseIcon;
        private static bool built, failed, building;

        internal static bool IsOurs(string key) => Farms.ByKey(key) != null;
        internal static bool IsAnyFarm(string key) => key == BaseKey || IsOurs(key);

        // ---- ゲームが「このアイテム名のデータをちょうだい」と言ったら、複製したものを返す（セーブを読み込んだときもここを通る）----
        [HarmonyPrefix]
        [HarmonyPatch(typeof(ItemManager), nameof(ItemManager.FindItem))]
        private static bool FindItem_Prefix(ItemManager __instance, string __0, ref ItemData __result)
        {
            if (!IsOurs(__0)) return true;
            EnsureBuilt(__instance);
            __result = Farms.ByKey(__0).Item;
            return false;
        }

        // ---- 作業台の画面を開く直前に、作り方を一覧へ足す ----
        [HarmonyPrefix]
        [HarmonyPriority(200)]
        [HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.CraftOpen))]
        private static void CraftOpen_Prefix()
        {
            var m = Plugin.MN;
            EnsureBuilt(m?.itemMN);
            if (!built || m?.craftMN?.craftData == null) return;
            int bench = Plugin.FarmBenchID.Value;
            if (bench < 0) bench = BenchOf(m.craftMN.craftData, BaseKey);   // 養豚場を作れる作業台
            if (bench < 0) { Plugin.Log.LogWarning("items: bench of pig farm not found"); return; }
            foreach (var f in Farms.All)
            {
                int fb = !string.IsNullOrEmpty(f.BenchName) ? BenchByName(m.craftMN.craftData, f.BenchName)
                       : string.IsNullOrEmpty(f.BenchProduct) ? bench : BenchOf(m.craftMN.craftData, f.BenchProduct);
                AddRecipe(m.craftMN.craftData, fb >= 0 ? fb : bench, f.Item);
            }
        }

        private static void EnsureBuilt(ItemManager im)
        {
            if (built || failed || building || im == null) return;
            building = true;
            try
            {
                holder = new GameObject("FarmPlus_items");
                holder.SetActive(false);                       // 複製の元は画面に出さない
                UnityEngine.Object.DontDestroyOnLoad(holder);
                var baseItem = im.FindItem(BaseKey);
                if (baseItem == null) throw new Exception(BaseKey + " not found");

                built = true;
                foreach (var f in Farms.All)
                {
                    f.Item = Make(im, baseItem, f.Key, f.Ja, f.En, f.TipsJa, f.TipsEn, (f.RecipeKey, f.RecipeCount));
                    if (f.Item == null) built = false;
                }
                if (Plugin.DumpArt.Value) Art.DumpSprite("icon__" + BaseKey + "__" + baseItem.itemSprite?.name, baseItem.itemSprite);
                baseIcon = baseItem.itemSprite;
                if (!built) failed = true;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("items: build failed: " + e);
            }
            finally { building = false; }
        }

        /// <summary>養豚場のアイテムと置いたときの物体を複製して、名前・説明・作り方・アイテム名を書き換える</summary>
        private static ItemData Make(ItemManager im, ItemData baseItem, string key, string ja, string en, string tipsJa, string tipsEn,
            (string key, int count) extra)
        {
            // アイテム（持ち物としてのデータ）
            var go = UnityEngine.Object.Instantiate(baseItem.gameObject, holder.transform);
            go.name = key;
            var d = go.GetComponent<ItemData>();
            d.itemName = ja;
            d.TipsText = tipsJa;
            d.localizeName = ByLang(baseItem.localizeName, ja, en);
            d.localizedTipsText = ByLang(baseItem.localizedTipsText, tipsJa, tipsEn);

            // 置いたときの物体。ItemInfo.itemKey が セーブに書かれるアイテム名なので、自分の名前にする
            if (baseItem.itemObj != null)
            {
                var obj = UnityEngine.Object.Instantiate(baseItem.itemObj, holder.transform);
                obj.name = baseItem.itemObj.name;
                var info = obj.GetComponent<ItemInfo>();
                if (info != null) info.itemKey = key;
                // 見た目の差し替え（中の動物・養鮫場の池）は、置かれた物体の側で行う（FarmSkin）
                obj.AddComponent<FarmSkin>();
                d.itemObj = obj;
            }

            // 作り方：養豚場の材料のブタを置きかえる
            var ci = go.GetComponent<CraftInfo>() ?? go.AddComponent<CraftInfo>();
            var baseCi = baseItem.GetComponent<CraftInfo>();
            var req = new List<CraftInfo.Required>();
            var names = new List<string>();
            var ex = im.FindItem(extra.key);
            if (ex == null) Plugin.Log.LogWarning($"items: material {extra.key} not found");
            bool replaced = false;
            if (baseCi?.required != null)
                foreach (var r in baseCi.required)
                {
                    if (r?.itemData == null) continue;
                    var item = r.itemData;
                    // 養豚場の材料の「ブタ」を、牛舎はミルキー・養鮫場は赤身魚に置きかえる（数はそのまま）
                    // extra.count が 0 ならブタと同じ数、それ以外はその数（養鮫場は赤身魚×10）
                    float count = r.count;
                    if (ex != null && (item.name == "animal_pig_01" || item.name == "animal_pig_02"))
                    {
                        item = ex; replaced = true;
                        if (extra.count > 0) count = extra.count;
                    }
                    req.Add(new CraftInfo.Required { itemData = item, count = count });
                    names.Add($"{item.itemName}x{count}");
                }
            // 万一ゲームの更新で材料にブタが無くなっていたら、足す
            if (ex != null && !replaced) { int n = Math.Max(1, extra.count); req.Add(new CraftInfo.Required { itemData = ex, count = n }); names.Add($"{ex.itemName}x{n}"); }
            ci.required = req.ToArray();
            ci.shopTrade = new CraftInfo.Required[0];

            Cache(im)[key] = d;
            Plugin.Log.LogInfo($"items: {ja} = {string.Join(" + ", names.ToArray())}");
            return d;
        }

        private static bool benchListed;

        /// <summary>名前に name を含む作業台（クラフト画面の番号）を探す。見つからなければ一覧をログに出す</summary>
        internal static int BenchByName(CraftManager.CraftData[] data, string name)
        {
            for (int i = 0; i < data.Length; i++)
                if (data[i]?.craftName != null && data[i].craftName.Contains(name)) return i;
            if (!benchListed)
            {
                benchListed = true;
                var names = new List<string>();
                for (int i = 0; i < data.Length; i++) names.Add(data[i]?.craftName ?? "-");
                Plugin.Log.LogWarning($"items: bench '{name}' not found. benches: {string.Join(", ", names.ToArray())}");
            }
            return -1;
        }

        /// <summary>そのアイテムを作れる作業台（クラフト画面の番号）を探す</summary>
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
                list.Add(ci);
                data[bench].craftInfo = list.ToArray();
                Plugin.Log.LogInfo($"items: {item.itemName} added to craft {bench} ({data[bench].craftName})");
            }
            catch (Exception e) { Plugin.Log.LogWarning("items: recipe add failed: " + e.Message); }
        }

        private static string[] ByLang(string[] src, string ja, string en)
        {
            // ゲームの言語番号ごと（0 = 日本語、1 = 英語、ほか → 英語で代用）
            var a = new string[Math.Max(3, src?.Length ?? 0)];
            for (int i = 0; i < a.Length; i++) a[i] = i == 0 ? ja : en;
            return a;
        }

        // ゲームのアイテム表（名前 → データ）。ここに入れておくと、ほかの場所から名前で探されたときも見つかる
        private static Dictionary<string, ItemData> Cache(ItemManager im) =>
            (Dictionary<string, ItemData>)AccessTools.Field(typeof(ItemManager), "itemDataCache").GetValue(im);
    }
}
