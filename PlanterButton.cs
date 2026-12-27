using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmPlus
{
    /// <summary>表示の言語。ゲームの言語設定が日本語なら日本語、それ以外は英語</summary>
    internal static class L
    {
        internal static bool Ja
        {
            get
            {
                try { return SaveManager.SaveSettingStatic.lang == 0; }
                catch { return true; }
            }
        }

        internal static string T(string ja, string en) => Ja ? ja : en;
    }

    /// <summary>
    /// 植木鉢ごとの「収穫するもの」の設定。
    /// 植木鉢の ItemInfo.stack（ゲームのセーブに一緒に保存される数値。植木鉢では使われていない）に番号で覚えさせる。
    ///  0 = 設定ファイルの初期値に従う / 7101 = 種 / 7102 = 作物 / 7103 = 交互
    /// </summary>
    internal static class PlanterMode
    {
        internal static readonly string[] Modes = { "Seed", "Crop", "Both" };        // 番号の並び（7101〜）
        internal static readonly string[] Cycle = { "Crop", "Seed", "Both" };        // ボタンを押したときの順番
        private const int Base = 7101;
        private static readonly Dictionary<InventorySlot, string> fallback = new Dictionary<InventorySlot, string>();
        private static readonly Dictionary<InventorySlot, bool> flip = new Dictionary<InventorySlot, bool>();

        private static bool Ours(int v) => v >= Base && v < Base + Modes.Length;

        internal static string Get(InventorySlot planter)
        {
            if (planter == null) return Plugin.HarvestMode.Value;
            var info = planter.GetComponent<ItemInfo>();
            if (info != null && Ours(info.stack)) return Modes[info.stack - Base];
            if (fallback.TryGetValue(planter, out var m)) return m;
            return Plugin.HarvestMode.Value;
        }

        internal static void Set(InventorySlot planter, string mode)
        {
            int i = Array.IndexOf(Modes, mode);
            if (planter == null || i < 0) return;
            var info = planter.GetComponent<ItemInfo>();
            if (info != null && (info.stack == 0 || Ours(info.stack)))
                info.stack = Base + i;                       // セーブすると一緒に保存される
            else
            {
                fallback[planter] = mode;                   // 万一ほかの用途で使われていたら、ゲーム中だけ覚える
                Plugin.Log.LogWarning($"planter: stack={info?.stack} is in use, setting kept until restart only");
            }
        }

        /// <summary>この植木鉢の収穫を種にするか（交互は植木鉢ごとに交互）</summary>
        internal static bool UseSeed(InventorySlot planter)
        {
            string mode = Get(planter);
            if (mode == "Seed") return true;
            if (mode != "Both" || planter == null) return false;
            bool f = !(flip.TryGetValue(planter, out var v) && v);
            flip[planter] = f;
            return f;
        }

        internal static string Name(string mode)
        {
            switch (mode)
            {
                case "Seed": return L.T("種", "Seed");
                case "Both": return L.T("交互", "Alternate");
                default: return L.T("作物", "Crop");
            }
        }
    }

    /// <summary>
    /// 植木鉢の中身の画面を開いているとき、「All in」ボタンの上に「収穫：○○」ボタンを出す。
    /// ゲームの「All out」ボタンを複製して作るので、見た目がそろい、押したときに後ろの地面がクリックされることもない。
    /// 押すたびに 作物 → 種 → 交互 → 作物… と、開いている植木鉢だけ切り替わる。
    /// </summary>
    internal class PlanterButton : MonoBehaviour
    {
        private Button btn;
        private TextMeshProUGUI txt;
        private bool failed;

        private void Update()
        {
            var inv = Plugin.MN?.inventory;
            if (inv == null || inv.subInventory == null) return;
            if (btn == null && !failed) Build(inv);
            if (btn == null) return;
            var target = inv.tmpSubInventory;
            bool planter = IsPlanter(target), farm = FarmMode.IsFarm(target);
            bool show = inv.subInventory.activeSelf && (planter || farm);
            if (btn.gameObject.activeSelf != show) btn.gameObject.SetActive(show);
            if (show && txt != null)
            {
                string label = planter
                    ? L.T("収穫：", "Harvest: ") + PlanterMode.Name(PlanterMode.Get(target))
                    : L.T("飼育：", "Raise: ") + FarmMode.Name(FarmMode.Get(target));   // 養豚場
                if (txt.text != label) txt.text = label;
            }
        }

        private static bool IsPlanter(InventorySlot inv)
        {
            if (inv == null) return false;
            var b = inv.GetComponent<BreedInfo>();
            return b != null && b.breedType == BreedInfo.BreedType.Planter;
        }

        private void Build(InventoryManager inv)
        {
            try
            {
                var src = inv.subInventory.transform.Find("AlloutButton") as RectTransform;
                var top = inv.subInventory.transform.Find("AllInButton") as RectTransform;
                if (src == null || top == null) { failed = true; Plugin.Log.LogWarning("planter button: game buttons not found"); return; }

                var go = Instantiate(src.gameObject, src.parent);
                go.name = "FarmPlus_PlanterButton";
                // ゲームの文字差し替え（言語ごとの表示）部品が付いていたら外す。付いたままだと「All out」に戻される
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && mb.GetType().Name.IndexOf("Locali", StringComparison.OrdinalIgnoreCase) >= 0) DestroyImmediate(mb);

                // 置き場所：「All in」の真上。幅は右へ広げる（左端はそろえる）
                var rt = (RectTransform)go.transform;
                float w = top.rect.width, h = top.rect.height, W = w * 2.6f;
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, W);
                rt.anchoredPosition = top.anchoredPosition + new Vector2((W - w) * top.pivot.x, h + 4f);

                txt = go.GetComponentInChildren<TextMeshProUGUI>(true);
                if (txt != null)
                {
                    txt.enableWordWrapping = false;
                    txt.overflowMode = TextOverflowModes.Overflow;
                    // 「All out」の字体は英字だけで日本語の字が入っていないので、文字化けする。
                    // 日本語が出ている名前の欄（「石のプランター」の所）の字体を借りる
                    var jp = inv.subInventory.transform.Find("InventoryName/Text")?.GetComponent<TextMeshProUGUI>();
                    if (jp != null && jp.font != null)
                    {
                        txt.font = jp.font;
                        txt.fontSharedMaterial = jp.fontSharedMaterial;
                    }
                }

                btn = go.GetComponent<Button>();
                btn.onClick = new Button.ButtonClickedEvent();   // ゲームの「All out」の動きは外す
                btn.onClick.AddListener(OnClick);
                go.SetActive(false);
                Plugin.Log.LogInfo("planter button ready");
            }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("planter button: " + e); }
        }

        private void OnClick()
        {
            var m = Plugin.MN;
            var planter = m?.inventory?.tmpSubInventory;
            if (FarmMode.IsFarm(planter))
            {
                // 養豚場：豚 → 牛 → 鮫 → 豚…
                int k = Array.IndexOf(FarmMode.Modes, FarmMode.Get(planter));
                string mode = FarmMode.Modes[(k + 1) % FarmMode.Modes.Length];
                FarmMode.Set(planter, mode);
                m.sound.GoSound(195, m.inventory.transform.position);
                Plugin.Log.LogInfo($"farm {planter.GetComponent<ItemInfo>()?.buildID}: raise -> {mode}");
                return;
            }
            if (!IsPlanter(planter)) return;
            int i = Array.IndexOf(PlanterMode.Cycle, PlanterMode.Get(planter));
            string next = PlanterMode.Cycle[(i + 1) % PlanterMode.Cycle.Length];
            PlanterMode.Set(planter, next);
            m.sound.GoSound(195, m.inventory.transform.position);    // ゲームのボタンと同じ音
            Plugin.Log.LogInfo($"planter {planter.GetComponent<ItemInfo>()?.buildID}: harvest -> {next}");
        }
    }
}
