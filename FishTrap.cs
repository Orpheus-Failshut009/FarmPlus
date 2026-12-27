using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace FarmPlus.FishTrap
{
    /// <summary>
    /// Fish Trap Plus：魚取りの上位版を追加する。
    ///  - 魚取り・改：ランク1（中位）の魚までかかる。植物の作業台で作る
    ///  - 魚取り・極：ランク2（最高位）の魚までかかる。混沌の作業台で作る
    ///  - 2〜3マス目に餌（改 = 虫だけ、極 = 虫・おいしい虫）を入れると、1つ消費してゲーム内1日のあいだレアな魚がかかりやすくなる
    ///  - 確率は釣り竿と同じ（虫 50/40/10、おいしい虫 35/40/25）。餌なしは 70/25/5
    /// </summary>
    /// <summary>
    /// 魚取りの設定と起動（Farm Plus に統合。元は単体の MOD「Fish Trap Plus」）。
    /// アイテムの名前（ftp_trap_fish_02 / 03）と餌の記録ファイル（FishTrapPlus_bait.txt）は前のまま使う。
    /// </summary>
    internal static class Plugin
    {
        internal const string OldGUID = "daihyo.madisland.fishtrapplus";
        internal static ManualLogSource Log => FarmPlus.Plugin.Log;
        internal static ManagersScript MN => FarmPlus.Plugin.MN;
        internal static ConfigEntry<int> PlantBenchID, ChaosBenchID;
        internal static ConfigEntry<float> BaitMinutes;
        internal static ConfigEntry<string> RatesNone, RatesWorm, RatesTasty;
        internal static ConfigEntry<bool> DumpArt, Enabled;

        private static bool OldDllExists()
        {
            try { return Directory.GetFiles(Paths.PluginPath, "FishTrapPlus.dll", SearchOption.AllDirectories).Length > 0; }
            catch { return false; }
        }

        internal static void Init(ConfigFile Config, Harmony h)
        {
            Enabled = Config.Bind("FishTrap", "Enabled", true, "Add Fish Trap+ / Fish Trap EX\n魚取り・改／魚取り・極を追加する");
            PlantBenchID = Config.Bind("FishTrap", "PlantBenchCraftID", 8, "Craft screen number where Fish Trap+ can be made (8 = Plant Workbench)\n魚取り・改を作れるクラフト画面の番号（8 = 植物の作業台）");
            ChaosBenchID = Config.Bind("FishTrap", "ChaosBenchCraftID", 26, "Craft screen number where Fish Trap EX can be made (26 = Chaos Workbench)\n魚取り・極を作れるクラフト画面の番号（26 = 混沌の作業台）");
            BaitMinutes = Config.Bind("FishTrap", "BaitMinutes", 1440f, "How long one bait lasts, in in-game minutes (1440 = 1 day)\n餌1つの効果時間（ゲーム内の分。1440 = 1日）");
            RatesNone = Config.Bind("FishTrap", "RatesNone", "70,25,5", "Catch weights for fish rank 0,1,2 with no bait\n餌なしのとき、ランク0,1,2 の魚がかかる割合");
            RatesWorm = Config.Bind("FishTrap", "RatesWorm", "50,40,10", "Weights with Worm bait (worm_01), same as the fishing rod\n虫（worm_01）のとき（釣り竿の普通の餌と同じ）");
            RatesTasty = Config.Bind("FishTrap", "RatesTasty", "35,40,25", "Weights with Tasty Worm bait (worm_02), same as the fishing rod\nおいしい虫（worm_02）のとき（釣り竿と同じ）");
            DumpArt = FarmPlus.Plugin.DumpArt;
            if (!Enabled.Value) { Log.LogInfo("fishtrap: disabled in config"); return; }
            // 前の単体版が残っていると、同じアイテムが二重になる → 統合版は動かさない
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(OldGUID) || OldDllExists())
            {
                Log.LogWarning("fishtrap: the old Fish Trap Plus is still installed. Please delete BepInEx\\plugins\\FishTrapPlus. Using the old one for now.");
                return;
            }
            Bait.Load();
            h.PatchAll(typeof(Items));
            h.PatchAll(typeof(Traps));
            Log.LogInfo("fishtrap: ready (Fish Trap+ / Fish Trap EX)");
        }
    }

    // ================= アイテム =================
    internal static class Items
    {
        internal const string BaseKey = "trap_fish_01";
        internal const string PlusKey = "ftp_trap_fish_02";
        internal const string MaxKey = "ftp_trap_fish_03";

        private static GameObject holder;
        internal static ItemData plus, max;
        private static bool built, failed, building;

        internal static bool IsOurs(string key) => key == PlusKey || key == MaxKey;
        internal static int MaxGrade(string key) => key == MaxKey ? 2 : key == PlusKey ? 1 : 0;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ItemManager), nameof(ItemManager.FindItem))]
        private static bool FindItem_Prefix(ItemManager __instance, string __0, ref ItemData __result)
        {
            if (!IsOurs(__0)) return true;
            EnsureBuilt(__instance);
            __result = __0 == PlusKey ? plus : max;
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPriority(200)]
        [HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.CraftOpen))]
        private static void CraftOpen_Prefix()
        {
            AddRecipe(Plugin.PlantBenchID.Value, plus);
            AddRecipe(Plugin.ChaosBenchID.Value, max);
        }

        private static void EnsureBuilt(ItemManager im)
        {
            if (built || failed || building || im == null) return;
            building = true;
            try
            {
                holder = new GameObject("FarmPlus_fishtrap_items");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                var baseItem = im.FindItem(BaseKey);
                var herb1 = im.FindItem("herb_01");
                var herb2 = im.FindItem("herb_02");
                var leech = im.FindItem("animal_leech_01");
                if (baseItem == null) throw new Exception(BaseKey + " not found");

                plus = Make(im, baseItem, PlusKey, "魚取り・改", "Fish Trap+",
                    "水の上に置くと魚がかかる。中くらいの珍しさの魚までかかる。2・3マス目に虫を入れると、珍しい魚がかかりやすくなる（1つでゲーム内1日）。",
                    "Place it on water to catch fish, up to medium rarity. Put Worms in slots 2-3 to catch rarer fish more often (one Worm lasts an in-game day).",
                    new[] { (BaseKey, 1), ("herb_01", 2), ("herb_02", 2) });
                max = Make(im, baseItem, MaxKey, "魚取り・極", "Fish Trap EX",
                    "水の上に置くと魚がかかる。いちばん珍しい魚までかかる。2・3マス目に虫やおいしい虫を入れると、珍しい魚がかかりやすくなる（1つでゲーム内1日）。",
                    "Place it on water to catch fish, up to the rarest ones. Put Worms or Tasty Worms in slots 2-3 to catch rarer fish more often (one lasts an in-game day).",
                    new[] { (PlusKey, 1), ("ore_chaos_01", 2), ("animal_leech_01", 1) });

                // 見た目：改 = 魚取りに薬草・赤薬草の葉、極 = ヒルに葉をかぶせて紫に
                try
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var pi = Art.PlusIconSprite(baseItem.itemSprite, herb1?.itemSprite, herb2?.itemSprite);
                    if (pi != null) plus.itemSprite = pi;
                    var mi = Art.MaxIconSprite(leech?.itemSprite);
                    if (mi != null) max.itemSprite = mi;
                    // 置いたときの絵は、置かれた物体の側で差し替える（絵が読み込まれてから）
                    if (plus.itemObj != null) plus.itemObj.AddComponent<WorldSkin>().grade = 1;
                    if (max.itemObj != null) max.itemObj.AddComponent<WorldSkin>().grade = 2;
                    Plugin.Log.LogInfo($"art: icons {(pi != null ? "ok" : "NG")}/{(mi != null ? "ok" : "NG")} in {sw.ElapsedMilliseconds} ms");
                    DumpItemNames();
                    Art.Dump("out_plus_icon", plus.itemSprite);
                    Art.Dump("out_ex_icon", max.itemSprite);
                }
                catch (Exception e) { Plugin.Log.LogWarning("items: art failed: " + e); }

                built = plus != null && max != null;
                if (!built) failed = true;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("items: build failed: " + e);
            }
            finally { building = false; }
        }

        private static ItemData Make(ItemManager im, ItemData baseItem, string key, string ja, string en, string tipsJa, string tipsEn, (string, int)[] recipe)
        {
            var go = UnityEngine.Object.Instantiate(baseItem.gameObject, holder.transform);
            go.name = key;
            var d = go.GetComponent<ItemData>();
            d.itemName = ja;
            d.TipsText = tipsJa;
            // ゲームの言語番号ごと（0 = 日本語、1 = 英語、2 = 中国語 → 英語で代用）
            d.localizeName = ByLang(baseItem.localizeName, ja, en);
            d.localizedTipsText = ByLang(baseItem.localizedTipsText, tipsJa, tipsEn);
            // 置いたときの物体も自分用に複製して、中のマスを3つにする（1 = 獲物、2・3 = 餌）
            if (baseItem.itemObj != null)
            {
                var obj = UnityEngine.Object.Instantiate(baseItem.itemObj, holder.transform);
                obj.name = baseItem.itemObj.name;
                var info = obj.GetComponent<ItemInfo>();
                if (info != null) info.itemKey = key;
                var inv = obj.GetComponent<InventorySlot>();
                if (inv != null && inv.size < 3) inv.size = 3;
                d.itemObj = obj;
            }
            var ci = go.GetComponent<CraftInfo>() ?? go.AddComponent<CraftInfo>();
            var req = new List<CraftInfo.Required>();
            var names = new List<string>();
            foreach (var (k, n) in recipe)
            {
                var m = k == PlusKey ? plus : im.FindItem(k);
                if (m == null) { Plugin.Log.LogWarning($"items: material {k} not found"); continue; }
                req.Add(new CraftInfo.Required { itemData = m, count = n });
                names.Add($"{m.itemName}({k})x{n}");
            }
            ci.required = req.ToArray();
            ci.shopTrade = new CraftInfo.Required[0];
            Cache(im)[key] = d;
            Plugin.Log.LogInfo($"items: {ja} = {string.Join(" + ", names)}");
            return d;
        }

        private static void AddRecipe(int panel, ItemData item)
        {
            try
            {
                var m = Plugin.MN;
                EnsureBuilt(m?.itemMN);
                if (!built || item == null || m?.craftMN?.craftData == null || panel < 0 || panel >= m.craftMN.craftData.Length) return;
                var data = m.craftMN.craftData[panel];
                if (data == null) return;
                var ci = item.GetComponent<CraftInfo>();
                var list = new List<CraftInfo>(data.craftInfo ?? new CraftInfo[0]);
                if (ci == null || list.Contains(ci)) return;
                list.Add(ci);
                data.craftInfo = list.ToArray();
                Plugin.Log.LogInfo($"items: {item.itemName} added to craft {panel} ({data.craftName})");
            }
            catch (Exception e) { Plugin.Log.LogWarning("items: recipe add failed: " + e.Message); }
        }

        /// <summary>確認用：ゲームの全アイテムの key・日本語名・英語名を art_dump\item_names.tsv に書き出す（英語版の説明書き用）</summary>
        private static void DumpItemNames()
        {
            if (!Plugin.DumpArt.Value) return;
            try
            {
                var lines = new List<string>();
                foreach (var go in Resources.LoadAll<GameObject>("Items"))
                {
                    var d = go != null ? go.GetComponent<ItemData>() : null;
                    if (d == null) continue;
                    string key = go.name;
                    var info = d.itemObj != null ? d.itemObj.GetComponent<ItemInfo>() : null;
                    if (info != null && !string.IsNullOrEmpty(info.itemKey)) key = info.itemKey;
                    string en = d.localizeName != null && d.localizeName.Length > 1 ? d.localizeName[1] : "";
                    string tip = d.localizedTipsText != null && d.localizedTipsText.Length > 1 ? d.localizedTipsText[1] : "";
                    lines.Add(string.Join("\t", go.name, key, d.itemName, en, (tip ?? "").Replace("\n", " ").Replace("\t", " ")));
                }
                var dir = Path.Combine(Paths.PluginPath, "FarmPlus", "art_dump");
                Directory.CreateDirectory(dir);
                File.WriteAllLines(Path.Combine(dir, "item_names.tsv"), lines.ToArray());
                // キャラ名（npcID・日本語・英語）
                var npc = new List<string>();
                foreach (var go in Resources.LoadAll<GameObject>("NPCStats"))
                {
                    var st = go != null ? go.GetComponent<StatsData>() : null;
                    if (st == null) continue;
                    string en = st.localizedName != null && st.localizedName.Length > 1 ? st.localizedName[1] : "";
                    npc.Add($"{go.name}\t{st.charaName}\t{en}");
                }
                File.WriteAllLines(Path.Combine(dir, "npc_names.tsv"), npc.ToArray());
                Plugin.Log.LogInfo($"items: dumped {lines.Count} item names");
            }
            catch (Exception e) { Plugin.Log.LogWarning("items: name dump failed: " + e.Message); }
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

    // ================= 魚がかかる処理 =================
    internal static class Traps
    {
        // ゲームの 1日2回（0時・12時）の判定。この MOD の魚取りなら、ランクを抽選する
        [HarmonyPrefix]
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.TrapCheck))]
        private static bool TrapCheck_Prefix(GameManager __instance, InventorySlot tmpInventory, BreedInfo tmpBreed)
        {
            string key = tmpInventory != null ? tmpInventory.GetComponent<ItemInfo>()?.itemKey : null;
            if (!Items.IsOurs(key)) return true;
            try
            {
                var m = Plugin.MN;
                var pos = tmpInventory.transform.Find("Pos")?.gameObject;
                if (pos == null || pos.transform.childCount != 0) return false;
                if (Vector3.Distance(__instance.player.transform.position, tmpInventory.transform.position) <= 10f) return false;

                int bait = Bait.Use(tmpInventory, m, key == Items.MaxKey ? 2 : 1);   // 改は虫だけ、極は虫とおいしい虫
                int grade = Roll(bait, Items.MaxGrade(key));
                var water = tmpInventory.GetComponent<WaterInfo>();
                ItemData fish = null;
                for (int g = grade; g >= 0 && fish == null; g--) fish = SafeFish(m, water, g);
                if (fish == null) fish = m.itemMN.FindItem("fish_fish_01");
                m.itemMN.ItemToSlot(fish, tmpInventory.slots[0], 1);
                UnityEngine.Object.Instantiate(m.itemMN.capturedObj, pos.transform).transform.localPosition = Vector3.zero;
                __instance.TrapVisualCheck(tmpBreed, tmpInventory, tmpInventory.slots[0]);
                Plugin.Log.LogInfo($"trap {key}: bait={Bait.Name(bait)} grade={grade} -> {fish?.itemName}");
            }
            catch (Exception e) { Plugin.Log.LogWarning("trap: " + e); }
            return false;
        }

        private static ItemData SafeFish(ManagersScript m, WaterInfo water, int grade)
        {
            try
            {
                var f = m.itemMN.fishMN.GetFish(water, grade);
                return f;
            }
            catch { return null; } // その水にこのランクの魚がいない
        }

        private static int Roll(int bait, int maxGrade)
        {
            var cfg = bait == 2 ? Plugin.RatesTasty : bait == 1 ? Plugin.RatesWorm : Plugin.RatesNone;
            var w = Parse(cfg.Value);
            float total = w.Sum(), r = UnityEngine.Random.Range(0f, total);
            int g = 0;
            for (; g < w.Length - 1; g++) { if (r < w[g]) break; r -= w[g]; }
            return Mathf.Min(g, maxGrade);
        }

        private static float[] Parse(string s)
        {
            var w = new float[3];
            var p = (s ?? "").Split(',');
            for (int i = 0; i < 3; i++)
                w[i] = i < p.Length && float.TryParse(p[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? Mathf.Max(0f, v) : 0f;
            if (w.Sum() <= 0f) w[0] = 1f;
            return w;
        }

        // 回収係の NPC：ゲームは「trap_fish_01」だけを名指しで調べるので、この MOD の魚取りも同じに扱う
        [HarmonyPrefix]
        [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.HarvestableCheck))]
        private static bool HarvestableCheck_Prefix(InventorySlot tmpInventory, ref int __result)
        {
            string key = tmpInventory != null ? tmpInventory.GetComponent<ItemInfo>()?.itemKey : null;
            if (!Items.IsOurs(key)) return true;
            __result = -1;
            var inv = Plugin.MN?.inventory;
            if (inv == null) return false;
            for (int i = 0; i < tmpInventory.size; i++)
            {
                var s = inv.GetCurrentItemSlot(tmpInventory, i);
                if (!string.IsNullOrEmpty(s.itemKey) && s.itemKey.StartsWith("fish")) { __result = i; break; }
            }
            return false;
        }

        // 回収したあと、獲物の見た目を片づける（ゲームの魚取りと同じ）
        [HarmonyPostfix]
        [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.WorkResult))]
        private static void WorkResult_Postfix(WorkPlace subWorkPlace)
        {
            try
            {
                if (subWorkPlace == null) return;
                string key = subWorkPlace.GetComponent<ItemInfo>()?.itemKey;
                if (!Items.IsOurs(key)) return;
                var inv = subWorkPlace.GetComponent<InventorySlot>();
                if (inv != null && string.IsNullOrEmpty(Plugin.MN.inventory.GetCurrentItemSlot(inv, 0).itemKey))
                    Plugin.MN.gameMN.TrapLoad(inv);
            }
            catch (Exception e) { Plugin.Log.LogWarning("trap harvest: " + e.Message); }
        }
    }

    // ================= 餌 =================
    internal static class Bait
    {
        // 置き場所ごとの「今効いている餌」と「切れる時刻」（ゲーム内の通算の分）
        private static readonly Dictionary<string, (int type, double until)> state = new Dictionary<string, (int, double)>();
        private static string path;

        internal static string Name(int t) => t == 2 ? "worm_02" : t == 1 ? "worm_01" : "none";

        internal static void Load()
        {
            path = Path.Combine(Paths.ConfigPath, "FarmPlus_fishtrap_bait.txt");
            try
            {
                // テスト版の記録（FishTrapPlus_bait.txt）しか無ければ、そちらを読む（次の保存から新しい名前になる）
                var src = path;
                if (!File.Exists(src)) src = Path.Combine(Paths.ConfigPath, "FishTrapPlus_bait.txt");
                if (!File.Exists(src)) return;
                foreach (var line in File.ReadAllLines(src))
                {
                    var p = line.Split('\t');
                    if (p.Length >= 3 && int.TryParse(p[1], out var t) &&
                        double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var u))
                        state[p[0]] = (t, u);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("bait load: " + e.Message); }
        }

        private static void Save()
        {
            try
            {
                File.WriteAllLines(path, state.Select(kv => $"{kv.Key}\t{kv.Value.type}\t{kv.Value.until.ToString("R", CultureInfo.InvariantCulture)}").ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("bait save: " + e.Message); }
        }

        private static string Key(ManagersScript m, Transform t)
        {
            int slot = 0;
            try { slot = m.save != null ? m.save.currentLoadID : 0; } catch { }
            var p = t.position;
            return $"{slot}:{Mathf.RoundToInt(p.x * 10)},{Mathf.RoundToInt(p.y * 10)},{Mathf.RoundToInt(p.z * 10)}";
        }

        private static double Now(ManagersScript m) => m.gameMN.dayCount * (double)m.gameMN.dayTime + m.gameMN.tmpDayTime;

        /// <summary>
        /// 今の餌（0 = なし、1 = 虫、2 = おいしい虫）。切れていれば、入っている餌を1つ使って効果をはじめる。
        /// maxType：この魚取りで使える餌（1 = 虫だけ、2 = 虫とおいしい虫）
        /// </summary>
        internal static int Use(InventorySlot inv, ManagersScript m, int maxType)
        {
            string key = Key(m, inv.transform);
            double now = Now(m);
            if (state.TryGetValue(key, out var s) && s.until > now && s.type <= maxType) return s.type;
            int type = 0;
            // おいしい虫を先に使う
            foreach (var (item, t) in new[] { ("worm_02", 2), ("worm_01", 1) })
            {
                if (t > maxType) continue;
                for (int i = 1; i < inv.size && type == 0; i++)
                {
                    var slot = m.inventory.GetCurrentItemSlot(inv, i);
                    if (slot.itemKey == item && slot.stack > 0)
                    {
                        m.inventory.ConsumeSlotItem(slot, 1);
                        type = t;
                    }
                }
                if (type != 0) break;
            }
            if (type != 0) state[key] = (type, now + Plugin.BaitMinutes.Value);
            else state.Remove(key);
            Save();
            return type;
        }
    }
}
