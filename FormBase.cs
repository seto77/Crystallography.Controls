using System;
using System.Collections.Generic;      //261106Cl 追加: ApplyShowToolTips の HashSet
using System.ComponentModel; // 260717Cl 追加: 属性の冗長な完全修飾を除去するため
using System.Diagnostics;
using System.Drawing;                  //260604Cl 追加: タイトルバー右寄せのテキスト計測用
using System.Linq;                     //261105Cl 追加: ShowToolTips で Application.OpenForms を配列に写すため
using System.Runtime.CompilerServices; //261106Cl 追加: ConditionalWeakTable (ShowToolTips で止めた ToolStrip などを覚える)
using System.Runtime.InteropServices;  //260604Cl 追加: WM_GETTITLEBARINFOEX 取得用
using System.Windows.Forms;

namespace Crystallography.Controls;

[ToolboxItem(false)]
public partial class FormBase : Form
{
    //260529Cl 追加: F1 キーで該当オンラインマニュアルを開く仕組み。
    //「どのアプリのどのマニュアルを開くか」はホストアプリ固有の知識なので、Controls には持たせない。
    //ホストアプリが起動時に HelpUrlResolver を 1 回登録し、各フォームには HelpPage(ページ識別子) を設定する。

    /// <summary>
    /// F1 押下時に開くマニュアル URL を解決するデリゲート。ホストアプリが起動時に 1 回設定する。
    /// 引数の FormBase (HelpPage 等) を見て URL 文字列を返す。null や空文字を返すと何も開かない。
    /// </summary>
    public static Func<FormBase, string> HelpUrlResolver { get; set; } //260529Cl 追加

    /// <summary>
    /// このフォームに対応するマニュアルのページ識別子。HelpUrlResolver が URL を組み立てる際に使う。
    /// 値の意味 (スラッグ/番号など) はホストアプリの解決ロジックに依存する。
    /// </summary>
    //260530Cl 追加: コードからのみ設定するプロパティなのでデザイナのシリアライズ対象外にする (WFO1000 回避)。
    //         Crystallography.Controls は WFO1000 をプロジェクト単位で抑止しない方針(260322Ch)のため、CommonDialog.cs と同じく個別属性で対応する。
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string HelpPage { get; set; } = ""; //260529Cl 追加

