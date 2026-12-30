using Microsoft.Scripting.Hosting;
using System;
using System.ComponentModel; // 260717Cl 追加: 属性の冗長な完全修飾を除去するため
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace Crystallography.Controls;

public partial class FormMacro : FormBase
{
    #region フィールド、プロパティ

    // 260414Cl Task / RunSynchronously は不要だったので削除。
    // CancellationTokenSource は OnTraceback の待機解除用に保持する
    // (IronPython 自体はトークンを尊重しないので Cancel ボタンはステップ実行時のみ有効)。
    private CancellationTokenSource _cancelSource;
    public bool stepByStepMode;
    private readonly MacroBase obj; // 260414Cl 旧: dynamic obj
    private readonly ScriptEngine Engine;
    private readonly ScriptScope Scope;
    private readonly string ScopeName;

    // 260414Cl OnTraceback で生成しないようキャッシュ。
    private readonly IronPython.Runtime.Exceptions.TracebackDelegate _tracebackDelegate;

    // 260414Cl 追加 未保存編集を検知するためのダーティフラグ
    private bool _isDirty = false;
    // 260414Cl 追加 選択戻し・プログラマティック代入時の再入防止 (リポジトリ共通の命名)
    private bool skipEvent = false;
    // 260414Cl 追加 SelectedIndexChanged は変更後に発火するため、直前の選択を保持する
    private int _previousSelectedIndex = -1;
    // 260414Cl 追加 ダーティ時に "*" を付与する基準タイトル。コンストラクタで Text から取得する
    private readonly string _titleBase;

    // 260415Cl 追加 サンプルマクロ表示トグル用フィールド。表示状態は checkBoxSamples.Checked が真実の情報源。
    private MacroEntry[] _userMacroSnapshot = [];
    private int _userSelectedIndex = -1;
    // Cancel 時に checkBoxSamples.Checked を戻す際の CheckedChanged 再入防止ガード
    private bool _suppressSamplesToggleEvent = false;

    #endregion

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string[] HelpItems
    {
        set
        {
            var autoCompleteItems = new List<string>();
            var toolTipItems = new List<string>();
            for (int i = 0; i < value.Length; i++)
            {
                string[] temp = value[i].Split('#', true);

                for (int j = 0; j < temp.Length; j++)
                    temp[j] = temp[j].Trim(); // 260717Cl: Trim() は末尾空白も除去するため .TrimEnd() は冗長

                autoCompleteItems.Add(temp[0]);
                toolTipItems.Add(temp.Length == 2 ? temp[1] : "");

                dataGridView.Rows.Add(temp);
            }
            pyRichTextBox.AutoCompleteItems = [.. autoCompleteItems];
            pyRichTextBox.ToolTipItems = [.. toolTipItems];
        }
    }

    public FormMacro(ScriptEngine engine, object scopeObject)
    {
        InitializeComponent();

        Engine = engine;
        // 261220Cl 追加: sys.stdout・sys.stderr の文字コードを UTF-16LE に固定する (RunMacro の捕捉がこの符号で読む)。
        // 既定ではエンジンを作った時点の Console の符号になり、標準ハンドルの無い起動 (別プロセスの子など) では
        // 「codepage___0」という存在しない名前になって print が例外を出す。io.py (標準ライブラリ) は同梱していないので組み込みの _io を使う。初めから UTF-16LE なら何もしない。
        try
        {
            Engine.Execute("""
                import sys, _io
                if sys.stdout.encoding.lower().replace('_', '-') != 'utf-16-le':
                    sys.stdout = sys.__stdout__ = _io.TextIOWrapper(sys.stdout.detach(), 'utf-16-le', 'strict', None, True)
                if sys.stderr.encoding.lower().replace('_', '-') != 'utf-16-le':
                    sys.stderr = sys.__stderr__ = _io.TextIOWrapper(sys.stderr.detach(), 'utf-16-le', 'backslashreplace', None, True)
                """, Engine.CreateScope());
        }
        catch { /* 失敗しても従来の符号のまま続行 */ }
        // 260414Cl scopeObject を MacroBase 型へ。3 アプリすべて MacroBase 派生を渡している。
        obj = (MacroBase)scopeObject;

        Scope = Engine.CreateScope();
        ScopeName = obj.ScopeName;
        Scope.SetVariable(ScopeName, scopeObject);
        // 260414Cl 追加 math モジュールを事前 import (ユーザーマクロで math.sqrt 等をそのまま使えるように)
        try { Engine.CreateScriptSourceFromString("import math").Execute(Scope); }
        catch { /* math モジュール未搭載の環境でも起動は続行 */ }
        HelpItems = obj.Help;

        _tracebackDelegate = OnTraceback;

        // 260414Cl 追加 Designer で設定済みのタイトルを基準値として保持 (ダーティ時に "*" を付与する)
        _titleBase = Text;

        // 260414Cl 追加 PyRichTextBox へ行番号ガターとステータスバーを紐付け。
        // 行番号描画・スクロール同期・オートインデント等は PyRichTextBox 側に集約済み。
        pyRichTextBox.AttachGutter(panelGutter);
        pyRichTextBox.SelectionChanged += updateStatusPos;
        updateStatusPos(null, null);

        // 260415Cl 削除 Shown 時の自動サンプル挿入を撤去 (旧: this.Shown += loadSampleMacrosIfEmpty;)
        // 理由: 初回起動時の言語でユーザーのマクロリストに英語サンプルが永続保存され、
        // 後から日本語 UI に切り替えても英語のまま残ってしまう問題があったため。
        // 代替: Designer 配置の checkBoxSamples から常時・現行言語で参照できる。

        // 260415Cl 追加 派生クラスが SampleMacros を上書きしていなければチェックボックスは非表示
        var _samples = obj?.SampleMacros;
        if (_samples == null || _samples.Length == 0)
            checkBoxSamples.Visible = false;

        splitContainer2.SplitterDistance = splitContainer2.Width;
    }

    // 260415Cl 追加 listBoxMacro を items で置き換え、selectIdx を選択してエディタへ反映する共通処理。
    // skipEvent ガード + BeginUpdate/EndUpdate で SelectedIndexChanged / TextChanged / 再描画を抑止する。
    private void replaceListBoxAndSelect(MacroEntry[] items, int selectIdx)
    {
        skipEvent = true;
        try
        {
            listBoxMacro.BeginUpdate();
            try
            {
                listBoxMacro.Items.Clear();
                foreach (var m in items)
                    listBoxMacro.Items.Add(m);
            }
            finally { listBoxMacro.EndUpdate(); }

            int idx = selectIdx >= 0 && selectIdx < listBoxMacro.Items.Count ? selectIdx
                    : listBoxMacro.Items.Count > 0 ? 0 : -1;
            if (idx >= 0)
            {
                listBoxMacro.SelectedIndex = idx;
                var v = (MacroEntry)listBoxMacro.SelectedItem;
                textBoxMacroName.Text = v.Name;
                pyRichTextBox.Text = v.Body;
            }
            else
            {
                textBoxMacroName.Text = "";
                pyRichTextBox.Text = "";
            }
        }
        finally { skipEvent = false; }
    }

