using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// 養豚場ごとの「育てる動物」の設定。植木鉢と同じく ItemInfo.stack（セーブに一緒に保存される数値）に番号で覚えさせる。
    ///  0 = 豚（元のまま） / 7201 = 豚 / 7202 = 牛（ミルキー） / 7203 = 鮫
    /// 牛・鮫では、仲間の飼育で豚が生まれる瞬間に、そのぶんを牛・鮫の解体で出る物に置きかえて収穫箱に入れる。
    /// </summary>
    internal static class FarmMode
    {
        internal static readonly string[] Modes = { "Pig", "Cow", "Shark" };
        private const int Base = 7201;
        private static readonly Dictionary<InventorySlot, string> fallback = new Dictionary<InventorySlot, string>();

        private static bool Ours(int v) => v >= Base && v < Base + Modes.Length;

        internal static bool IsFarm(InventorySlot inv) => inv != null && HarvestBox.KeyOf(inv) == ChestPatch.PigFarm;

        internal static string Get(InventorySlot farm)
        {
            if (farm == null) return "Pig";
            var info = farm.GetComponent<ItemInfo>();
            if (info != null && Ours(info.stack)) return Modes[info.stack - Base];
            return fallback.TryGetValue(farm, out var m) ? m : "Pig";
        }

        internal static void Set(InventorySlot farm, string mode)
        {
            int i = Array.IndexOf(Modes, mode);
            if (farm == null || i < 0) return;
            var info = farm.GetComponent<ItemInfo>();
            if (info != null && (info.stack == 0 || Ours(info.stack))) info.stack = Base + i;
            else
            {
                fallback[farm] = mode;
                Plugin.Log.LogWarning($"farm: stack={info?.stack} is in use, setting kept until restart only");
            }
        }

        /// <summary>解体の元にするキャラ番号。rare = ゲームが5回に1回出す上位種（ポーク）のとき</summary>
        internal static int NpcID(string mode, bool rare)
        {
            switch (mode)
            {
                case "Cow": return rare ? 63 : 62;     // ピンクミルキー / ミルキー
                case "Shark": return 70;               // サメ
                default: return rare ? 64 : 55;        // ポーク / 豚
            }
        }

        internal static string Name(string mode)
        {
            switch (mode)
            {
                case "Cow": return L.T("牛", "Cow");
                case "Shark": return L.T("鮫", "Shark");
                default: return L.T("豚", "Pig");
            }
        }
    }

    /// <summary>
    /// 罠（ベアトラップ・ケージトラップ）を、飼育の仕事の「仕事場」にする。
    /// 獲物がかかっている罠だけが仕事場として選ばれ、飼育の仲間が歩いて行って作業し、1回の仕事で罠1つを解体して収穫箱に入れる。
    /// （植木鉢を1回の仕事で1か所収穫するのと同じ流れ。ゲームの「仕事場を探す → 歩く → 作業 → 結果」をそのまま使う）
    /// </summary>
    internal class TrapWork : MonoBehaviour
    {
        /// <summary>このMODが罠に付けた仕事場</summary>
        internal static readonly HashSet<WorkPlace> Ours = new HashSet<WorkPlace>();
        private static Dictionary<string, int> keyToID;
        private float next;

        // ---- 罠に仕事場を付ける（新しく置いた罠も拾えるよう、定期的に見回る）----
        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Mathf.Max(1f, Plugin.TrapCheckSeconds.Value);
            try { Register(); }
            catch (Exception e) { Plugin.Log.LogWarning("trap: " + e.Message); }
        }

        private static void Register()
        {
            var m = Plugin.MN;
            var breeds = m?.buildMN?.breedList;
            var list = m?.buildMN?.workPlaceList;
            if (breeds == null || list == null) return;
            Ours.RemoveWhere(w => w == null);
            foreach (var b in breeds)
            {
                if (b == null || b.breedType != BreedInfo.BreedType.Trap) continue;
                var wp = b.GetComponent<WorkPlace>();
                if (wp == null)
                {
                    wp = b.gameObject.AddComponent<WorkPlace>();
                    wp.workType = NPCMove.WorkType.Breed;
                    wp.users = new GameObject[1];             // 1つの罠に行くのは1人だけ
                    Ours.Add(wp);
                }
                if (Ours.Contains(wp) && !list.Contains(wp)) list.Add(wp);
            }
        }

        internal static bool Enabled(BreedInfo b) =>
            (b.trapType == BreedInfo.TrapType.Medium && Plugin.BearTrap.Value)
            || (b.trapType == BreedInfo.TrapType.Small && Plugin.CageTrap.Value);

        /// <summary>この罠に、いま仕事（解体）があるか：獲物がかかっていて、プレイヤーが中身を開いておらず、入る収穫箱がある</summary>
        internal static bool HasJob(WorkPlace wp)
        {
            var b = wp.GetComponent<BreedInfo>();
            if (b == null || !Enabled(b) || !wp.gameObject.activeInHierarchy) return false;
            var m = Plugin.MN;
            var inv = wp.GetComponent<InventorySlot>();
            var slot = Catch(inv);
            if (slot == null) return false;
            if (m.inventory.tmpSubInventory == inv && m.inventory.subInventory.activeSelf) return false;
            int id = IDOf(slot.itemKey);
            if (id < 0) return false;
            var drops = HarvestBox.Drops(id, Math.Max(1, slot.stack));
            return drops.Count > 0 && HarvestBox.Find(inv, drops) != null;
        }

        private static ItemSlot Catch(InventorySlot inv)
        {
            if (inv == null || inv.slots == null || inv.slots.Length == 0) return null;
            var s = inv.slots[0];
            return s != null && !string.IsNullOrEmpty(s.itemKey) ? s : null;
        }

        /// <summary>仲間が罠での作業を終えたとき：その罠1つを解体して収穫箱へ</summary>
        internal static void Butcher(CommonStates worker, WorkPlace wp)
        {
            var m = Plugin.MN;
            var trap = wp.GetComponent<BreedInfo>();
            var inv = wp.GetComponent<InventorySlot>();
            var slot = Catch(inv);
            if (trap == null || slot == null) return;                 // 歩いている間にプレイヤーが取り出した
            int id = IDOf(slot.itemKey);
            if (id < 0) return;
            var drops = HarvestBox.Drops(id, Math.Max(1, slot.stack), withRandom: true);
            if (drops.Count == 0) return;
            var box = HarvestBox.Find(inv, drops);
            if (box == null) return;
            HarvestBox.Put(box, drops);
            Plugin.Log.LogInfo($"trap {HarvestBox.KeyOf(inv)}: {worker.charaName} butchered {slot.itemKey} -> {HarvestBox.Describe(drops)}");

            // 罠を空にする：中身・かかっている動物の絵を消して、罠を開いた見た目に戻す
            m.inventory.SlotClear(slot);
            var pos = inv.transform.Find("Pos");
            if (pos != null)
                for (int i = pos.childCount - 1; i >= 0; i--)
                {
                    var c = pos.GetChild(i).gameObject;
                    c.SetActive(false);
                    Destroy(c);
                }
            m.gameMN.TrapVisualCheck(trap, inv, slot);
        }

        /// <summary>動物のアイテム名 → ゲームのキャラ番号。ゲームの対応表（NPCIDToItem）を逆に引く</summary>
        private static int IDOf(string key)
        {
            var m = Plugin.MN;
            if (m?.npcMN?.npcPrefab == null) return -1;
            if (keyToID == null)
            {
                keyToID = new Dictionary<string, int>();
                for (int i = 0; i < m.npcMN.npcPrefab.Length; i++)
                {
                    string k = null;
                    try { k = m.itemMN.NPCIDToItem(i); } catch { }
                    if (!string.IsNullOrEmpty(k) && !keyToID.ContainsKey(k)) keyToID[k] = i;
                }
            }
            return keyToID.TryGetValue(key, out var id) ? id : -1;
        }
    }

    /// <summary>仲間が仕事場を選ぶとき：罠は「獲物がかかっていて解体できる」ときだけ選ばれる</summary>
    [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.WorkPlaceAvailable))]
    internal static class TrapAvailable
    {
        private static void Postfix(WorkPlace tmpPlace, ref bool __result)
        {
            if (tmpPlace != null && TrapWork.Ours.Contains(tmpPlace)) __result = TrapWork.HasJob(tmpPlace);
        }
    }

    /// <summary>
    /// ゲームは仕事場を「仲間から10以内」でしか探さない。罠は離れた所に置くことが多いので、
    /// 飼育の仕事場が近くに無かったときだけ、TrapRange の距離まで広げて罠を探す
    /// </summary>
    [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.FindWorkPlace))]
    internal static class TrapFind
    {
        private static void Postfix(CommonStates common, NPCMove.WorkType searchType, string placeName, ref WorkPlace __result)
        {
            if (__result != null || searchType != NPCMove.WorkType.Breed || !string.IsNullOrEmpty(placeName) || common == null) return;
            float best = Plugin.TrapRange.Value;
            foreach (var wp in TrapWork.Ours)
            {
                if (wp == null || wp.users == null || wp.users[0] != null) continue;
                float d = Vector3.Distance(common.transform.position, wp.transform.position);
                if (d > best || !TrapWork.HasJob(wp)) continue;
                best = d; __result = wp;
            }
        }
    }

    /// <summary>仲間が罠での作業を終えたとき：ゲームの飼育の結果（豚を育てる処理）の代わりに、その罠を解体する</summary>
    [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.WorkResult))]
    internal static class TrapResult
    {
        private static bool Prefix(CommonStates common, WorkPlace workPlace)
        {
            if (workPlace == null || !TrapWork.Ours.Contains(workPlace) || common == null) return true;
            try
            {
                common.ExpChange(20.0);                                   // ほかの仕事と同じだけ経験値と水分
                common.water = Mathf.Max(0f, common.water - 1f);
                TrapWork.Butcher(common, workPlace);
            }
            catch (Exception e) { Plugin.Log.LogWarning("trap result: " + e.Message); }
            return false;
        }
    }
}