    //260604Cl 追加: F1 でヘルプを開けるフォームのタイトル右端に出す案内文字列 (UI 言語で切替)。
    //【真因と対策 (260605Cl 調査)】キャプション(タイトルバー)文字は Windows/DWM が "255 文字までしか描画しない"
    //(256 文字バッファ=255文字+NUL。実測で Text.Length>=256 で末尾が右から欠ける。Web 傍証: RC4206 "truncated at 256" 等)。
    //通常スペースで右寄せすると幅広フォームでは詰めるスペースが多く 256 文字を超え、末尾の案内が右から消えていた。
    //→ 全角スペース(U+3000, 通常の約4倍幅)で詰めれば約1/4の文字数で同じ右寄せができ 255 文字上限に達しにくい。
    //  さらに総文字数を HelpCharLimit でクランプし、極端に広い窓 (4K 最大化等) でも案内が消えない (右寄せ位置は少し内側で妥協)。
    private const char HelpPadChar = '　';        //260605Cl 追加: 詰めに使う全角スペース
    private const string HelpCoreEn = "(F1: Help)";   //260604Cl 追加
    private const string HelpCoreJa = "(F1: ヘルプ)";  //260604Cl 追加
    private const int HelpCharLimit = 250;            //260605Cl 追加: 255文字描画上限に対する安全な総文字数クランプ
    private const int HelpFallbackPad = 6;            //260605Cl 追加: 右寄せ量を計算できない時の固定全角スペース数
    private const int HelpMinPad = 2;                 //260605Cl 追加: タイトルと案内が接触しないための最小詰め数
    private bool isUpdatingHelpSuffix = false;        //260604Cl 追加: 自分の Text 書換で再入する TextChanged を弾くフラグ
    //261111Cl 追加: ComputeRightAlignPad の計測結果のキャッシュ。Resize のたびに CreateGraphics と MeasureString を 4 回していたのを、
    //  全角スペースの幅と案内文字列の幅は (DPI, フォント, 案内文字列) ごとに全フォームで共有し、タイトル本体の幅はタイトル・DPI・フォントが変わったときだけ測る。
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int Dpi, string FontName, float FontSize, FontStyle FontStyle, string Core), (float PadW, float CoreW)> helpSuffixWidthCache = new(); //261111Cl 追加
    private (int Dpi, string FontName, float FontSize, FontStyle FontStyle, string Text) measuredTitleKey; //261111Cl 追加: 前回測ったタイトル本体
    private float measuredTitleWidth;                 //261111Cl 追加: その幅

    //260604Cl 追加: タイトルに F1 ヘルプ案内を付けるか。出したくない派生フォーム (CommonDialog 等) は override で false にする。
    protected virtual bool ShowHelpSuffix => true;

    // 261105Cl 追加 (作者の決定 A20): アプリ全体でツールチップを出すか。ReciPro の主窓「Show Tooltips」がこれを切り替える。
    //  各フォーム・部品が Designer で作った ToolTip (components に登録したもの) の Active をこの値に揃える。
    //  変えた瞬間に開いている窓 (隠れているものも含む) へ反映し、後から開く窓は OnLoad、後から作る部品は UserControlBase.OnLoad で揃える。
    //  既定は true (表示)。設定しないアプリ (PDIndexer・IPAnalyzer・CSManager) では何もしない (true の間は走査もしない)
    /// <summary>アプリ全体でツールチップを表示するか (既定 true)。変更は開いている全フォームへ即座に反映される。</summary>
    public static bool ShowToolTips
    {
        get => showToolTips;
        set
        {
            if (showToolTips == value) return;
            showToolTips = value;
            foreach (var form in Application.OpenForms.Cast<Form>().ToArray())
                ApplyShowToolTips(form);
        }
    }
    private static bool showToolTips = true; // 261105Cl 追加

    /// <summary>261106Cl 追加 (作者の決定 C9): <see cref="ShowToolTips"/> = false で表示を止めたツールバー・メニュー (ToolStrip.ShowItemToolTips)・
    /// 表 (DataGridView.ShowCellToolTips)・タブ (TabControl.ShowToolTips)。表示に戻すときは、ここにあるもの (= もともと表示していたもの) だけを true に戻す
    /// (もともと false だったもの、例えば既定で false の MenuStrip・StatusStrip を true にしない)。弱参照なので、破棄された部品は残らない</summary>
    private static readonly ConditionalWeakTable<Control, object> toolTipsTurnedOff = new();
    private static readonly object toolTipsTurnedOffMark = new(); // 261106Cl 追加: 上の表の値 (中身は使わない)

    //internal static void ApplyShowToolTips(Control root) // 261106Cl 変更前のシグネチャ
    /// <summary>261105Cl 追加: root 以下の全コントロール (フォーム・部品) が持つ ToolTip の Active を <see cref="ShowToolTips"/> に揃える。
    /// 261106Cl 変更 (作者の決定 C9): ToolTip 部品のほか、ツールバー・メニュー・ステータスバー・コンテキストメニュー (ToolStrip 系の ShowItemToolTips。
    /// メニュー項目の下のドロップダウンも)、表 (DataGridView.ShowCellToolTips)、タブ (TabControl.ShowToolTips) にも効かせる。
    /// コンテキストメニューは designer の components に登録したものと、各コントロールの ContextMenuStrip を見る。
    /// <paramref name="visited"/> は同じ部品を二度たどらないための集合 (最初の呼び出しでは省略)</summary>
    internal static void ApplyShowToolTips(Control root, HashSet<Control> visited = null)
    {
        visited ??= []; // 261106Cl 追加
        if (root == null || !visited.Add(root)) return; // 261106Cl 追加 (コンテキストメニューは複数の部品から指されることがある)
        try
        {
            //foreach (var tt in UserControlBase.enumContainerToolTips(root)) // 261106Cl 変更前
            //    tt.Active = showToolTips;
            // 261106Cl 変更: components に登録したコンテキストメニューもたどる
            foreach (var comp in UserControlBase.enumContainerComponents(root))
                if (comp is ToolTip tt)
                    tt.Active = showToolTips;
                else if (comp is ToolStrip menu)
                    ApplyShowToolTips(menu, visited);

            // 261106Cl 追加: ツールバー・メニュー・ステータスバー・ドロップダウン (項目の ToolTipText)。下のドロップダウンは HasDropDown のものだけ (DropDown を読むと作られてしまう)
            if (root is ToolStrip strip)
            {
                if (!showToolTips && strip.ShowItemToolTips) { strip.ShowItemToolTips = false; toolTipsTurnedOff.AddOrUpdate(strip, toolTipsTurnedOffMark); }
                else if (showToolTips && toolTipsTurnedOff.Remove(strip)) strip.ShowItemToolTips = true;
                foreach (ToolStripItem item in strip.Items)
                    if (item is ToolStripDropDownItem { HasDropDown: true } dropDownItem)
                        ApplyShowToolTips(dropDownItem.DropDown, visited);
            }
            // 261106Cl 追加: 表のセル・列見出しのツールチップ
            else if (root is DataGridView grid)
            {
                if (!showToolTips && grid.ShowCellToolTips) { grid.ShowCellToolTips = false; toolTipsTurnedOff.AddOrUpdate(grid, toolTipsTurnedOffMark); }
                else if (showToolTips && toolTipsTurnedOff.Remove(grid)) grid.ShowCellToolTips = true;
            }
            // 261106Cl 追加: タブの見出しのツールチップ (TabPage.ToolTipText。CrystalControl のタブなど)
            else if (root is TabControl tab)
            {
                if (!showToolTips && tab.ShowToolTips) { tab.ShowToolTips = false; toolTipsTurnedOff.AddOrUpdate(tab, toolTipsTurnedOffMark); }
                else if (showToolTips && toolTipsTurnedOff.Remove(tab)) tab.ShowToolTips = true;
            }

            if (root.ContextMenuStrip != null) ApplyShowToolTips(root.ContextMenuStrip, visited); // 261106Cl 追加: 右クリックメニュー

            foreach (Control c in root.Controls)
                //ApplyShowToolTips(c); // 261106Cl 変更前
                ApplyShowToolTips(c, visited); // 261106Cl 変更
        }
        catch { /* ツールチップの切り替えの失敗で UI を落とさない */ }
    }

    protected FormBase()
    {
        InitializeComponent();
        HelpRequested += FormBase_HelpRequested; //260529Cl 追加: F1 キー (HelpRequested) を購読

        //260604Cl 追加: F1 でヘルプが開けるフォームは、タイトル右端に案内 ("(F1: Help)" / 日本語 UI なら "(F1: ヘルプ)") を出して存在を知らせる。
        //表示時点では HelpPage / HelpUrlResolver が確定しているので Shown で初回付与し、タイトル変更や幅変更でも付け直す。
        Shown += (s, e) => AppendHelpSuffix();
        TextChanged += (s, e) => AppendHelpSuffix();
        Resize += (s, e) => AppendHelpSuffix();
    }

    //260610Cl 追加 / 260618Cl 変更: 全コントロールツリーのフォントを UiFont.Apply で一元解決する
    //(言語軸 Segoe UI↔Yu Gothic UI↔YaHei + 5段階ティア + Wine 時のみプラットフォーム代替。bold/italic 保持)。
    //★ctor で `Load += ` 登録すると、基底が派生フォームより先に subscribe され派生の Load ハンドラ「より先」に
    //走るため、派生 Load 内で動的追加されるコントロールを取りこぼす (codex 指摘 260618)。OnLoad override にして
    //base.OnLoad(e) で全 Load ハンドラを走らせた「後」に適用し、動的追加分も確実にカバーする。
    //旧: Load += (s,e) => { try { UiFont.Apply(this); } catch { } };                                   // 派生 Load より前で漏れ
    //旧々: if (WineCompat.IsWine) Load += (s,e) => { try { WineCompat.ApplyTo(this); } catch { } };      // Wine 専用 walk
    protected override void OnLoad(EventArgs e)
    {
        // 260621Cl 変更: base.OnLoad(e) (派生 Load ハンドラ) が GL 無効時 NRE 等で投げても、フォント適用と
        // コード側多言語化は確実に走らせる (finally)。例外自体は従来どおり呼び出し側へ伝播させる。
        try { base.OnLoad(e); }
        finally
        {
            //try { UiFont.Apply(this); } catch { /* フォント適用失敗で Load を止めない */ } // 261111Cl 変更前
            // 261111Cl 変更: フォントを 1 つずつ差し替えるたびにフォームの再レイアウトが走っていたので、適用の間はフォームのレイアウトを止め、最後に 1 回だけ行う
            //  (InitializeComponent と同じ SuspendLayout/ResumeLayout の形。入れ子のパネルの中のレイアウトは従来どおり)
            try
            {
                SuspendLayout();
                try { UiFont.Apply(this); }
                finally { ResumeLayout(); }
            }
            catch { /* フォント適用失敗で Load を止めない */ }
            // 260621Cl 追加 (§2.5): Localizable=false ラベルをコード側テーブルで多言語化 (動的追加分も base.OnLoad 後に確実)。
            try { CodeLocalizer.Apply(this); } catch { /* 多言語化失敗で Load を止めない */ }
            // 260731Cl 追加: ダークモード時、FlatStyle.Standard の Button は明示 BackColor を無視してテーマ描画される
            // (net10 実測: Standard/System は無視、Flat/Popup は反映)。SteelBlue 等のアクション色を維持するため Popup へ切替。
            //try { if (Application.IsDarkModeEnabled) ApplyDarkModeButtonFix(this); } catch { /* 失敗しても Load を止めない */ } //260731Cl 変更前 (DataGridView 対応で改名)
            try { if (Application.IsDarkModeEnabled) ApplyDarkModeControlFix(this); } catch { /* 失敗しても Load を止めない */ }
            if (!showToolTips) ApplyShowToolTips(this); // 261105Cl 追加 (作者の決定 A20): 「Show Tooltips」を外した後に開く窓にも効かせる
        }
    }

    /// <summary>260731Cl 追加: ダークモード対応キャンバスの既定背景色 (ライト=白 / ダーク=フォーム背景 #202020)。
    /// 「白地に描く描画面をダーク時はフォーム背景色に落とす」ポリシーの一元定義 (各所のインライン三項式を集約)。</summary>
    public static Color CanvasBackColor => Application.IsDarkModeEnabled ? SystemColors.Control : Color.White;

    //260731Cl 変更: ApplyDarkModeButtonFix → ApplyDarkModeControlFix に改名し DataGridView 対応を追加
    // ・Button: 明示背景色 (非システム色) を持つものを FlatStyle.Popup へ (Standard は BackColor 無視のため)
    // ・DataGridView: EnableHeadersVisualStyles=false へ (net10 実測: true だとヘッダがライトテーマ描画のまま残る。
    //   false なら SystemColors 再マップで #202020 になる。各グリッドのヘッダ色指定は全て SystemColors ベースなので追従する)
    // ・ComboBox (DropDownList): FlatStyle.Flat へ。実アプリでダークテーマ適用が漏れて面が白地黒字のまま残る個体が
    //   ある (FormEBSD で実害報告。分離テストでは再現せず原因未特定) ため、テーマ描画に依存しない Flat の自前描画
    //   (BackColor=Window #323232 / ForeColor=WindowText 白、SystemColors 再マップ) に切り替えて確実にダーク化する。
    private static void ApplyDarkModeControlFix(Control root)
    {
        //if (root is Button b && b.FlatStyle == FlatStyle.Standard && !b.UseVisualStyleBackColor && !b.BackColor.IsSystemColor) //260731Cl 変更前
        //    b.FlatStyle = FlatStyle.Popup;
        if (root is Button b && b.FlatStyle == FlatStyle.Standard && !b.UseVisualStyleBackColor && !b.BackColor.IsSystemColor)
        {
            b.FlatStyle = FlatStyle.Popup;
            // 260731Cl 追加: この種のボタンの ForeColor=HighlightText は「色付きボタンに白文字」の Designer イディオム
            // (SteelBlue ボタン群)。ダーク時は HighlightText が白以外へ再マップされるため、非システム色の白へ固定する。
            if (b.ForeColor == SystemColors.HighlightText)
                b.ForeColor = Color.White;
        }
        if (root is DataGridView dgv)
            dgv.EnableHeadersVisualStyles = false;
        if (root is ComboBox cmb && cmb.DropDownStyle == ComboBoxStyle.DropDownList && cmb.FlatStyle == FlatStyle.Standard) //260731Cl 追加
            cmb.FlatStyle = FlatStyle.Flat;
        foreach (Control c in root.Controls)
            ApplyDarkModeControlFix(c);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);

        // 260625Ch 追加: 派生フォームの多くは通常の×ボタンで閉じずに非表示へ戻すため FormClosing で
        // e.Cancel=true にしている。Application.Restart()/Application.Exit() 由来の終了だけはキャンセルを解除し、
        // 言語切替の再起動や Application.Exit() を使う更新/終了経路を子フォームが止めないようにする。
        //if (e.CloseReason == CloseReason.ApplicationExitCall) // 261024Cl 変更前
        //    e.Cancel = false;
        // 261024Cl 変更: Windows のシャットダウン/再起動/サインアウトの問い合わせ (WM_QUERYENDSESSION → CloseReason.WindowsShutDown) でも解除する。
        // 閉じると隠すだけのフォームは一度開くとハンドルが残り、隠れていても WM_QUERYENDSESSION に「拒否」と答えるため、
        // 「このアプリがシャットダウンを妨げています」の画面が出ていた。4 アプリの FormClosing を調べた限り、終了を意図的に止める
        // フォーム (保存確認など) は無い (261024 時点)。TaskManagerClosing は対象にしない (タスクマネージャーの WM_CLOSE で
        // 隠しフォームだけが破棄され、アプリが動き続けたまま次に開くと破棄済みフォームに触れてしまうため)。
        // WindowsShutDown は「問い合わせを処理している最中」に限る: WinForms は CloseReason を戻さないので、他アプリがシャットダウンを
        // 中止した後に来た生の WM_CLOSE まで WindowsShutDown 扱いになり、隠しフォームが破棄されてしまう (実測)
        if (e.CloseReason == CloseReason.ApplicationExitCall
            || (e.CloseReason == CloseReason.WindowsShutDown && isQueryingEndSession))
            e.Cancel = false;
    }

    //261024Cl 追加: WM_QUERYENDSESSION (シャットダウン/サインアウトの問い合わせ) を処理している間だけ true。OnFormClosing で使う
    private bool isQueryingEndSession;
    private const int WM_QUERYENDSESSION = 0x0011; //261024Cl 追加

    //261024Cl 追加: WM_QUERYENDSESSION の処理中であることを OnFormClosing へ伝える (他のメッセージはそのまま基底へ)
    protected override void WndProc(ref Message m)
    {
        if (m.Msg != WM_QUERYENDSESSION)
        {
            base.WndProc(ref m);
            return;
        }
        isQueryingEndSession = true;
        try { base.WndProc(ref m); }
        finally { isQueryingEndSession = false; }
    }

    //260604Cl 追加: タイトル(Text)の右端に現在の UI 言語の案内文字列を配置する (本文との間を全角スペースで詰めて右寄せ)。
    //HelpUrlResolver が未登録/空 URL を返すフォーム (他ホストアプリや設計時) には付けない。
    private void AppendHelpSuffix()
    {
        if (isUpdatingHelpSuffix)
            return; //自分が起こした TextChanged の再入を弾く (無限ループ回避)
        if (!ShowHelpSuffix)
            return; //この派生フォームは案内を出さない (CommonDialog 等)
        if (string.IsNullOrEmpty(HelpUrlResolver?.Invoke(this)))
            return; //F1 で開くヘルプが無ければ付けない

        var core = System.Globalization.CultureInfo.CurrentUICulture.Name == "ja" ? HelpCoreJa : HelpCoreEn;
        var baseText = StripHelpSuffix(Text); //既存の案内を一旦取り除いた素のタイトル

        int pad = ComputeRightAlignPad(baseText, core); //右寄せに必要な全角スペース数
        if (pad < 0)
            pad = HelpFallbackPad; //計測できない時 (ハンドル未生成・枠無し等) は固定数でフォールバック

        var desired = baseText + new string(HelpPadChar, pad) + core;
        if (Text == desired)
            return; //既に正しい状態 (再表示・連続更新・同幅 Resize 時のちらつき防止)

        isUpdatingHelpSuffix = true;
        try { Text = desired; }
        finally { isUpdatingHelpSuffix = false; }
    }

    //260604Cl 追加: 既存の案内 (両言語) と直前の詰め文字 (全角/半角スペース) を取り除いた素のタイトルを返す。
    //言語切替で逆言語の案内が残っていても二重化しないよう、core 一致で末尾を剥がす。
    private static string StripHelpSuffix(string text)
    {
        string core = text.EndsWith(HelpCoreEn, StringComparison.Ordinal) ? HelpCoreEn
                    : text.EndsWith(HelpCoreJa, StringComparison.Ordinal) ? HelpCoreJa : null;
        //return core == null ? text : text.Substring(0, text.Length - core.Length).TrimEnd(HelpPadChar, ' ');
        return core == null ? text : text[..^core.Length].TrimEnd(HelpPadChar, ' '); // 260717Cl: Substring → range 演算子 (同値)
    }

    //260605Cl 追加: baseText の後ろに全角スペースを何個入れれば core がキャプション右端 (ボタン手前) に来るかを算出する。
    //・位置はピクセルで右寄せ (WM_GETTITLEBARINFOEX のボタン左 + GenericTypographic の MeasureString は実描画と一致)。
    //・総文字数を HelpCharLimit でクランプし、255 文字描画上限による末尾欠けを防ぐ (超広幅では右寄せ位置が少し内側になる)。
    //計測不能 (ハンドル未生成・枠無し・最小化・キャプション無し等) なら -1 を返し、呼び出し側で固定数にフォールバックする。
    private int ComputeRightAlignPad(string baseText, string core)
    {
        try
        {
            if (!IsHandleCreated || FormBorderStyle == FormBorderStyle.None || WindowState == FormWindowState.Minimized)
                return -1;

            //タイトルバーと各ボタンの矩形 (スクリーン座標, 物理px) を取得
            //var info = new TITLEBARINFOEX { cbSize = Marshal.SizeOf<TITLEBARINFOEX>(), rgstate = new int[6], rgrect = new RECT[6] }; // 261111Cl 変更前
            var info = new TITLEBARINFOEX { cbSize = Unsafe.SizeOf<TITLEBARINFOEX>() }; // 261111Cl 変更: 配列は構造体の中 (InlineArray)。大きさは従来と同じ 140 バイト
            SendMessage(Handle, WM_GETTITLEBARINFOEX, IntPtr.Zero, ref info);

            int titleLeft = info.rcTitleBar.Left, titleRight = info.rcTitleBar.Right;
            if (titleRight <= titleLeft)
                return -1; //キャプション無し

            //可視ボタン (index 2..5 = 最小化/最大化/ヘルプ/閉じる) のうち最も左の Left を、本文を置ける右端境界にする
            int rightBoundary = titleRight;
            for (int i = 2; i <= 5; i++)
            {
                if ((info.rgstate[i] & STATE_SYSTEM_INVISIBLE) != 0) continue;
                var r = info.rgrect[i];
                if (r.Right > r.Left && r.Left < rightBoundary)
                    rightBoundary = r.Left;
            }

            float scale = DeviceDpi / 96f;
            bool toolWindow = FormBorderStyle is FormBorderStyle.FixedToolWindow or FormBorderStyle.SizableToolWindow;
            bool hasIcon = ShowIcon && ControlBox && !toolWindow;
            int margin = (int)(12 * scale);                                             //ボタンとの間に確保する余白
            int iconOffset = hasIcon ? (int)(SystemInformation.SmallIconSize.Width + 12 * scale) : (int)(6 * scale);
            int textStart = titleLeft + iconOffset;                                      //本文の左端 (アイコン分のおおよその推定)
            int availRight = rightBoundary - margin;
            if (availRight <= textStart)
                return -1; //幅が無い

            using var font = toolWindow ? SystemFonts.SmallCaptionFont : SystemFonts.CaptionFont;
            if (font == null)
                return -1;

            #region 261111Cl 変更前: 呼ばれるたびに CreateGraphics して 4 回 MeasureString していた
            ////実描画(DWM)と一致する GenericTypographic の MeasureString で計測 (計測単位はフォームの DPI = 物理px で右端境界と整合)。
            //using var g = CreateGraphics();
            //float Measure(string s) => g.MeasureString(s, font, int.MaxValue, StringFormat.GenericTypographic).Width;
            //
            //float padW = (Measure("x" + new string(HelpPadChar, 50) + "x") - Measure("xx")) / 50f; //全角スペース1個の幅
            //if (padW <= 0.1f)
            //    return -1;
            //padW *= 1.02f; //安全側: わずかに左に余らせて右のボタンに被らせない
            //
            //float baseW = Measure(baseText);
            //float coreW = Measure(core);
            #endregion
            // 261111Cl 変更: 計測は従来と同じ式。結果をキャッシュし、無いときだけ CreateGraphics して測る
            var widthKey = (DeviceDpi, font.Name, font.Size, font.Style, core);
            var titleKey = (DeviceDpi, font.Name, font.Size, font.Style, baseText);
            bool hasWidths = helpSuffixWidthCache.TryGetValue(widthKey, out var widths);
            if (!hasWidths || measuredTitleKey != titleKey)
            {
                //実描画(DWM)と一致する GenericTypographic の MeasureString で計測 (計測単位はフォームの DPI = 物理px で右端境界と整合)。
                using var g = CreateGraphics();
                float Measure(string s) => g.MeasureString(s, font, int.MaxValue, StringFormat.GenericTypographic).Width;
                if (!hasWidths)
                    helpSuffixWidthCache[widthKey] = widths = ((Measure("x" + new string(HelpPadChar, 50) + "x") - Measure("xx")) / 50f, Measure(core)); //全角スペース1個の幅, 案内文字列の幅
                if (measuredTitleKey != titleKey)
                    (measuredTitleKey, measuredTitleWidth) = (titleKey, Measure(baseText));
            }

            float padW = widths.PadW; //全角スペース1個の幅 // 261111Cl
            if (padW <= 0.1f)
                return -1;
            //padW *= 1.02f; //安全側: わずかに左に余らせて右のボタンに被らせない // 261118Cl 変更前
            // 261118Cl 変更: 1.02 では最も幅の広い窓 (多結晶回折、1540 px・詰め 100 字前後) で 1 字あたりの誤差が積み重なり、
            //   DWM が案内を「(F1:...」と省略した (2026-11-18 の撮影、en・ja とも。幅 1412 px の EBSD の窓は収まっていた)。安全側を広げる
            padW *= 1.04f;

            float baseW = measuredTitleWidth; // 261111Cl
            float coreW = widths.CoreW; // 261111Cl
            int pad = (int)((availRight - (textStart + baseW) - coreW) / padW);

            //255 文字描画上限ガード: 総文字数 (baseText + pad + core) を HelpCharLimit 以下にクランプ
            int maxByChars = Math.Max(0, HelpCharLimit - baseText.Length - core.Length);
            if (pad > maxByChars) pad = maxByChars;
            if (pad < HelpMinPad) pad = Math.Min(HelpMinPad, maxByChars);
            return pad;
        }
        catch { return -1; }
    }

    #region 260604Cl 追加: タイトルバー右寄せ用の WM_GETTITLEBARINFOEX 取得
    private const int WM_GETTITLEBARINFOEX = 0x033F;
    private const int STATE_SYSTEM_INVISIBLE = 0x00008000;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct TITLEBARINFOEX
    {
        public int cbSize;
        public RECT rcTitleBar;
        //[MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public int[] rgstate; // 261111Cl 変更前
        //[MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public RECT[] rgrect; // 261111Cl 変更前
        public Int6 rgstate; // 261111Cl 変更: 固定長 6 の配列を構造体の中に持つ (blittable にして LibraryImport で渡せるように)
        public Rect6 rgrect; // 261111Cl 変更
    }

    [InlineArray(6)] private struct Int6 { private int element0; } // 261111Cl 追加
    [InlineArray(6)] private struct Rect6 { private RECT element0; } // 261111Cl 追加

    //[DllImport("user32.dll")] // 261111Cl 変更前 (CharSet 既定 Ansi のため実体は SendMessageA)
    //private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, ref TITLEBARINFOEX lParam);
    // 261111Cl 変更: ソース生成の P/Invoke。入口名を明示 (WM_GETTITLEBARINFOEX は文字列を扱わないので A/W で結果は同じ)
    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, ref TITLEBARINFOEX lParam);
    #endregion

    /// <summary>261231Cl 追加: アプリが ShortcutRouter に入れたキー操作を実行する。一覧が空なら以前と同じ動き。
    /// フォーカスのある部品の ProcessCmdKey が先に呼ばれ、使わなかったキーだけがここへ来る</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) => ShortcutRouter.Process(this, msg, keyData) || base.ProcessCmdKey(ref msg, keyData);

    //260529Cl 追加: F1 押下時に HelpUrlResolver が返す URL を既定ブラウザで開く
    private void FormBase_HelpRequested(object sender, HelpEventArgs hlpevent)
    {
        var url = HelpUrlResolver?.Invoke(this);
        if (!string.IsNullOrEmpty(url))
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }

        if (hlpevent != null)
            hlpevent.Handled = true;
    }
}
