using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace KKS_AssistVRPatcher
{
    /// <summary>
    /// KKS の公式VR（KoikatsuSunshine_VR）の H で、メニュー窓の ON/OFF に使うボタンを設定で選べるようにする。
    ///
    /// 【背景】
    ///   ゲーム本体の <c>VRHScene.VRProc</c> は <c>IsPressDownSelectHand(EViveButtonKind.Grip, i, 0)</c> でメニュー窓を開閉する。
    ///   KKS_AssistVR（niji.kks_assistvr）は Transpiler でこの Grip を Menu（Quest では B/Y）に書き換える（設定なし）。
    ///   Menu ボタンは ksPlugVR の「長押しで ksPlug のメニュー」「短押しでモード切り替え」と重なる。
    ///
    /// 【方法】
    ///   AssistVR の後（Priority.Last、HarmonyAfter）に <c>VRHScene.VRProc</c> へ Transpiler を当て、
    ///   <c>IsPressDownSelectHand</c> の呼び出しを <see cref="MenuWindowToggle"/> に差し替える（スタックの並びは同じ）。
    ///   AssistVR の DLL もゲーム本体も参照しない（型はリフレクションで取る）。
    /// </summary>
    [BepInPlugin(GUID, PluginName, Version)]
    [BepInProcess("KoikatsuSunshine_VR")]
    [BepInProcess("KoikatsuSunshine")] // 通常モードでは設定の編集（ConfigurationManager）だけ。パッチは当てない
    [BepInDependency(AssistVRGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class AssistVRPatcherPlugin : BaseUnityPlugin
    {
        public const string GUID = "kkttspj.kks.assistvrpatcher";
        public const string PluginName = "KKS AssistVR Patcher";
        public const string Version = "0.2.1";
        private const string AssistVRGuid = "niji.kks_assistvr";
        private const string KsPlugVRGuid = "ksPlugVR.Katarsys";
        private const string Tag = "[AssistVRPatcher]";

        /// <summary>メニュー窓の ON/OFF に使うボタン。0〜11 はゲームの VRViveController.EViveButtonKind と同じ値。</summary>
        public enum MenuWindowButton
        {
            自動 = -3,
            AssistVRのまま = -2,
            無効 = -1,
            Trigger = 0,
            Grip = 1,
            Menu = 2,
            Touchpad_Up = 3,
            Touchpad_Down = 4,
            Touchpad_Left = 5,
            Touchpad_Right = 6,
            Touchpad_RightUp = 7,
            Touchpad_RightDown = 8,
            Touchpad_LeftUp = 9,
            Touchpad_LeftDown = 10,
            Touchpad = 11,
        }

        internal static new ManualLogSource Logger;
        internal static ConfigEntry<MenuWindowButton> ToggleButton;
        internal static ConfigEntry<bool> LogToggle;

        /// <summary>VRViveControllerManager.IsPressDownSelectHand(kind, num, mode) を呼ぶ（VR の Assembly-CSharp を参照しないため動的に作る）。</summary>
        private static Func<object, int, int, int, bool> _isPressDownSelectHand;

        private void Awake()
        {
            Logger = base.Logger;
            ToggleButton = Config.Bind("MenuWindow", "ToggleButton", MenuWindowButton.自動,
                "H のメニュー窓（体位などを選ぶ窓）の表示 / 非表示に使うボタン。ゲーム中に変更できます（通常モードの KKS でも編集でき、VR の起動前に設定しておけます）。\n" +
                "自動 = ksPlugVR があれば 無効（ksPlugVR が自分でグリップの短押しで開き、グリップを押すと閉じるため）、無ければ Grip。\n" +
                "Grip = ゲーム本来の操作。Menu = KKS_AssistVR の操作（Quest では B/Y。ksPlugVR の長押しメニューと重なる）。\n" +
                "Touchpad = スティック（タッチパッド）の押し込み、Touchpad_方向 = その方向に倒して押し込み。\n" +
                "AssistVRのまま = このプラグインでは変えない（AssistVR が無ければゲーム本来の Grip）。無効 = 窓を開閉しない（非推奨）。\n" +
                "注意: KKS_AssistVR のグリップムーブ（既定 Grip）と同じボタンにすると、グリップムーブのたびに窓が開閉します。");
            LogToggle = Config.Bind("MenuWindow", "LogToggle", true,
                "メニュー窓の切り替えのボタンが押されたときにログを出す（動作確認用）。");
            ToggleButton.SettingChanged += (s, e) => Logger.LogInfo($"{Tag} メニュー窓の ON/OFF のボタンを {ToggleButton.Value} に変更しました。");

            // 通常モード: VR のメニュー窓は無いので、設定を作って編集できるようにするだけ（VR 中にデスクトップを操作しなくて済むように）
            if (!Paths.ProcessName.EndsWith("_VR", StringComparison.OrdinalIgnoreCase))
            {
                Logger.LogInfo($"{Tag} 通常モード（{Paths.ProcessName}）のため、設定の編集だけを行います（VR のメニュー窓の処理はありません。設定 {ToggleButton.Value}）。");
                return;
            }

            try
            {
                Apply();
            }
            catch (Exception ex)
            {
                Logger.LogError($"{Tag} 適用に失敗しました: {ex}");
            }
        }

        private static void Apply()
        {
            Type vrhScene = AccessTools.TypeByName("VRHScene");
            Type manager = AccessTools.TypeByName("VRViveControllerManager");
            MethodInfo vrProc = vrhScene != null ? AccessTools.Method(vrhScene, "VRProc", Type.EmptyTypes) : null;
            MethodInfo isPressDown = manager != null ? AccessTools.Method(manager, "IsPressDownSelectHand") : null;
            if (vrProc == null || isPressDown == null || isPressDown.GetParameters().Length != 3)
            {
                Logger.LogWarning($"{Tag} VRHScene.VRProc / VRViveControllerManager.IsPressDownSelectHand(kind, num, mode) が見つからないため、何もしません（ゲームの版違いの可能性）。");
                return;
            }
            _isPressDownSelectHand = BuildCaller(manager, isPressDown);

            var transpiler = new HarmonyMethod(AccessTools.Method(typeof(AssistVRPatcherPlugin), nameof(VRProcTranspiler)))
            {
                priority = Priority.Last,
                after = new[] { AssistVRGuid },
            };
            new Harmony(GUID).Patch(vrProc, transpiler: transpiler);
            bool assist = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(AssistVRGuid);
            LogPatchOwners(vrProc);
            if (_replaced)
                Logger.LogInfo($"{Tag} VRHScene.VRProc のメニュー窓の ON/OFF のボタンを設定で選べるようにしました（設定 {ToggleButton.Value}、KKS_AssistVR {(assist ? "あり" : "なし")}）。");
            else
                Logger.LogWarning($"{Tag} メニュー窓の呼び出しを差し替えられなかったため、設定 ToggleButton は効きません（KKS_AssistVR {(assist ? "あり" : "なし")}）。");
        }

        /// <summary>VRProc に当たっているパッチの持ち主と優先度をログに出す（AssistVR の Transpiler の後に当たっているかの確認用）。</summary>
        private static void LogPatchOwners(MethodBase target)
        {
            try
            {
                Patches info = Harmony.GetPatchInfo(target);
                if (info == null) return;
                string Fmt(IEnumerable<Patch> ps)
                {
                    var s = new List<string>();
                    foreach (Patch p in ps) s.Add($"{p.owner}(優先度 {p.priority}, {p.PatchMethod.Name})");
                    return s.Count > 0 ? string.Join("、", s.ToArray()) : "なし";
                }
                Logger.LogInfo($"{Tag} VRHScene.VRProc のパッチ: Transpiler = {Fmt(info.Transpilers)} / Prefix = {Fmt(info.Prefixes)} / Postfix = {Fmt(info.Postfixes)}");
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"{Tag} VRHScene.VRProc のパッチの一覧を取れませんでした: {ex.Message}");
            }
        }

        /// <summary>(object manager, int kind, int num, int mode) → manager.IsPressDownSelectHand((EViveButtonKind)kind, num, mode)。</summary>
        private static Func<object, int, int, int, bool> BuildCaller(Type manager, MethodInfo isPressDown)
        {
            var dm = new DynamicMethod("KKS_AssistVRPatcher_IsPressDownSelectHand", typeof(bool),
                new[] { typeof(object), typeof(int), typeof(int), typeof(int) }, typeof(AssistVRPatcherPlugin).Module, true);
            ILGenerator il = dm.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Castclass, manager);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(OpCodes.Callvirt, isPressDown);
            il.Emit(OpCodes.Ret);
            return (Func<object, int, int, int, bool>)dm.CreateDelegate(typeof(Func<object, int, int, int, bool>));
        }

        /// <summary>VRProc の IsPressDownSelectHand の呼び出し（1か所）を MenuWindowToggle に差し替える。1か所でなければ元のまま。</summary>
        /// <summary>最後に走った Transpiler で差し替えられたか（Harmony は他のパッチが当たるたびに Transpiler を走らせ直す）。</summary>
        private static bool _replaced;

        private static IEnumerable<CodeInstruction> VRProcTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            _replaced = false;
            var list = new List<CodeInstruction>(instructions);
            MethodInfo replacement = AccessTools.Method(typeof(AssistVRPatcherPlugin), nameof(MenuWindowToggle));
            // VRProc の IsPressDownSelectHand は3か所（メニュー窓 = (Grip, i, 0)、ほかに (Touchpad, k, 3)・(Trigger, k, 3)）。
            // メニュー窓のものは mode 引数が 0（呼び出しの直前が ldc.i4.0）の1か所だけ
            var hits = new List<int>();
            int all = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if ((list[i].opcode == OpCodes.Callvirt || list[i].opcode == OpCodes.Call)
                    && list[i].operand is MethodInfo m && m.Name == "IsPressDownSelectHand")
                {
                    all++;
                    if (i >= 1 && list[i - 1].opcode == OpCodes.Ldc_I4_0) hits.Add(i);
                }
            }
            if (hits.Count != 1)
            {
                Logger.LogWarning($"{Tag} VRHScene.VRProc の IsPressDownSelectHand(…, mode 0) の呼び出しが {hits.Count}か所でした（全体 {all}か所、mode 0 は1か所のはず）。ゲームの版違いの可能性があるため、変更しません。");
                return list;
            }
            CodeInstruction call = list[hits[0]];
            // ボタンの種類の定数（呼び出しの3つ前）。AssistVR があれば ldc.i4.2（Menu）、無ければ ldc.i4.1（Grip）のはず
            string before = hits[0] >= 3 ? list[hits[0] - 3].ToString() : "?";
            // 診断: AssistVR は「最初の ldc.i4.1」を ldc.i4.2 に替える。他のパッチが前に命令を足していると、別の所が替わる
            int first1 = list.FindIndex(c => c.opcode == OpCodes.Ldc_I4_1);
            int first2 = list.FindIndex(c => c.opcode == OpCodes.Ldc_I4_2);
            string diag = $"命令数 {list.Count}、メニュー窓の呼び出し {hits[0]}番目、最初の ldc.i4.1 {first1}番目、最初の ldc.i4.2 {first2}番目";
            call.opcode = OpCodes.Call; // ラベル・例外ブロックはそのまま残す
            call.operand = replacement;
            _replaced = true;
            Logger.LogInfo($"{Tag} VRHScene.VRProc の IsPressDownSelectHand（メニュー窓）を差し替えました（全体 {all}か所のうち1か所。差し替え前のボタンの定数: {before}" +
                $"。ldc.i4.2 = KKS_AssistVR の書き換えの後、ldc.i4.1 = ゲーム本来の Grip。{diag}）。");
            return list;
        }

        /// <summary>
        /// VRProc から手ごと（num = 0, 1）に毎フレーム呼ばれる。kind は VRProc に書かれていたボタン（AssistVR があれば Menu）。
        /// 設定のボタンが押された瞬間なら true（メニュー窓を開閉する）。
        /// </summary>
        public static bool MenuWindowToggle(object manager, int kind, int num, int mode)
        {
            MenuWindowButton setting = ToggleButton.Value;
            if (setting == MenuWindowButton.自動) setting = ResolveAuto();
            if (setting == MenuWindowButton.無効) return false;
            int button = setting == MenuWindowButton.AssistVRのまま ? kind : (int)setting;
            bool pressed = _isPressDownSelectHand(manager, button, num, mode);
            if (pressed && LogToggle.Value)
                Logger.LogInfo($"{Tag} メニュー窓の切り替え: 手 {num}、ボタン {(MenuWindowButton)button}（VRProc に書かれていたボタン {(MenuWindowButton)kind}）");
            return pressed;
        }

        /// <summary>「自動」の解決結果（ksPlugVR はこのプラグインより後に読み込まれるので、H で初めて呼ばれた時に決める）。</summary>
        private static MenuWindowButton? _auto;

        /// <summary>
        /// ksPlugVR があれば 無効、無ければ Grip。
        /// ksPlugVR は自分でゲームのメニュー窓を開閉する（Action モードのグリップの短押しで開き、
        /// 窓が出ている時にグリップを押すと閉じる）。ゲームの判定まで残すと二重になるだけなので止める。
        /// </summary>
        private static MenuWindowButton ResolveAuto()
        {
            if (_auto == null)
            {
                bool ksPlugVR = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(KsPlugVRGuid);
                _auto = ksPlugVR ? MenuWindowButton.無効 : MenuWindowButton.Grip;
                Logger.LogInfo($"{Tag} 設定「自動」: ksPlugVR {(ksPlugVR ? "あり → 無効（メニュー窓の開閉は ksPlugVR のグリップの操作に任せる）" : "なし → Grip（ゲーム本来の操作）")}。");
            }
            return _auto.Value;
        }
    }
}
