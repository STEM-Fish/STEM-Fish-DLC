using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace STEMFishDLC;

// ============================================================================
//  ShrapnelRed - 取弹片小游戏里的血迹改成红色（只对 SF-07）
//  ---------------------------------------------------------------------------
//  游戏机制：`Limb.hasShrapnel` 时，`PlayerCamera.WoundSpecialAction` 会开
//  `ShrapnelMinigame`（Resources.Load("Special/ShrapnelMinigame")），
//  里面是一张伤口图和若干可夹出来的弹片。
//
//  原版血是黄的（和肢体血渍、流血粒子同一套配色：约 (1, 0.79, 0)）。
//  `BloodRed` 已经处理了世界里的肢体/粒子/贴花，但**小游戏是一套独立的 UI prefab**，
//  不受影响 —— 所以取弹片时看到的那张图还是黄血。
//
//  做法：patch `ShrapnelMinigame.Start` 的 postfix，把界面里所有
//  SpriteRenderer / Image 的 tint 里"黄血那一档"换成主角的红
//  （和 BloodRed.Light 同色，取守卫人类血 (183, 0, 15)）。
//  只改颜色，不动 sprite 本身；判据很窄（R>0.85、G 0.60~0.92、B<0.25），
//  皮肤、组织、背景色都不会被误伤。
// ============================================================================

public static class ShrapnelRed
{
    public static bool Enabled = true;

    private static readonly Color Red = new Color(0.717f, 0.0f, 0.057f, 1f);

    public static void Init(Plugin plugin)
    {
        try
        {
            Enabled = plugin.Config.Bind("Cosmetic", "ShrapnelBloodRed", true,
                "取弹片小游戏里的血迹改成红色（仅 SF-07）").Value;
        }
        catch { }

        try
        {
            var m = AccessTools.Method(typeof(ShrapnelMinigame), "Start");
            if (m == null)
            {
                Plugin.Log.LogWarning("[STEMFishDLC] 找不到 ShrapnelMinigame.Start，弹片血迹染色不可用");
                return;
            }
            var post = typeof(ShrapnelRed).GetMethod("Start_Postfix", BindingFlags.NonPublic | BindingFlags.Static);
            new Harmony("com.stemfish.dlc.shrapnelred").Patch(m, postfix: new HarmonyMethod(post));
            var info = Harmony.GetPatchInfo(m);
            Plugin.Log.LogInfo($"[STEMFishDLC] 弹片血迹染色 hook 完成 | postfix={info?.Postfixes?.Count ?? -1}");
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[STEMFishDLC] 弹片血迹 hook 失败: {e.Message}");
        }
    }

    private static void Start_Postfix(ShrapnelMinigame __instance)
    {
        if (!Enabled || __instance == null) return;
        try
        {
            if (CharacterSelect.Current != CharacterSelect.Sf07) return;
            if (CharacterSelect.IsTutorial()) return;

            // ★ ShrapnelMinigame 不是 MonoBehaviour（它继承的 Minigame 是普通类），
            //   所以没有 transform —— 根对象要从 Minigame.game 属性拿。
            var go = Minigame.game;   // 静态属性：当前小游戏的根对象
            if (go == null) return;
            int n = Tint(go.transform);
            if (n > 0) Plugin.Log.LogInfo($"[STEMFishDLC] 弹片小游戏：{n} 处血迹已改红");
        }
        catch { }
    }

    private static int Tint(Transform root)
    {
        int n = 0;

        SpriteRenderer[] srs = null;
        try { srs = root.GetComponentsInChildren<SpriteRenderer>(true); } catch { }
        if (srs != null)
            for (int i = 0; i < srs.Length; i++)
                if (Apply(srs[i])) n++;

        Image[] imgs = null;
        try { imgs = root.GetComponentsInChildren<Image>(true); } catch { }
        if (imgs != null)
            for (int i = 0; i < imgs.Length; i++)
                if (ApplyImage(imgs[i])) n++;

        return n;
    }

    private static bool Apply(SpriteRenderer sr)
    {
        if (sr == null) return false;
        if (!IsYellowBlood(sr.color)) return false;
        sr.color = new Color(Red.r, Red.g, Red.b, sr.color.a);
        return true;
    }

    private static bool ApplyImage(Image img)
    {
        if (img == null) return false;
        if (!IsYellowBlood(img.color)) return false;
        img.color = new Color(Red.r, Red.g, Red.b, img.color.a);
        return true;
    }

    /// <summary>原版黄血 (1, 0.79, 0) 那一档：红高、绿中高、蓝极低</summary>
    private static bool IsYellowBlood(Color c)
    {
        return c.r > 0.85f && c.g > 0.60f && c.g < 0.92f && c.b < 0.25f && c.a > 0.2f;
    }
}