    /// <summary>260820Cl 追加: --capture (GuiCaptureHarness) 用にサンプルマクロ表示状態へ切り替える。
    /// 旧: ReciPro / IPAnalyzer / PDIndexer の各 GuiCapture が private な checkBoxSamples を reflection でトグルしていた
    /// (「Controls は触らない」方針の下でキャプチャ対象に Controls 自身のフォームが含まれていた矛盾の産物)。
    /// CheckedChanged (toggleSamplesMode) がサンプルマクロをエディタへ流し込む (fresh load なので未保存確認は出ない)。
    /// サンプル未定義 (checkBoxSamples 非表示) なら何もしない。</summary>
    internal void PrepareCaptureForGuiAudit()
    {
        if (checkBoxSamples.Visible && !checkBoxSamples.Checked)
            checkBoxSamples.Checked = true;
    }

    // 260415Cl 改修 checkBoxSamples.CheckedChanged でサンプル表示とユーザーマクロをトグル切り替え (旧: samplesToolStripMenuItem.Click)
    private void toggleSamplesMode(object sender, EventArgs e)
    {
        if (_suppressSamplesToggleEvent) return;

        if (checkBoxSamples.Checked)
        {
            // 未保存変更の確認 (260717Cl: listBox_SelectedIndexChanged と重複していた確認ダイアログを ConfirmSaveDirty へ集約)
            if (!ConfirmSaveDirty())
            {
                // Cancel / 保存失敗 → checkBoxSamples を元に戻す (CheckedChanged 再入は _suppress で無効化)
                _suppressSamplesToggleEvent = true;
                try { checkBoxSamples.Checked = false; }
                finally { _suppressSamplesToggleEvent = false; }
                return;
            }

            // 現在のユーザーマクロを退避してサンプルを読み込む
            _userMacroSnapshot = listBoxMacro.Items.Cast<MacroEntry>().ToArray();
            _userSelectedIndex = listBoxMacro.SelectedIndex;

            var samples = obj.SampleMacros;
            var sampleEntries = samples == null ? []
                : Array.ConvertAll(samples, s => new MacroEntry(s.name, s.body));
            replaceListBoxAndSelect(sampleEntries, 0);
            setDirty(false);
            pyRichTextBox.ReadOnly = textBoxMacroName.ReadOnly = true;
        }
        else
        {
            // ユーザーマクロへ復元
            replaceListBoxAndSelect(_userMacroSnapshot, _userSelectedIndex);
            setDirty(false);
            pyRichTextBox.ReadOnly = textBoxMacroName.ReadOnly = false;
            _previousSelectedIndex = listBoxMacro.SelectedIndex;
            setMenuItemOfMain();
        }
        // 260415Cl 両分岐共通の再描画 (updateListButtons が checkBoxSamples.Checked を見て編集系を一括制御)
        updateListButtons();
    }

    private void FormMacro_FormClosing(object sender, FormClosingEventArgs e)
    {
        e.Cancel = true;
        this.Visible = false;
    }

    // 260414Cl NoRichTextChange / SendMessage P/Invoke / IMF_DUALFONT 等の定数を削除。
    // 元コードはどこからも呼ばれていない死コードだった。

    private IronPython.Runtime.Exceptions.TracebackDelegate OnTraceback(IronPython.Runtime.Exceptions.TraceBackFrame frame, string result, object payload)
    {
        if (stepByStepMode)
            setDebugInfo(frame, result);

        // スクリプトは UI スレッド上で同期実行されているため、Wait + Sleep だけだと
        // UI が固まってボタンが押せない。Application.DoEvents で短いポンプを行いつつ
        // 50ms ごとにキャンセル要求をチェックする。260414Cl Cancel 要求時は
        // OperationCanceledException を握り潰さず投げ上げ、IronPython の Execute から
        // そのまま RunMacro へ伝播させることで、次の行に進む前にスクリプトを中断する。
        _waitingForStep = true; // 261230Cl 追加: 待ちの間に画面の操作で別のマクロを始めさせない (RunMacro が見る)
        try // 261230Cl 追加
        {
            while (stepByStepMode && nextStepFlag == false)
            {
                _cancelSource?.Token.ThrowIfCancellationRequested();
                Application.DoEvents();
                Thread.Sleep(50);
            }
        }
        finally { _waitingForStep = false; } // 261230Cl 追加
        nextStepFlag = false;
        return _tracebackDelegate;
    }

    private void setDebugInfo(IronPython.Runtime.Exceptions.TraceBackFrame frame, string result)
    {
        if (this.InvokeRequired)
        {
            // 260414Cl 旧: setDebugInfoCallBack delegate を経由していた。
            //this.Invoke((Action)(() => setDebugInfo(frame, result))); // 261111Cl 変更前
            this.Invoke(() => setDebugInfo(frame, result)); // 261111Cl 変更: キャスト不要の Invoke(Action) (意味は同じ)
            return;
        }
        if (!stepByStepMode)
            return;

        this.Focus();
        int i = (int)frame.f_lineno;
        dataGridViewDebug.Rows.Clear();
        if (i > 0 && result != "exception")
        {
            pyRichTextBox.HideSelection = false;
            // 260414Cl 旧: TextLines[j].Length+1 を手で総和して O(n) 計算 + Split 配列再生成。
            // GetFirstCharIndexFromLine / Lines に置き換え (highlightErrorLine と同じ作法)。
            // 261231Cl 変更: 走っているマクロを表示しているときだけ選ぶ (待ちの間に一覧で別のマクロを選ぶと、違う文の行を選び、行が足りなければ例外でマクロが止まった)
            if (pyRichTextBox.Text.ReplaceLineEndings("\n") == _runningSource)
            {
                pyRichTextBox.SelectionStart = pyRichTextBox.GetFirstCharIndexFromLine(i - 1);
                pyRichTextBox.SelectionLength = pyRichTextBox.Lines[i - 1].Length;
            }

            foreach (object o in (IronPython.Runtime.PythonDictionary)frame.f_locals)
            {
                try
                {
                    var kv = (KeyValuePair<object, object>)o;
                    var key = (string)kv.Key;
                    if (!(key.StartsWith("__") && key.EndsWith("__")) && key != ScopeName)
                    {
                        // 261230Cl 変更前
                        //var value = kv.Value.ToString();
                        //if (kv.Value is int[] v && v.Length != 0)
                        //{
                        //    value = "";
                        //    foreach (int n in v)
                        //        value += n + ", ";
                        //}
                        //var value = kv.Value is int[] { Length: > 0 } v ? string.Concat(v.Select(n => n + ", ")) : kv.Value.ToString(); // 261230Cl 変更 // 261231Cl 変更前
                        var value = kv.Value is int[] { Length: > 0 } v ? string.Concat(v.Select(n => n + ", ")) : kv.Value?.ToString() ?? "None"; // 261231Cl 変更: 値が None の変数も一覧に出す
                        dataGridViewDebug.Rows.Add([key, value]);
                    }
                }
                catch { }
            }
        }
    }

    private bool nextStepFlag = false;

    // 261230Cl 追加: マクロの実行中か / ステップ実行で次の行を待っているか。実行中に別のマクロを始めると、変数・中止ボタン・ステップ実行の設定が混ざる
    private bool _running = false, _waitingForStep = false;
    private string _runningSource; // 261231Cl 追加: 実行中のマクロの文 (改行は \n)

