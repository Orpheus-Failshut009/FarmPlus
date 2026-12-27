using HarmonyLib;
using System;
using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>ゲームの動物（キャラ番号）の Spine の絵を調べる</summary>
    internal static class Animals
    {
        internal const int Pig = 55, Milky = 62, Shark = 70;

        internal static SkeletonAnimation Anim(int id)
        {
            var prefabs = Plugin.MN?.npcMN?.npcPrefab;
            if (prefabs == null || id < 0 || id >= prefabs.Length || prefabs[id] == null) return null;
            var c = prefabs[id].GetComponent<CommonStates>();
            if (c != null && c.anim != null) return c.anim;
            return prefabs[id].GetComponentInChildren<SkeletonAnimation>(true);
        }

        /// <summary>動物の絵の大きさ（元の物体から見た大きさ）</summary>
        internal static float Size(SkeletonAnimation sa)
        {
            if (sa == null) return 0f;
            var root = sa.transform.root;
            float s = Mathf.Abs(sa.transform.lossyScale.x) / Mathf.Max(1e-5f, Mathf.Abs(root.lossyScale.x));
            return s;
        }

        /// <summary>
        /// 表示に使うスキン：元の動物に決まっていればそれ。無く、基本のスキンが空っぽなら、最初の名前付きスキン
        /// （クモなどは基本のスキンに絵が無く、名前付きスキンで初めて表示される）
        /// </summary>
        internal static string SkinOf(SkeletonAnimation src)
        {
            if (!string.IsNullOrEmpty(src.initialSkinName)) return src.initialSkinName;
            var d = src.skeletonDataAsset?.GetSkeletonData(true);
            if (d == null) return src.initialSkinName;
            int n = d.DefaultSkin != null ? d.DefaultSkin.Attachments.Count : 0;
            if (n == 0)
                foreach (var sk in d.Skins)
                    if (sk != d.DefaultSkin && sk.Attachments.Count > 0) return sk.Name;
            return src.initialSkinName;
        }

        /// <summary>立ち姿のアニメーション：name があればそれ、無ければ idle を含むもの、無ければ最初のもの</summary>
        internal static string Pick(Spine.SkeletonData d, params string[] names)
        {
            foreach (var n in names) if (!string.IsNullOrEmpty(n) && d.FindAnimation(n) != null) return n;
            foreach (var a in d.Animations) if (a.Name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0) return a.Name;
            return d.Animations.Count > 0 ? d.Animations.Items[0].Name : null;
        }
    }

    /// <summary>
    /// 置いた牛舎・養鮫場の見た目を差し替える（置かれた物体についていて、出てきたときに1回動く）
    ///  - 牛舎：中の豚をミルキーに
    ///  - 養鮫場：中の豚をサメに。地面を海に、柵と横板を「石造りのプール（小）」に替え、樽と草を消す
    /// </summary>
    internal class FarmSkin : MonoBehaviour
    {
        private int tries;

        private void Start() => Try();
        private void Update() { if (tries > 0 && tries < 20) Try(); }

        private void Try()
        {
            tries++;
            bool ok = false;
            try
            {
                var def = Farms.ByKey(HarvestBox.KeyOf(this));
                if (def == null) ok = true;   // 養豚場の部品を複製した元の物（置かれていない物）など
                else
                {
                    ok = SwapAnimals(def);
                    if (ok && def.Pond) Pond();
                    if (ok && Plugin.DumpStage.Value) Stages.Dump();
                    if (ok && def.Look != null) Decor.Apply(transform, def.Look, def.Key);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("skin: " + e); ok = true; }
            if (ok) { tries = 1000; enabled = false; }
            else if (tries == 19) Plugin.Log.LogWarning("skin: animal data not ready, keeping the pigs");
        }

        /// <summary>
        /// 中の豚の Spine を、ほかの動物の Spine に入れ替える。大きさは豚との比で合わせる。
        /// 動物が複数のときは、中の豚に順番に割り当てる（4匹で2種類なら 2匹ずつ）
        /// </summary>
        private bool SwapAnimals(FarmDef def)
        {
            var slots = def.Look?.Slots;
            int[] ids = def.Animals;
            if (slots != null) { ids = new int[slots.Length]; for (int k = 0; k < slots.Length; k++) ids[k] = slots[k].Animal; }
            float extra = def.Look != null ? def.Look.AnimalScale : 1f;
            var pig = Animals.Anim(Animals.Pig);
            var srcs = new SkeletonAnimation[ids.Length];
            for (int k = 0; k < ids.Length; k++)
            {
                srcs[k] = Animals.Anim(ids[k]);
                if (srcs[k] == null || srcs[k].skeletonDataAsset == null) return false;
            }
            float ps = Animals.Size(pig);
            int n = 0;
            var names = new List<string>();
            foreach (var sa in GetComponentsInChildren<SkeletonAnimation>(true))
            {
                int idx = n % srcs.Length;
                var src = srcs[idx];
                int me = n;
                n++;
                // 消す指定の動物（豚の置き場所が斜め・宙に浮いているものなど）
                var hideList = def.Look?.HideAnimals;
                if (hideList != null && Array.IndexOf(hideList, me) >= 0)
                {
                    sa.gameObject.SetActive(false);
                    names.Add($"#{me} hidden (pos {sa.transform.localPosition}, rot {sa.transform.localEulerAngles})");
                    continue;
                }
                if (sa.skeletonDataAsset == src.skeletonDataAsset) continue;
                float ratio = 1f, ss = Animals.Size(src);
                if (ps > 1e-5f && ss > 1e-5f) ratio = Mathf.Clamp(ss / ps, 0.5f, Plugin.AnimalScaleMax.Value);
                ratio *= extra;
                // 並びの指定があれば、その位置へ（床の上、横 X・奥行き Z）
                if (slots != null && idx < slots.Length)
                    sa.transform.localPosition = new Vector3(slots[idx].X, 0.01f, slots[idx].Z);
                string cur = sa.AnimationName;
                // 豚の動きが残ったまま新しい骨組みに当てると、骨の数が違って壊れる。先に動きを消してから入れ替える
                sa.AnimationState?.ClearTracks();
                AccessTools.Field(typeof(SkeletonAnimation), "_animationName")?.SetValue(sa, null);
                sa.skeletonDataAsset = src.skeletonDataAsset;
                sa.initialSkinName = Animals.SkinOf(src);
                sa.Initialize(true);
                var per = def.Look?.AnimPerIndex;
                string want = per != null && me < per.Length && per[me] != null ? per[me] : def.Look?.AnimName;
                string anim = want != null && sa.Skeleton.Data.FindAnimation(want) != null ? want : Animals.Pick(sa.Skeleton.Data, cur, src.AnimationName);
                if (anim != null) sa.AnimationState.SetAnimation(0, anim, true);
                // 表情（媚薬・指輪を付けたときと同じ「Face_rut」を、ゲームと同じ 3 番目の動きの段で流す）
                string face = def.Look?.FaceAnim;
                if (face != null && sa.Skeleton.Data.FindAnimation(face) != null) sa.AnimationState.SetAnimation(3, face, true);
                else if (face != null) names.Add($"(#{me} has no {face})");
                var ls = sa.transform.localScale;
                sa.transform.localScale = new Vector3(ls.x * ratio, ls.y * ratio, ls.z * ratio);
                names.Add($"#{me} {src.skeletonDataAsset.name}('{sa.initialSkinName}' {anim} x{ratio:0.00} pos {sa.transform.localPosition} rot {sa.transform.localEulerAngles})");
            }
            Plugin.Log.LogInfo($"skin {HarvestBox.KeyOf(this)}: {n} animals -> {string.Join(", ", names.ToArray())}");
            return true;
        }

        // ---------- 養鮫場 ----------
        private static readonly string[] Hide = { "woodbox_01", "bg_tree_01", "farm_01_fence", "bridge_01_width" };

        private void Pond()
        {
            var ground = transform.Find("farm_01_ground")?.GetComponent<SpriteRenderer>();
            Bounds gb = ground != null ? ground.bounds : new Bounds(transform.position, new Vector3(2.6f, 0f, 2.6f));

            // 樽・草・柵・横板を消す
            foreach (Transform t in transform)
                foreach (var h in Hide)
                    if (t.name.StartsWith(h)) { t.gameObject.SetActive(false); break; }

            // 地面を海に
            if (ground != null)
            {
                var sea = SeaSprite();
                if (sea != null)
                {
                    var old = ground.sprite.bounds.size; var nw = sea.bounds.size;
                    ground.sprite = sea;
                    var ls = ground.transform.localScale;
                    if (nw.x > 1e-5f && nw.y > 1e-5f) ground.transform.localScale = new Vector3(ls.x * old.x / nw.x, ls.y * old.y / nw.y, ls.z);
                    Plugin.Log.LogInfo($"skin shark: ground -> {sea.name}");
                }
                else
                {
                    // 海の絵が無いときは地面を隠す（水はプールの水面で見える）
                    ground.gameObject.SetActive(false);
                    Plugin.Log.LogInfo("skin shark: no sea sprite, ground hidden (pool water is shown)");
                }
            }

            // 石造りのプール（小）の見た目を置く（見た目の部品だけ残し、水に入れる判定などは外す）
            var pool = Plugin.MN?.itemMN?.FindItem("deco_pool_02");
            if (pool?.itemObj == null) { Plugin.Log.LogWarning("skin shark: deco_pool_02 not found"); return; }
            // 元の物を一時的に止めてから複製する（複製した瞬間にゲームの処理が動き出さないように）
            var srcObj = pool.itemObj;
            bool was = srcObj.activeSelf;
            srcObj.SetActive(false);
            GameObject p;
            try { p = Instantiate(srcObj, transform); }
            finally { srcObj.SetActive(was); }
            p.name = "FP_pool";
            p.transform.localPosition = Vector3.zero;
            p.transform.localRotation = Quaternion.identity;
            Strip(p);
            p.SetActive(true);
            var water = p.transform.Find("pool");
            if (water != null) water.gameObject.SetActive(true);
            // 大きさと位置：プールの見た目の範囲を、地面の範囲に合わせる（横幅・奥行きの小さい方の比で）
            if (Visual(p, out var pb) && pb.size.x > 1e-4f)
            {
                float k = gb.size.x / pb.size.x;
                if (pb.size.z > 1e-4f && gb.size.z > 1e-4f) k = Mathf.Min(k, gb.size.z / pb.size.z);
                k *= Plugin.PoolScale.Value;
                p.transform.localScale = p.transform.localScale * k;
                Visual(p, out pb);
                var shift = new Vector3(gb.center.x - pb.center.x, gb.min.y - pb.min.y, gb.center.z - pb.center.z);
                p.transform.position += shift;
                Plugin.Log.LogInfo($"skin shark: pool fitted x{k:0.000} ground={gb.size} pool={pb.size}");
            }
        }

        /// <summary>見た目（絵・メッシュ）以外の部品を外す。当たり判定・アイテムの情報・水の判定・ゲームの処理など</summary>
        private static void Strip(GameObject go)
        {
            var keep = new HashSet<Type> { typeof(Transform), typeof(SpriteRenderer), typeof(MeshRenderer), typeof(MeshFilter), typeof(SkeletonAnimation) };
            // 画面上の表示（itemColor など）は丸ごと消す
            foreach (var cr in go.GetComponentsInChildren<CanvasRenderer>(true)) if (cr != null) DestroyImmediate(cr.gameObject);
            // 依存のある部品が先に消せないことがあるので、何回か回す
            for (int pass = 0; pass < 3; pass++)
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || keep.Contains(c.GetType())) continue;
                    if (c is Collider || c is Rigidbody || c is MonoBehaviour || c is Behaviour)
                        try { DestroyImmediate(c); } catch { }
                }
        }

        /// <summary>絵・メッシュの範囲（ワールド座標）</summary>
        private static bool Visual(GameObject go, out Bounds b)
        {
            b = new Bounds(); bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (!(r is SpriteRenderer) && !(r is MeshRenderer)) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }

        private static Sprite seaCache; private static bool seaTried;

        /// <summary>海の絵：「海のエリア」の物体の中でいちばん大きな絵（無ければ null）</summary>
        private static Sprite SeaSprite()
        {
            if (seaTried) return seaCache;
            seaTried = true;
            // 「海のエリア」の絵だけを使う（プールの物から探すと、水面ではなく花の絵などを拾ってしまうため）
            foreach (var key in new[] { "block_water_01" })
            {
                var obj = Plugin.MN?.itemMN?.FindItem(key)?.itemObj;
                if (obj == null) continue;
                Sprite best = null; float area = 0f;
                foreach (var sr in obj.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.sprite == null) continue;
                    float a = sr.sprite.rect.width * sr.sprite.rect.height;
                    if (a > area) { area = a; best = sr.sprite; }
                }
                if (best != null) { seaCache = best; Plugin.Log.LogInfo($"skin shark: sea sprite from {key}: {best.name}"); break; }
            }
            return seaCache;
        }
    }

    /// <summary>設備のアイコンを、動物の絵が読み込まれてから1回作る</summary>
    internal class IconWorker : MonoBehaviour
    {
        private float next; private int tries; private bool done;

        private void Update()
        {
            if (done || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 3f;
            if (Items.baseIcon == null) return;
            foreach (var f in Farms.All) if (f.Item == null) return;
            foreach (var f in Farms.All)
                if (Animals.Anim(f.Animals[0]) == null) { if (++tries > 40) done = true; return; }
            done = true;
            var ok = new List<string>();
            foreach (var f in Farms.All)
            {
                try
                {
                    Art.Img fig = null;
                    var iconItem = string.IsNullOrEmpty(f.IconItem) ? null : Plugin.MN.itemMN.FindItem(f.IconItem)?.itemSprite;
                    if (iconItem != null) fig = Art.Read(iconItem);
                    if (fig == null)
                    {
                        var a = Animals.Anim(f.Animals[0]);
                        fig = Emblem.RenderSpine(a.skeletonDataAsset, Animals.SkinOf(a), Animals.Pick(a.skeletonDataAsset.GetSkeletonData(true), "A_idle"));
                    }
                    // 写した絵がほぼ透明（何も写っていない）なら、写せなかったものとして扱う
                    if (fig != null)
                    {
                        int opaque = 0;
                        foreach (var c in fig.P) if (c.a > 0.5f) opaque++;
                        Plugin.Log.LogInfo($"art: icon {f.Key} figure {fig.W}x{fig.H} opaque {opaque * 100f / fig.P.Length:0.0}%");
                        if (opaque < fig.P.Length / 100) fig = null;
                    }
                    // 動物の姿が写せなかったとき（クモなど）は、材料のアイテム（捕まえた動物）のアイコンを使う
                    if (fig == null && !string.IsNullOrEmpty(f.RecipeKey))
                    {
                        var s2 = Plugin.MN.itemMN.FindItem(f.RecipeKey)?.itemSprite;
                        if (s2 != null) { fig = Art.Read(s2); Plugin.Log.LogInfo($"art: icon {f.Key} uses the {f.RecipeKey} icon"); }
                    }
                    var icon = Emblem.Make(Items.baseIcon, fig, true, "icon_" + f.Key);
                    if (icon != null) { f.Item.itemSprite = icon; ok.Add(f.Key); }
                    if (Plugin.DumpArt.Value) Art.DumpSprite("out_icon_" + f.Key, icon);
                }
                catch (Exception e) { Plugin.Log.LogWarning($"art: icon {f.Key} failed: {e.Message}"); }
            }
            Plugin.Log.LogInfo($"art: icons made {ok.Count}/{Farms.All.Length}");
        }
    }
}
