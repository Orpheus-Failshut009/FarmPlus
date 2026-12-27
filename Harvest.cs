using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>収穫箱を探して、まとめて入れる</summary>
    internal static class HarvestBox
    {
        internal const string Key = "factory_harvest_01";   // 収穫箱

        internal static string KeyOf(Component c)
        {
            var info = c != null ? c.GetComponent<ItemInfo>() : null;
            return info != null ? info.itemKey : null;
        }

        /// <summary>
        /// from の近く（同じ家の中）にあって、items が全部入る収穫箱を探す。無ければ null
        /// </summary>
        internal static InventorySlot Find(Component from, List<KeyValuePair<ItemData, int>> items)
        {
            var m = Plugin.MN;
            var list = m?.buildMN?.workPlaceList;
            if (list == null || from == null) return null;
            var fromInfo = from.GetComponent<ItemInfo>();
            int house = fromInfo != null ? fromInfo.houseID : 0;
            Vector3 p = from.transform.position; p.y = 0f;
            InventorySlot best = null;
            float bestDist = Plugin.Range.Value;
            foreach (var wp in list)
            {
                if (wp == null || !wp.gameObject.activeInHierarchy) continue;
                var info = wp.GetComponent<ItemInfo>();
                if (info == null || info.itemKey != Key || info.houseID != house) continue;
                Vector3 q = wp.transform.position; q.y = 0f;
                float d = Vector3.Distance(p, q);
                if (d > bestDist) continue;
                var inv = wp.GetComponent<InventorySlot>();
                if (inv == null || !Fits(m, inv, items)) continue;
                best = inv; bestDist = d;
            }
            return best;
        }

        /// <summary>items が全部この箱に入るかを、実際には入れずに数えて確かめる</summary>
        internal static bool Fits(ManagersScript m, InventorySlot inv, List<KeyValuePair<ItemData, int>> items)
        {
            int n = inv.size;
            var keys = new string[n]; var stacks = new int[n];
            for (int i = 0; i < n; i++)
            {
                var s = m.inventory.GetCurrentItemSlot(inv, i);
                if (s == null) { keys[i] = "#"; continue; }      // 使えないマス
                keys[i] = s.itemKey; stacks[i] = s.stack;
            }
            foreach (var kv in items)
            {
                var item = kv.Key; int count = kv.Value;
                // 先に同じアイテムのマスに重ね、残りを空きマスへ（ゲームの入れ方と同じ順番）
                for (int i = 0; i < n && count > 0; i++)
                    if (keys[i] == item.name) { int add = Math.Min(count, item.maxStack - stacks[i]); if (add > 0) { stacks[i] += add; count -= add; } }
                for (int i = 0; i < n && count > 0; i++)
                    if (string.IsNullOrEmpty(keys[i])) { int add = Math.Min(count, item.maxStack); keys[i] = item.name; stacks[i] = add; count -= add; }
                if (count > 0) return false;
            }
            return true;
        }

        internal static void Put(InventorySlot box, List<KeyValuePair<ItemData, int>> items)
        {
            var m = Plugin.MN;
            foreach (var kv in items) m.itemMN.ItemToChestAndCheck(kv.Key, box, kv.Value);
        }

        /// <summary>
        /// 動物（ゲームのキャラ番号）を解体したときに出るもの。
        /// 必ず出る「drop」の一覧に加えて、withRandom なら「randomDrop」（レアドロップ）も1体ごとに確率で足す。
        /// 確率の振り方は、倒した動物を拾うときのゲームの処理と同じ（0〜100 の乱数が rate 以下なら出る）
        /// </summary>
        internal static List<KeyValuePair<ItemData, int>> Drops(int npcID, int times, bool withRandom = false)
        {
            var r = new List<KeyValuePair<ItemData, int>>();
            var prefabs = Plugin.MN?.npcMN?.npcPrefab;
            if (prefabs == null || npcID < 0 || npcID >= prefabs.Length || prefabs[npcID] == null) return r;
            var drop = prefabs[npcID].GetComponent<DropItem>();
            if (drop?.drop == null) return r;
            foreach (var d in drop.drop)
                if (d?.item != null && d.stack > 0) r.Add(new KeyValuePair<ItemData, int>(d.item, d.stack * times));
            if (withRandom && drop.randomDrop != null)
                foreach (var rd in drop.randomDrop)
                {
                    if (rd?.drop?.item == null) continue;
                    int n = 0;
                    for (int t = 0; t < times; t++)
                        if (UnityEngine.Random.Range(0, 100) <= rd.rate) n += Math.Max(1, rd.drop.stack);
                    if (n > 0) r.Add(new KeyValuePair<ItemData, int>(rd.drop.item, n));
                }
            return r;
        }

        internal static string Describe(List<KeyValuePair<ItemData, int>> items)
        {
            var parts = new List<string>();
            foreach (var kv in items) parts.Add($"{kv.Key.name}x{kv.Value}");
            return string.Join(", ", parts.ToArray());
        }
    }

    /// <summary>
    /// 仲間の仕事でアイテムが箱に入るところ（ItemManager.ItemToChest）に割り込む
    ///  - 植木鉢 → 収穫箱 の枝豆を、設定に合わせて大豆に変える
    ///  - 養豚場に入る豚・ポークを、肉にして収穫箱へ
    /// </summary>
    [HarmonyPatch]
    internal static class ChestPatch
    {
        internal const string PigFarm = "factory_breed_01";

        // ItemToChest(ItemData, InventorySlot, int, bool automaticProduction) は internal なので、名前と引数で探す
        private static MethodBase TargetMethod() => AccessTools.Method(typeof(ItemManager), "ItemToChest",
            new[] { typeof(ItemData), typeof(InventorySlot), typeof(int), typeof(bool) });

        private static bool Prefix(ref ItemData __0, InventorySlot __1, int __2, bool __3)
        {
            ref ItemData item = ref __0; var inv = __1; int count = __2; bool auto = __3;
            return Run(ref item, inv, count, auto);
        }

        /// <summary>count に倍率をかけて整数にする。小数の部分は、その確率で 1 つ増やす</summary>
        internal static int Scaled(int count, float rate)
        {
            if (rate == 1f) return count;
            double v = count * (double)rate;
            int n = (int)Math.Floor(v);
            if (UnityEngine.Random.value < v - n) n++;
            return n;
        }

        private static bool Run(ref ItemData item, InventorySlot inv, int count, bool auto)
        {
            if (!auto || item == null || inv == null || count <= 0) return true;
            try
            {
                string to = HarvestBox.KeyOf(inv);
                // ---- 植木鉢の収穫 ----（どの植木鉢から収穫したかは、PlanterContext が覚えている）
                // 作物（food_○○）を、その植木鉢の設定に合わせて同じ品種の種（seed_○○）にすり替える
                var planter = PlanterContext.Current;
                if (planter != null && to == HarvestBox.Key && item.name.StartsWith("food_"))
                {
                    if (PlanterMode.UseSeed(planter))
                    {
                        string seedKey = item.name.Replace("food", "seed");   // ゲームが種→作物にするときと同じ名前の付け方
                        var seed = Plugin.MN.itemMN.FindItem(seedKey);
                        if (seed != null)
                        {
                            Plugin.Log.LogInfo($"planter {planter.GetComponent<ItemInfo>()?.buildID}: {item.name} -> {seedKey}");
                            item = seed;   // ゲームはこのあと種を箱に入れる
                        }
                    }
                    return true;
                }
                // ---- 養豚場 ----
                if (Items.IsAnyFarm(to) && (item.name == "animal_pig_01" || item.name == "animal_pig_02"))
                {
                    bool rare = item.name == "animal_pig_02";         // ゲームは 5回に1回 ポーク（上位種）を出す
                    // 専用の設備（牛舎・蜘蛛のケージ…）か、養豚場の切り替えボタンが牛・鮫のとき
                    var def = Farms.ByKey(to) ?? (to == PigFarm ? Farms.ByMode(FarmMode.Get(inv)) : null);
                    string mode = def != null ? def.Key : "Pig";
                    int id;
                    List<KeyValuePair<ItemData, int>> drops;
                    if (def == null)
                    {
                        if (!Plugin.PigFarm.Value) return true;      // 豚のまま（元のゲームどおり）
                        id = rare ? 64 : 55;                          // ポーク / 豚
                        drops = HarvestBox.Drops(id, count);
                    }
                    else
                    {
                        // 設定の倍率をかける（端数は確率で：1匹 × 1.5 → 1匹ぶん ＋ 50%でもう1匹ぶん）
                        int n = Scaled(count, Plugin.FarmRate.Value);
                        if (n <= 0) { Plugin.Log.LogInfo($"farm ({def.Key}): skipped by FarmOutputRate"); return false; }
                        drops = def.Produce(rare, n, out id);
                        count = n;
                    }
                    if (drops.Count == 0) { Plugin.Log.LogWarning($"farm: no drops for npc {id}"); return def == null; }
                    var box = HarvestBox.Find(inv, drops);
                    if (box == null)
                    {
                        if (def == null) return true;                 // 収穫箱が無い → 今まで通り豚を養豚場に
                        // 豚以外は動物として入れられないので、設備そのものに入れる
                        if (!HarvestBox.Fits(Plugin.MN, inv, drops)) { Plugin.Log.LogInfo($"farm ({mode}): no room, skipped"); return false; }
                        box = inv;
                    }
                    HarvestBox.Put(box, drops);
                    Plugin.Log.LogInfo($"farm ({mode}): npc {id}x{count} -> {HarvestBox.Describe(drops)}" + (box == inv ? " (into farm)" : ""));
                    return false;                                     // 豚は入れない
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("chest: " + e.Message); }
            return true;
        }
    }

    /// <summary>
    /// 仲間の仕事の結果を出す関数（NPCManager.WorkResult）の間だけ、「いまどの植木鉢の仕事か」を覚えておく。
    /// 収穫箱に入れる処理（ItemToChest）には植木鉢が渡されないので、ここで覚えたものを使う
    /// </summary>
    [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.WorkResult))]
    internal static class PlanterContext
    {
        internal static InventorySlot Current;

        private static void Prefix(CommonStates common, InventorySlot tmpInventory)
        {
            Current = null;
            if (common?.nMove == null || common.nMove.workType != NPCMove.WorkType.Planter || tmpInventory == null) return;
            var b = tmpInventory.GetComponent<BreedInfo>();
            if (b != null && b.breedType == BreedInfo.BreedType.Planter) Current = tmpInventory;
        }

        private static void Postfix() => Current = null;
    }
}