    /// <summary>261230Cl 追加: マクロの実行中 (ステップの待ちと、計算の途中の画面更新を含む) なら、そのことを知らせて true を返す。
    /// 利用者がボタンやメニューからマクロを始めるときに呼ぶ (IPAnalyzer の自動処理のように、マクロの中から別のマクロを呼ぶ使い方は止めない)</summary>
    public bool WarnIfRunning()
    {
        if (_running)
            MessageBox.Show(Crystallography.Localization.Loc(
                en: "Another macro is running. Wait until it finishes, or stop it.",
                ja: "別のマクロを実行中です。終わるのを待つか、中止してから実行してください。",
                de: "Ein anderes Makro wird gerade ausgeführt. Warten Sie, bis es beendet ist, oder brechen Sie es ab.",
                fr: "Une autre macro est en cours d'exécution. Attendez qu'elle se termine ou arrêtez-la.",
                es: "Se está ejecutando otra macro. Espere a que termine o deténgala.",
                pt: "Outra macro está em execução. Aguarde o término ou interrompa-a.",
                it: "È in esecuzione un'altra macro. Attendere il termine o interromperla.",
                ru: "Выполняется другой макрос. Дождитесь его завершения или остановите его.",
                zhHans: "另一个宏正在运行。请等待其结束，或先将其停止。",
                zhHant: "另一個巨集正在執行。請等候其結束，或先將其停止。",
                ko: "다른 매크로가 실행 중입니다. 끝날 때까지 기다리거나 중지한 후 실행하십시오."),
                _titleBase, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return _running;
    }

    private void buttonNextStep_Click(object sender, EventArgs e) => nextStepFlag = true;

    private void buttonStopMacro_Click(object sender, EventArgs e)
    {
        // 260414Cl 旧: task != null && task.Status == TaskStatus.Running を見ていた。
        // Task を撤去したので _cancelSource の有無だけで判定する。
        // 260414Cl Step モード限定でキャンセル可能。OnTraceback で次行実行前に
        // ThrowIfCancellationRequested が発火し、OperationCanceledException が
        // Execute から RunMacro まで伝播してスクリプトが中断される。
        _cancelSource?.Cancel();
    }

    private void buttonRunMacro_Click(object sender, EventArgs e)
    {
        if (WarnIfRunning()) return; // 261230Cl 追加: メニューから始めたマクロの実行中は、このボタンが出たまま
        stepByStepMode = false;

        buttonStepByStep.Visible = buttonRunMacro.Visible = false;
        RunMacro(pyRichTextBox.Text);
        buttonStopMacro.Visible = false;
        buttonStepByStep.Visible = buttonRunMacro.Visible = true;
    }

    private void buttonStepByStep_Click(object sender, EventArgs e)
    {
        if (WarnIfRunning()) return; // 261230Cl 追加
        stepByStepMode = true;

        // 260414Cl 追加 buttonStopMacro を Step 実行中のみ可視化
        // 260414Cl 旧: try/catch (Exception) で囲んでいたが RunMacro 内で全例外を捕捉する
        // 構造に変えたので不到達。削除。
        buttonStopMacro.Visible = buttonNextStep.Visible = true;
        buttonStepByStep.Visible = buttonRunMacro.Visible = false;
        RunMacro(pyRichTextBox.Text);
        buttonStopMacro.Visible = buttonNextStep.Visible = false;
        buttonStepByStep.Visible = buttonRunMacro.Visible = true;
    }

    public void SelectMacro(string macroName)
    {
        var match = listBoxMacro.Items.Cast<MacroEntry>().FirstOrDefault(m => m.Name == macroName);
        if (match.Name != null)
            listBoxMacro.SelectedIndex = listBoxMacro.Items.IndexOf(match);
    }

    public void RunMacroName(string macroName, bool _stepByStepMode = false)
    {
        if (_waitingForStep) { WarnIfRunning(); return; } // 261230Cl 追加: 待っているマクロのステップ実行を解除する前に断る
        stepByStepMode = _stepByStepMode;
        //var match = listBoxMacro.Items.Cast<MacroEntry>().FirstOrDefault(m => m.Name == macroName); // 261231Cl 変更前
        // 261231Cl 変更: サンプルの表示中は、一覧がサンプルに入れ替わっているので、退避してある利用者のマクロを先に探す
        var match = (checkBoxSamples.Checked ? _userMacroSnapshot : []).Concat(listBoxMacro.Items.Cast<MacroEntry>()).FirstOrDefault(m => m.Name == macroName);
        if (match.Name == null)
        {
            MessageBox.Show("The macro name is not found");
            return;
        }
        RunMacro(match.Body);
    }

    public void RunMacro() => RunMacro(pyRichTextBox.Text);
    public void RunMacro(bool _stepByStepMode)
    {
        if (_waitingForStep) { WarnIfRunning(); return; } // 261230Cl 追加
        stepByStepMode = _stepByStepMode;
        RunMacro(pyRichTextBox.Text);
    }
    // public void RunMacro(string srcCode) // 260723Cl 旧シグネチャ (結果返却対応のため変更)
    // 260723Cl 変更: 外部自動実行 (コマンドライン /o・将来のリスナー) 向けの結果返却基盤。
    //   quiet=false (既定): 従来と同一挙動 (エラーは MessageBox 表示・print 出力は捨てる)。既存呼び出し元は戻り値無視でソース互換。
    //   quiet=true: MessageBox・エディタのエラー行選択を行わず、マクロの stdout/stderr を Output に、
    //               文法/実行時エラーの整形文字列を Error に返す (成功時は Error == "")。
    // public (string Output, string Error) RunMacro(string srcCode, bool quiet = false) // 261220Cl 変更前
    /// <summary>261220Cl 変更: 省略できる引数を 3 つ足した。arguments = マクロの先頭の「# mcp-arg:」の引数に渡す値 (無いものは宣言の既定値。マクロの中では mcp_args["名前"])。
    /// outputLimit = quiet のときに受ける出力の文字数の上限 (0 なら無制限。超えた分は捨て、記憶域も使わない)。errorOutput = 渡すと、stderr を Output に混ぜずにここへ入れる</summary>
    public (string Output, string Error) RunMacro(string srcCode, bool quiet = false, IReadOnlyDictionary<string, object> arguments = null, int outputLimit = 0, StringBuilder errorOutput = null)
    {
        // 261230Cl 追加: ステップの待ちの間は、別のマクロを始めない。外からの実行 (quiet。Named Pipe など) は、待ちでなくても実行中なら断り、答えで知らせる
        if (_waitingForStep || quiet && _running)
        {
            if (!quiet) WarnIfRunning();
            return ("", "Another macro is running.");
        }
        if (quiet) stepByStepMode = false; // 261230Cl 追加: 前に「Step by step」で走らせた設定が残っていると、外からの実行が次の行の待ちで止まる

        // 261220Cl 追加: 先頭の「# mcp」の行。窓から走らせたときも、書き方の誤りを知らせ、既定値を入れた mcp_args を渡す (AI に許可する前に、ここで試せる)
        var header = MacroHeader.Parse(srcCode);
        if (header.Error != null)
        {
            if (!quiet)
                MessageBox.Show(header.Error, "Syntax error");
            return ("", header.Error);
        }
        Scope.RemoveVariable("mcp_args"); // 前に走らせたマクロの引数を、宣言の無いマクロに見せない
        if (header.Description != null)
        {
            var mcpArgs = new IronPython.Runtime.PythonDictionary();
            foreach (var a in header.Arguments)
                mcpArgs[a.Name] = arguments != null && arguments.TryGetValue(a.Name, out var v) ? v : a.Default;
            Scope.SetVariable("mcp_args", mcpArgs);
        }

        // 260414Cl 旧: Compile() を 2 回呼んでいたが ErrorListener 方式に差し替え。
        // IronPython は文法エラー時に例外を投げず黙って null を返すケースがあるため、
        // ErrorListener でエラーを収集し、行番号付きでまとめて表示する。
        var source = Engine.CreateScriptSourceFromString(srcCode);
        var errorListener = new CollectingErrorListener();
        Microsoft.Scripting.Hosting.CompiledCode compiled = null;
        try { compiled = source.Compile(errorListener); }
        catch (Microsoft.Scripting.SyntaxErrorException ex)
        {
            // ErrorListener で拾えなかったフォールバック
            errorListener.Errors.Add($"Line {ex.Line}: {ex.Message}");
        }

        if (compiled == null || errorListener.Errors.Count > 0)
        {
            var msg = errorListener.Errors.Count > 0
                ? string.Join(Environment.NewLine, errorListener.Errors)
                : "Syntax error (no details available)";
            if (!quiet) // 260723Cl 追加: quiet 時はダイアログを出さず文字列で返す
                MessageBox.Show(msg, "Syntax error");
            return ("", msg);
        }

        // 260723Cl 追加: quiet 時のみ stdout/stderr を捕捉する (通常時は従来どおり捨てる。Writer の lazy 生成も避ける)。
        // IO は Runtime 全体の共有状態なので、RedirectToConsole ではなく旧 Stream/Writer を保存し finally で復元する (codex 指摘)。
        var io = Engine.Runtime.IO;
        Stream oldOutStream = null, oldErrStream = null;
        TextWriter oldOutWriter = null, oldErrWriter = null;
        // using var captureStream = quiet ? new MemoryStream() : null; // 261220Cl 変更前
        using var captureStream = quiet ? new CaptureStream(outputLimit) : null; // 261220Cl 変更: 上限つき
        using var errorStream = quiet && errorOutput != null ? new CaptureStream(outputLimit) : null; // 261220Cl 追加
        string runtimeError = null;
        try
        {
            if (quiet) // 260723Cl 追加: 差し替えも try 内で行い、部分成功でも finally で必ず復元されるようにする
            {
                (oldOutStream, oldOutWriter, oldErrStream, oldErrWriter) = (io.OutputStream, io.OutputWriter, io.ErrorStream, io.ErrorWriter);
                // 260723Cl: IronPython (hosted) の sys.stdout は utf_16_le 固定の TextIOWrapper で、SetOutput の
                // Encoding 引数を経由せず OutputStream へ直接バイトを書く (実測)。よって UTF-16LE (BOM無し) で統一する。
                var enc = new UnicodeEncoding(false, false);
                io.SetOutput(captureStream, enc);
                // io.SetErrorOutput(captureStream, enc); // stdout/stderr は同一ストリームへ統合 (Error はコンパイル/実行失敗専用) // 261220Cl 変更前
                io.SetErrorOutput(errorStream ?? captureStream, enc); // stdout/stderr は同一ストリームへ統合 (Error はコンパイル/実行失敗専用)。261220Cl 変更: errorOutput を渡されたときだけ分ける
            }
            dataGridViewDebug.Rows.Clear();

            if (stepByStepMode)
            {
                splitContainer2.SplitterDistance = splitContainer2.Width - 220;
                // 261230Cl 追加: ボタンからでなくステップ実行で始まったとき (PDIndexer が IPAnalyzer から受けるデバッグ実行) も出す。
                //  待ちの間は「Run macro」「Step by step」を断るようにしたので、出ていないと待ちから抜けられない
                buttonStopMacro.Visible = buttonNextStep.Visible = true;
                IronPython.Hosting.Python.SetTrace(Engine, _tracebackDelegate);
            }

            _cancelSource = new CancellationTokenSource();
            // 260414Cl 旧: new Task(...).RunSynchronously() で同期実行していたが、
            // RunSynchronously は呼び出しスレッド (UI スレッド) で動くだけで Task の
            // 意味が無く、CancellationToken も IronPython 側で尊重されないので撤去。
            // compiled.Execute(Scope); // 261230Cl 変更前
            // 261230Cl 変更: 実行中の印を立てる。マクロの中から呼ばれたマクロが終わったときは、外側の実行中に戻す
            // var outer = _running; // 261231Cl 変更前 (3 行)
            // _running = true;
            // finally { _running = outer; }
            var outer = (_running, _runningSource);
            (_running, _runningSource) = (true, srcCode.ReplaceLineEndings("\n")); // 261231Cl 変更: 実行中の文も控える
            try { compiled.Execute(Scope); }
            finally { (_running, _runningSource) = outer; }
        }
        // 260414Cl Step 実行の Cancel による中断は通知不要 (ユーザー操作)
        // catch (OperationCanceledException) { } // 261220Cl 変更前
        catch (OperationCanceledException) { if (quiet) runtimeError = "The macro was cancelled."; } // 261220Cl 変更: 窓の無い実行では、途中までの出力を成功と取り違えないように伝える
        // 260414Cl ArgumentTypeException / MissingMemberException / 一般例外を統合。
        // ExceptionOperations.FormatException は Python スタイルのトレースバック
        // (行番号・呼び出しチェーン付き) を返すので "素の ex.Message" より情報量が多い。
        catch (Exception ex)
        {
            var ops = Engine.GetService<Microsoft.Scripting.Hosting.ExceptionOperations>();
            var msg = ops.FormatException(ex);
            runtimeError = msg; // 260723Cl 追加
            if (!quiet) // 260723Cl 追加: quiet 時は UI 操作 (エラー行選択・ダイアログ) を行わない
            {
                pyRichTextBox.HighlightErrorLineFromTraceback(msg); // 260414Cl 該当行を選択状態にしてから表示
                MessageBox.Show(msg, "Runtime error");
            }
        }
        finally
        {
            if (quiet && oldOutWriter != null) // 260723Cl 追加: Flush してから旧 IO を復元 (Execute 等がどこで失敗しても必ず戻す)
            {
                try
                {
                    // sys.stdout/stderr は BufferedWriter を挟むため Python 側から Flush する (改行なし print の取りこぼし防止)。
                    // 共有 Scope を汚さないよう一時 Scope で実行。
                    try { Engine.Execute("import sys\nsys.stdout.flush()\nsys.stderr.flush()", Engine.CreateScope()); } catch { }
                    try { io.OutputWriter.Flush(); } catch { }
                    try { io.ErrorWriter.Flush(); } catch { } // stdout と別バッファなので両方 Flush
                }
                finally
                {
                    // Flush が失敗しても復元は必ず両方実行する (codex 指摘)
                    try { io.SetOutput(oldOutStream, oldOutWriter); }
                    finally { io.SetErrorOutput(oldErrStream, oldErrWriter); }
                }
            }
        }
        splitContainer2.SplitterDistance = splitContainer2.Width;
        if (!_running) buttonStopMacro.Visible = buttonNextStep.Visible = false; // 261230Cl 追加: マクロの中から呼ばれたマクロの終わりでは、外側のために残す
        if (errorStream != null) errorOutput.Append(Encoding.Unicode.GetString(errorStream.ToArray())); // 261220Cl 追加
        return (quiet ? Encoding.Unicode.GetString(captureStream.ToArray()) : "", runtimeError ?? ""); // 260723Cl 追加 (UTF-16LE でデコード)
    }

    /// <summary>261220Cl 追加: マクロの出力 (UTF-16LE) を受ける。limit 文字 (0 なら無制限) を超えた分は捨てる (大量に print するマクロで記憶域を使い切らない)</summary>
    private sealed class CaptureStream(int limit) : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) => base.Write(buffer, offset, limit == 0 ? count : (int)Math.Min(count, Math.Max(0, 2L * limit - Length)));
        public override void Write(ReadOnlySpan<byte> buffer) { foreach (var b in buffer) if (limit == 0 || Length < 2L * limit) base.WriteByte(b); else break; }
        public override void WriteByte(byte value) => Write([value], 0, 1);
    }

    // 260414Cl 追加 Compile 時の文法エラーを行番号付きで収集する ErrorListener
    private sealed class CollectingErrorListener : Microsoft.Scripting.Hosting.ErrorListener
    {
        public readonly List<string> Errors = [];
        public override void ErrorReported(
            Microsoft.Scripting.Hosting.ScriptSource source,
            string message,
            Microsoft.Scripting.SourceSpan span,
            int errorCode,
            Microsoft.Scripting.Severity severity)
        {
            if (severity == Microsoft.Scripting.Severity.Warning || severity == Microsoft.Scripting.Severity.Ignore)
                return;
            var line = span.Start.Line;
            Errors.Add(line > 0 ? $"Line {line}: {message}" : message);
        }
    }

    #region マクロファイルを読み込み・書き込み
    private void FormMacro_DragDrop(object sender, DragEventArgs e)
    {
        // 260414Cl null チェックを追加 (旧: 直接キャストで NRE 可能性)。
        //if (e.Data.GetData(DataFormats.FileDrop) is string[] files // 261111Cl 変更前
        if (e.Data.TryGetData<string[]>(DataFormats.FileDrop, out var files) // 261111Cl 変更: 型付きの TryGetData
            && files.Length == 1
            && files[0].EndsWith(".mcr"))
        {
            ReadMacroFile(files[0]);
        }
    }

    private void FormMacro_DragEnter(object sender, DragEventArgs e)
        => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;

    private void loadToolStripMenuItem_Click(object sender, EventArgs e)
    {
        using var dlg = new OpenFileDialog { Filter = "*.mcr|*.mcr" };
        if (dlg.ShowDialog() == DialogResult.OK)
            ReadMacroFile(dlg.FileName);
    }

    public void ReadMacroFile(string filename)
    {
        // 260414Cl 旧: StreamReader を手で Close。File.ReadLines は遅延読み込みで
        // \r\n / \n 両方の改行を吸収するので、元の StreamReader.ReadLine と同等。
        // 260414Cl テキスト一括ロード中は TextChanged によるダーティ更新を抑止する
        checkBoxSamples.Checked = false; // 261231Cl 追加: サンプルの表示中なら利用者のマクロの一覧へ戻す (サンプルの一覧に足され、表示を戻すと消えていた)
        var (name, body, dirty) = (textBoxMacroName.Text, pyRichTextBox.Text, _isDirty); // 261231Cl 追加
        skipEvent = true;
        try
        {
            // 261231Cl 変更前: 読み込みと保存を繰り返すたびに、末尾の空行が 1 つずつ増えていた
            //pyRichTextBox.Text = "";
            //foreach (var line in File.ReadLines(filename, Encoding.UTF8))
            //    pyRichTextBox.AppendText(line + "\n");
            pyRichTextBox.Text = string.Join("\n", File.ReadLines(filename, Encoding.UTF8)); // 261231Cl 変更
            textBoxMacroName.Text = Path.GetFileNameWithoutExtension(filename);
        }
        finally { skipEvent = false; }
        setDirty(true); // 261231Cl 追加
        buttonAddMacro_Click(this, EventArgs.Empty); // 260717Cl: 無意味な new object()/new EventArgs() を慣用形へ (ハンドラは引数未使用)
        if (!_isDirty) return; // 261231Cl 追加: 一覧に加わった
        // 261231Cl 追加: 同じ名前のマクロの置き換えを断ったら、読み込む前の内容に戻す (選ばれているのは前のマクロのままなので、続けて保存すると上書きした)
        skipEvent = true;
        try { (textBoxMacroName.Text, pyRichTextBox.Text) = (name, body); }
        finally { skipEvent = false; }
        setDirty(dirty);
    }

    private void saveToolStripMenuItem_Click(object sender, EventArgs e)
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "*.mcr|*.mcr",
            FileName = textBoxMacroName.Text + ".mcr"
        };
        if (dlg.ShowDialog() != DialogResult.OK)
            return;
        // 260414Cl 旧: StreamWriter を手で Close していた。
        File.WriteAllLines(dlg.FileName, pyRichTextBox.TextLines, Encoding.UTF8);
    }
    #endregion

    private void dataGridView_CellContentDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0)
        {
            string str = (string)dataGridView.Rows[e.RowIndex].Cells[0].Value;

            int selectionStart = pyRichTextBox.SelectionStart;
            pyRichTextBox.Text = pyRichTextBox.Text.Remove(selectionStart, pyRichTextBox.SelectionLength);
            pyRichTextBox.Text = pyRichTextBox.Text.Insert(selectionStart, str);
        }
    }

    // 260414Cl 削除: saveAsMenuItemToolStripMenuItem_Click / readFromMenuItemToolStripMenuItem_Click
    // どちらも Designer から配線されていない死コード。obj.SaveToMenuItem / obj.ReadFromMenuItem も
    // どのリポジトリにも実装が無く、呼ぶと RuntimeBinderException で必ず落ちる潜在バグだった。

    // 260414Cl ステータスバー (Line/Col) 表示 — PyRichTextBox.GetLineColumn() に委譲
    private void updateStatusPos(object sender, EventArgs e)
    {
        var (line, col) = pyRichTextBox.GetLineColumn();
        statusLabelPos.Text = $"Line {line}, Col {col}";
    }

    #region ダーティ状態管理 260414Cl 追加
    // 260414Cl 追加 ダーティフラグを更新しタイトルバーに "*" を反映する
    private void setDirty(bool dirty)
    {
        if (_isDirty == dirty) return;
        _isDirty = dirty;
        this.Text = dirty ? _titleBase + "*" : _titleBase;
    }

    /// <summary>260717Cl 追加 (/simplify): 未保存変更の確認ダイアログ (Yes=旧選択へ保存 / No=破棄 / Cancel=中断)。
    /// 続行してよければ true。巻き戻し処理は呼び出し側に残す (checkBoxSamples 復元 / SelectedIndex 復元で異なるため)。
    /// 旧: 同一の 12 行ブロックが checkBoxSamples_CheckedChanged / listBox_SelectedIndexChanged に重複していた。</summary>
    /// <param name="closing">261230Cl 追加: アプリの終了・再起動の前にアプリ側から呼ぶとき true (この窓は閉じても隠れるだけなので、編集中の変更が確認なしで消えていた)。
    /// 一覧に加えていない新しいマクロ・名前を変えたマクロも確かめ (「はい」なら「Add」と同じ)、中断・保存の失敗のときはこの窓を出す</param>
    // private bool ConfirmSaveDirty() // 261230Cl 変更前
    public bool ConfirmSaveDirty(bool closing = false) // 261230Cl 変更
    {
        // if (!_isDirty || _previousSelectedIndex < 0 || _previousSelectedIndex >= listBoxMacro.Items.Count) // 261230Cl 変更前
        // 261230Cl 追加: 一覧のマクロを編集しているか。名前を書き換えていれば別のマクロなので、終了のときは名前が同じときだけ (Ctrl+S と同じ条件) その行へ上書きする。
        //  違えば下の「Add」の扱いにし、選択されているだけの別のマクロを消さない
        bool listed = _previousSelectedIndex >= 0 && _previousSelectedIndex < listBoxMacro.Items.Count
            && (!closing || ((MacroEntry)listBoxMacro.Items[_previousSelectedIndex]).Name == textBoxMacroName.Text);
        if (!_isDirty || (closing ? checkBoxSamples.Checked || !listed && string.IsNullOrWhiteSpace(pyRichTextBox.Text) : !listed)) // 261230Cl 変更: サンプルの表示中と空の本文は聞かない
            return true;
        var dr = MessageBox.Show(
            // "Save changes to the current macro?", // 261230Cl 変更前 (2 行)
            // "Unsaved changes",
            // 261230Cl 変更: アプリの終了のときにも出るので 11 言語に
            Crystallography.Localization.Loc(en: "Save changes to the current macro?", ja: "編集中のマクロの変更を保存しますか？", de: "Änderungen am aktuellen Makro speichern?",
                fr: "Enregistrer les modifications de la macro en cours ?", es: "¿Guardar los cambios de la macro actual?", pt: "Salvar as alterações da macro atual?",
                it: "Salvare le modifiche alla macro corrente?", ru: "Сохранить изменения в текущем макросе?", zhHans: "是否保存对当前宏的更改？",
                zhHant: "是否儲存對目前巨集的變更？", ko: "현재 매크로의 변경 내용을 저장하시겠습니까?"),
            Crystallography.Localization.Loc(en: "Unsaved changes", ja: "未保存の変更", de: "Nicht gespeicherte Änderungen", fr: "Modifications non enregistrées", es: "Cambios sin guardar",
                pt: "Alterações não salvas", it: "Modifiche non salvate", ru: "Несохранённые изменения", zhHans: "未保存的更改", zhHant: "未儲存的變更", ko: "저장되지 않은 변경 내용"),
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Warning);
        // return dr != DialogResult.Cancel && !(dr == DialogResult.Yes && !saveCurrentToIndex(_previousSelectedIndex)); // 261230Cl 変更前
        bool ok = dr == DialogResult.No;
        if (dr == DialogResult.Yes && listed)
            ok = saveCurrentToIndex(_previousSelectedIndex);
        else if (dr == DialogResult.Yes) // 261230Cl 追加: 一覧に無い新しいマクロ・名前を変えたマクロは「Add」と同じ (名前が空・同じ名前の置き換えを断ったときは残る)
        {
            buttonAddMacro_Click(this, EventArgs.Empty);
            ok = !_isDirty;
        }
        if (closing && ok) setDirty(false); // 261230Cl 追加: 「いいえ」の後、続く終了の処理でもう一度聞かない
        else if (closing) { Visible = true; Activate(); } // 261230Cl 追加: 名前の入力などを続けられるように
        return ok;
    }

    // 260414Cl 追加 現在のテキストボックス内容を指定インデックスへ書き戻す (Replace 相当) (261230Cl 訂正)
    private bool saveCurrentToIndex(int index)
    {
        if (index < 0 || index >= listBoxMacro.Items.Count) return false;
        if (textBoxMacroName.Text.Length == 0)
        {
            MessageBox.Show("Please input macro name", "Alert");
            return false;
        }
        // 260415Cl Items[index] への代入は ListBox 内部で SelectedIndexChanged を発火させるため、
        // skipEvent で再入ガードし、事前に dirty を解除して未保存確認ダイアログの多重表示を防ぐ。
        setDirty(false);
        skipEvent = true;
        try { listBoxMacro.Items[index] = new MacroEntry(textBoxMacroName.Text, pyRichTextBox.Text); }
        finally { skipEvent = false; }
        _previousSelectedIndex = listBoxMacro.SelectedIndex;
        setMenuItemOfMain();
        return true;
    }

    // 260414Cl 追加 pyRichTextBox / textBoxMacroName の TextChanged から呼ばれる共通ハンドラ。
    // 編集結果が選択項目と完全一致に戻ったら自動でクリーン扱いに戻す (revert-to-clean)。
    // RichTextBox.Text 全文の比較を伴うが、マクロは数十行程度なので実測で問題無し。
    private void markDirtyFromEdit(object sender, EventArgs e)
    {
        if (skipEvent) return;
        if (listBoxMacro.SelectedIndex >= 0)
        {
            var cur = (MacroEntry)listBoxMacro.SelectedItem;
            if (cur.Name == textBoxMacroName.Text && cur.Body == pyRichTextBox.Text)
            {
                setDirty(false);
                return;
            }
        }
        setDirty(true);
    }
    #endregion

    #region リストボックス操作
    private void buttonAddMacro_Click(object sender, EventArgs e)
    {
        var m = new MacroEntry(textBoxMacroName.Text, pyRichTextBox.Text);
        if (m.Name.Length == 0)
        {
            MessageBox.Show("Please input macro name", "Alert");
            return;
        }
        // 260415Cl 旧: Any + First + IndexOf の三重走査 → 単一ループで一発検索に簡素化
        var items = listBoxMacro.Items;
        int existing = -1;
        for (int i = 0; i < items.Count; i++)
            if (((MacroEntry)items[i]).Name == m.Name) { existing = i; break; }
        if (existing >= 0 && MessageBox.Show("The name already exists. Do you replace the macro?", "Alert", MessageBoxButtons.YesNo) != DialogResult.Yes)
            return;

        // 260415Cl Items[i]=x / Items.Add は SelectedIndexChanged を発火させ得るため、
        // dirty を先に解除 + skipEvent ガードで未保存確認ダイアログの多重表示を防ぐ。
        setDirty(false);
        skipEvent = true;
        try
        {
            if (existing >= 0) items[existing] = m;
            else items.Add(m);
            listBoxMacro.SelectedIndex = existing >= 0 ? existing : items.Count - 1; // 261231Cl 追加: 足した行を選ぶ (前の行を選んだままだと、続けて編集して保存したとき、前のマクロを上書きした)
        }
        finally { skipEvent = false; }
        setMenuItemOfMain();
        _previousSelectedIndex = listBoxMacro.SelectedIndex;
    }

    private void buttonChangeMacro_Click(object sender, EventArgs e)
    {
        // 260414Cl 旧: Items[...] への直接代入 + setMenuItemOfMain() をインライン展開していたが、
        // saveCurrentToIndex に集約 (名前未入力チェックも共通化)。
        // 260415Cl saveCurrentToIndex が setDirty / _previousSelectedIndex 更新を内包するため、呼び出し側での重複処理を削除。
        saveCurrentToIndex(listBoxMacro.SelectedIndex);
    }

    private void buttonDeleteMacro_Click(object sender, EventArgs e)
    {
        int n = listBoxMacro.SelectedIndex;
        if (n >= 0)
        {
            // 260414Cl 追加 削除操作で SelectedIndexChanged が走るので、事前にダーティを
            // クリアして確認ダイアログが出ないようにする (削除時は編集内容は捨てる前提)
            setDirty(false);
            _previousSelectedIndex = -1;
            listBoxMacro.Items.RemoveAt(n);
            if (n < listBoxMacro.Items.Count)
                listBoxMacro.SelectedIndex = n;
            else if (n - 1 < listBoxMacro.Items.Count)
                listBoxMacro.SelectedIndex = n - 1;
        }
    }

    private void listBox_SelectedIndexChanged(object sender, EventArgs e)
    {
        // 260414Cl 旧ロジックは未保存編集を黙って上書きしていたため、
        // Yes/No/Cancel 確認ダイアログを挟む新ロジックに差し替え。
        //buttonChange.Enabled = buttonDeleteProfile.Enabled = listBoxMacro.SelectedIndex >= 0;
        //buttonLower.Enabled = listBoxMacro.SelectedIndex >= 0 && listBoxMacro.SelectedIndex < listBoxMacro.Items.Count - 1;
        //buttonUpper.Enabled = listBoxMacro.SelectedIndex >= 1;
        //if (listBoxMacro.SelectedIndex < 0)
        //    return;
        //var value = (MacroEntry)listBoxMacro.SelectedItem;
        //if (textBoxMacroName.Text != value.Name)
        //    textBoxMacroName.Text = value.Name;
        //if (pyRichTextBox.Text != value.Body)
        //    pyRichTextBox.Text = value.Body;
        //setMenuItemOfMain();

        // 260414Cl 追加 プログラマティックな選択変更 (Cancel 時の戻し等) は素通しする
        if (skipEvent)
        {
            if (listBoxMacro.SelectedIndex >= 0)
            {
                var v = (MacroEntry)listBoxMacro.SelectedItem;
                textBoxMacroName.Text = v.Name;
                pyRichTextBox.Text = v.Body;
            }
            _previousSelectedIndex = listBoxMacro.SelectedIndex;
            updateListButtons();
            return;
        }

        // 260415Cl 追加 サンプル表示モードではダーティチェック不要・読み取り専用で表示するだけ
        if (checkBoxSamples.Checked)
        {
            if (listBoxMacro.SelectedIndex >= 0)
            {
                var v = (MacroEntry)listBoxMacro.SelectedItem;
                skipEvent = true;
                try { textBoxMacroName.Text = v.Name; pyRichTextBox.Text = v.Body; }
                finally { skipEvent = false; }
            }
            return;
        }

        // 260414Cl 追加 未保存編集がある場合は確認ダイアログ
        // Yes: 旧選択に書き戻して続行。保存失敗 (名前空) は Cancel 扱いで巻き戻し / No: 破棄して続行 / Cancel: 旧選択に戻す
        if (!ConfirmSaveDirty()) // 260717Cl: checkBoxSamples 側と重複していた確認ダイアログを ConfirmSaveDirty へ集約
        {
            skipEvent = true;
            try { listBoxMacro.SelectedIndex = _previousSelectedIndex; }
            finally { skipEvent = false; }
            return;
        }

        if (listBoxMacro.SelectedIndex >= 0)
        {
            var value = (MacroEntry)listBoxMacro.SelectedItem;
            skipEvent = true;
            try
            {
                if (textBoxMacroName.Text != value.Name)
                    textBoxMacroName.Text = value.Name;
                if (pyRichTextBox.Text != value.Body)
                    pyRichTextBox.Text = value.Body;
            }
            finally { skipEvent = false; }
        }
        setDirty(false);
        _previousSelectedIndex = listBoxMacro.SelectedIndex;
        updateListButtons();
        setMenuItemOfMain();
    }

    // 260414Cl 追加 選択状態に応じてボタンの Enabled を設定 (旧 listBox_SelectedIndexChanged から抽出)
    // 260415Cl サンプル表示モードでは一括で編集系を無効化 (旧: toggleSamplesMode 側で手動 disable)
    private void updateListButtons()
    {
        bool editable = !checkBoxSamples.Checked;
        int idx = listBoxMacro.SelectedIndex;
        buttonAdd.Enabled = editable;
        buttonChange.Enabled = buttonDeleteProfile.Enabled = editable && idx >= 0;
        buttonLower.Enabled = editable && idx >= 0 && idx < listBoxMacro.Items.Count - 1;
        buttonUpper.Enabled = editable && idx >= 1;
    }

    // 261231Cl 変更前
    //private void buttonUpper_Click(object sender, EventArgs e)
    //{
    //    int n = listBoxMacro.SelectedIndex;
    //    if (n < 1) return;
    //    var item = listBoxMacro.SelectedItem;
    //    listBoxMacro.Items.RemoveAt(n);
    //    listBoxMacro.Items.Insert(n - 1, item);
    //    listBoxMacro.SelectedIndex = n - 1;
    //    setMenuItemOfMain();
    //}
    //
    //private void buttonLower_Click(object sender, EventArgs e)
    //{
    //    int n = listBoxMacro.SelectedIndex;
    //    if (n < 0 || n >= listBoxMacro.Items.Count - 1) return;
    //    var item = listBoxMacro.SelectedItem;
    //    listBoxMacro.Items.RemoveAt(n);
    //    listBoxMacro.Items.Insert(n + 1, item);
    //    listBoxMacro.SelectedIndex = n + 1;
    //    setMenuItemOfMain();
    //}
    private void buttonUpper_Click(object sender, EventArgs e) => moveSelectedMacro(-1); // 261231Cl 変更
    private void buttonLower_Click(object sender, EventArgs e) => moveSelectedMacro(1); // 261231Cl 変更

    /// <summary>261231Cl 追加: 選択中のマクロを、一覧の中で delta だけ動かす。編集中の本文と未保存の印には触れない
    /// (以前は選択の変更の処理が走り、保存の確認で「はい」と答えると、編集中の本文が別のマクロに書き込まれていた)</summary>
    private void moveSelectedMacro(int delta)
    {
        int n = listBoxMacro.SelectedIndex, to = n + delta;
        if (n < 0 || to < 0 || to >= listBoxMacro.Items.Count) return;
        var item = listBoxMacro.SelectedItem;
        listBoxMacro.SelectedIndexChanged -= listBox_SelectedIndexChanged;
        try
        {
            listBoxMacro.Items.RemoveAt(n);
            listBoxMacro.Items.Insert(to, item);
            listBoxMacro.SelectedIndex = to;
        }
        finally { listBoxMacro.SelectedIndexChanged += listBox_SelectedIndexChanged; }
        _previousSelectedIndex = to;
        updateListButtons();
        setMenuItemOfMain();
    }

    #endregion

    #region KeyDownイベント
    private void FormMacro_KeyDown(object sender, KeyEventArgs e)
    {
        // 260414Cl 旧: e.Modifiers == Keys.Control & e.KeyCode == Keys.S (ビット AND)
        if (e.Modifiers == Keys.Control && e.KeyCode == Keys.S)
        {
            // 260414Cl 名前一致条件を維持しつつ saveCurrentToIndex に委譲 (重複削除)
            // 260415Cl saveCurrentToIndex が setDirty / _previousSelectedIndex を内包するため後処理を削除。
            if (listBoxMacro.SelectedIndex >= 0
                && textBoxMacroName.Text == ((MacroEntry)listBoxMacro.SelectedItem).Name)
                saveCurrentToIndex(listBoxMacro.SelectedIndex);
        }
        // F10 次のステップに進む
        if (e.KeyCode == Keys.F10 && buttonNextStep.Visible)
        {
            buttonNextStep_Click(sender, EventArgs.Empty); // 260717Cl: new EventArgs() → EventArgs.Empty
            // 260801Cl 追加: F10 は Windows のメニュー起動キー (WM_SYSKEYDOWN)。消費しないと DefWndProc へ流れて
            // MainMenuStrip (menuStrip1) がアクティブになり、ステップは進むが同時に File メニューへフォーカスが移っていた。
            e.SuppressKeyPress = true;
            e.Handled = true;
        }
    }
    #endregion

    // 260415Cl 簡素化 旧: List<string> + for ループ
    private void setMenuItemOfMain()
        => obj.SetMacroToMenu([.. listBoxMacro.Items.Cast<MacroEntry>().Select(m => m.Name)]);

    public void SetMacroList(KeyValuePair<string, string>[] list)
    {
        // 260414Cl 一括ロード中は SelectedIndexChanged / TextChanged による確認ダイアログを抑止
        skipEvent = true;
        try
        {
            listBoxMacro.Items.Clear();
            for (int i = 0; i < list.Length; i++)
                listBoxMacro.Items.Add(new MacroEntry(list[i].Key, list[i].Value));
        }
        finally { skipEvent = false; }
        setDirty(false);
        _previousSelectedIndex = listBoxMacro.SelectedIndex;
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public byte[] ZippedMacros
    {
        get
        {
            // 260415Cl サンプル表示中は listBoxMacro にサンプルが入っているため、退避済みユーザーマクロを参照する。
            // これを怠るとプログラム終了時にサンプルがユーザー保存領域 (レジストリ) に書き込まれてしまう。
            var entries = checkBoxSamples.Checked
                ? _userMacroSnapshot
                : listBoxMacro.Items.Cast<MacroEntry>().ToArray();

            // 261220Cl 変更: 中身を ZipMacros に移した (突き合わせた一覧も同じ形で保存するため)
            return ZipMacros(entries.Select(m => KeyValuePair.Create(m.Name, m.Body)));
        }
        set
        {
            if (value == null || value.Length == 0) return;

            // 261220Cl 変更前 (4 行): 読み取りを UnzipMacros に分けた (MCP サーバーが窓を作らずに読むため)
            // using var ms = new MemoryStream(value);
            // using var ds = new DeflateStream(ms, CompressionMode.Decompress, true);
            // var serializer = new XmlSerializer(typeof(List<string>));
            // var strList = (List<string>)serializer.Deserialize(ds);
            var macros = UnzipMacros(value); // 261220Cl 変更

            // 260414Cl 一括ロード中は SelectedIndexChanged / TextChanged による確認ダイアログを抑止
            skipEvent = true;
            try
            {
                listBoxMacro.Items.Clear();
                // for (int i = 0; i < strList.Count; i += 2) // 261220Cl 変更前 (2 行)
                //     listBoxMacro.Items.Add(new MacroEntry(strList[i], strList[i + 1]));
                foreach (var m in macros) // 261220Cl 変更
                    listBoxMacro.Items.Add(new MacroEntry(m.Key, m.Value));
            }
            finally { skipEvent = false; }
            if (listBoxMacro.Items.Count > 0)
                setMenuItemOfMain();
            setDirty(false);
            _previousSelectedIndex = listBoxMacro.SelectedIndex;
        }
    }

    /// <summary>261220Cl 追加: <see cref="ZippedMacros"/> の形 (レジストリに保存したもの) から、マクロの名前と本文を読む</summary>
    public static List<KeyValuePair<string, string>> UnzipMacros(byte[] zipped)
    {
        using var ms = new MemoryStream(zipped);
        using var ds = new DeflateStream(ms, CompressionMode.Decompress, true);
        var strList = (List<string>)new XmlSerializer(typeof(List<string>)).Deserialize(ds);
        if (strList.Count % 2 != 0) throw new InvalidDataException("The list of macros is incomplete."); // 261220Cl 追加 (codex2 a48): 名前と本文の組になっていない。最後の 1 つを黙って捨てない
        return [.. Enumerable.Range(0, strList.Count / 2).Select(i => KeyValuePair.Create(strList[2 * i], strList[2 * i + 1]))];
    }

    /// <summary>261220Cl 追加: マクロの名前と本文を <see cref="ZippedMacros"/> の形にする (<see cref="UnzipMacros"/> の逆)</summary>
    public static byte[] ZipMacros(IEnumerable<KeyValuePair<string, string>> macros)
    {
        // List<string> strList = [.. macros.SelectMany(m => new[] { m.Key, m.Value })]; // 261220Cl 変更前
        // 261220Cl 変更: XML に書けない文字 (貼り付けで入る改ページなどの制御文字、対にならないサロゲート) があると、書けても次に読めず、全部のマクロを失う。除いてから書く
        static string clean(string s) => string.Concat(System.Text.Encoding.UTF8.GetString(System.Text.Encoding.UTF8.GetBytes(s ?? "")).Where(c => System.Xml.XmlConvert.IsXmlChar(c) || char.IsSurrogate(c)));
        List<string> strList = [.. macros.SelectMany(m => new[] { clean(m.Key), clean(m.Value) })];
        // 260414Cl using で確実に Dispose。
        using var ms = new MemoryStream();
        using (var ds = new DeflateStream(ms, CompressionMode.Compress, true))
            new XmlSerializer(typeof(List<string>)).Serialize(ds, strList);
        return ms.ToArray();
    }

    // 260414Cl 旧名 "Macro" を "MacroEntry" に改名 (private struct なので外部影響なし)。
    // public な Macro 派生クラスと紛らわしかったため。
    private struct MacroEntry(string name, string body)
    {
        public string Name = name, Body = body;
        public override readonly string ToString() => Name;
    }
}
