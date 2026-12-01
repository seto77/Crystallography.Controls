using System;
using System.ComponentModel; // 260717Cl 追加: 属性の冗長な完全修飾を除去するため
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Crystallography.Controls;

[ToolboxItem(true)] // 260605Cl 追加: 基底 UserControlBase の [ToolboxItem(false)] 継承を打ち消しデザイナのツールボックスに表示
public partial class SearchCrystalControl : UserControlBase
{
    #region フィールド、プロパティ、イベント

    private CrystalDatabaseControl crystalDatabaseControl;
    // (260322Ch) WFO1000 対応: WinForms アナライザが、コントロールの public プロパティにデザイナ直列化の方針 (DesignerSerializationVisibility / Browsable / DefaultValue 等) を明示するよう要求するため。〔260726Cl: 元の日本語が文字化けで失われていたので書き直した〕
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CrystalDatabaseControl CrystalDatabaseControl
    {
        get => crystalDatabaseControl;
        set
        {
            if (value != null)
            {
                crystalDatabaseControl = value;
                crystalDatabaseControl.DataBaseChanged += CrystalDatabaseControl_DataBaseChanged;
            }
        }
    }

    private void CrystalDatabaseControl_DataBaseChanged(object sender, EventArgs e)
    {
        autoSearch = true; // 261112Cl 追加
        buttonSearch_Click(sender, e);
        autoSearch = false; // 261112Cl 追加
    }

    // 261112Cl 追加: DB を足したときの自動の検索のやり直しか。そのときは完了時の束縛のつなぎ直しで CrystalChanged を出さない
    //  (出すと、ReciPro の DB 画面が主画面の結晶を検索結果の先頭で黙って置き換える)。検索ボタンを押したときは従来どおり出す。
    private bool autoSearch, autoSearchRunning;

    public delegate void ProgressChangedEventHandler(object sender, double progress, string message);
    public event ProgressChangedEventHandler ProgressChanged;

    public FormPeriodicTable formPeriodicTable;

    #endregion

    #region コンストラクタ
    public SearchCrystalControl()
    {
        InitializeComponent();
        this.Load += SearchCrystalControl_Load;
    }

    private void SearchCrystalControl_Load(object sender, EventArgs e)
    {
        formPeriodicTable = new FormPeriodicTable();
    }
    #endregion

    #region チェックボックス
    private void checkBoxSearch_CheckedChanged(object sender, EventArgs e)
    {
        buttonPeriodicTable.Visible = checkBoxSearchElements.Checked;
        if (formPeriodicTable.Visible && !checkBoxSearchElements.Checked)
            formPeriodicTable.Visible = false;

        textBoxSearchReference.Visible = checkBoxSearchReference.Checked;
        textBoxSearchName.Visible = checkBoxSearchName.Checked;
        comboBoxSearchCrystalSystem.Visible = checkBoxSearchCrystalSystem.Checked;
        groupBoxCellParameter.Visible = checkBoxSearchCellParameter.Checked;
        groupBoxDspacing.Visible = checkBoxDspacing.Checked;
        groupBoxDensity.Visible = checkBoxDensity.Checked;
    }

    private void checkBoxD1_CheckedChanged(object sender, EventArgs e) => numericBoxD1.Enabled = numericBoxD1Err.Enabled = checkBoxD1.Checked;

    private void checkBoxD2_CheckedChanged(object sender, EventArgs e) => numericBoxD2.Enabled = numericBoxD2Err.Enabled = checkBoxD2.Checked;

    private void checkBoxD3_CheckedChanged(object sender, EventArgs e) => numericBoxD3.Enabled = numericBoxD3Err.Enabled = checkBoxD3.Checked;


    bool firstTime = true;
    private void buttonPeriodicTable_Click(object sender, EventArgs e)
    {
        if (firstTime)
        {
            //var parent = this.Parent;
            //while (parent is not Form && parent != null)
            //    parent = parent.Parent;
            //if (parent == null)
            //    return;
            //var form = parent as Form;
            var form = FindForm(); // 260717Cl: 手書きの親 Form 走査を BCL の Control.FindForm() へ (同一の親走査)
            if (form == null)
                return;
            formPeriodicTable.Owner = form;

            formPeriodicTable.Location = formPeriodicTable.Owner.PointToScreen(new System.Drawing.Point(100, 100));
            firstTime = false;
        }
        formPeriodicTable.Visible = true;
        formPeriodicTable.BringToFront();
    }

    #endregion

    readonly Stopwatch sw = new();
    bool[] flags = [];
    private void buttonSearch_Click(object sender, EventArgs e)
    {
        if (CrystalDatabaseControl == null || backgroundWorkerSearch.IsBusy || CrystalDatabaseControl.Table.Count == 0)
            return;
        sw.Restart();
        autoSearchRunning = autoSearch; // 261112Cl 追加
        Enabled = false;
        flags = new bool[CrystalDatabaseControl.Table.Count];
        CrystalDatabaseControl.Suspend();//バインディングを切る

        backgroundWorkerSearch.RunWorkerAsync(
            new SearchParameters(
            name: checkBoxSearchName.Checked ? textBoxSearchName.Text : "",
            reference: checkBoxSearchReference.Checked ? textBoxSearchReference.Text : "",
            system: checkBoxSearchCrystalSystem.Checked ? comboBoxSearchCrystalSystem.SelectedIndex : -1,
            includes: formPeriodicTable.Includes,
            excludes: formPeriodicTable.Excludes,
            lengthErr: numericBoxCellLengthErr.Value / 100,
            // 261105Cl 修正: 入力欄は Å と度だが、DoWork で比べる相手 cry.CellOnlyValue_nm_radian は nm と radian なので、格子定数の検索が一切当たらなかった。
            //  d 値 (numericBoxD1.Value / 10) と同じく nm・radian に換算して渡す。長さの許容誤差は比率 (%) なので換算不要、角度の許容誤差は度→radian。
            //angleErr: numericBoxCellAngleErr.Value, // 261105Cl 変更前
            //a: numericBoxCellA.Value, b: numericBoxCellB.Value, c: numericBoxCellC.Value, // 261105Cl 変更前
            //alpha: numericBoxCellAlpha.Value, beta: numericBoxCellBeta.Value, gamma: numericBoxCellGamma.Value, // 261105Cl 変更前
            angleErr: numericBoxCellAngleErr.RadianValue, // 261105Cl
            a: numericBoxCellA.Value / 10, b: numericBoxCellB.Value / 10, c: numericBoxCellC.Value / 10, // 261105Cl
            alpha: numericBoxCellAlpha.RadianValue, beta: numericBoxCellBeta.RadianValue, gamma: numericBoxCellGamma.RadianValue, // 261105Cl
            density: checkBoxDensity.Checked ? numericBoxDensity.Value : 0,
            densityErr: numericBoxDensityErr.Value / 100,
            d1: checkBoxD1.Checked ? numericBoxD1.Value / 10 : 0,
            d2: checkBoxD2.Checked ? numericBoxD2.Value / 10 : 0,
            d3: checkBoxD3.Checked ? numericBoxD3.Value / 10 : 0,
            d1Err: numericBoxD1Err.Value / 100, d2Err: numericBoxD2Err.Value / 100, d3Err: numericBoxD3Err.Value / 100
            )
            );
    }

    public struct SearchParameters(string name, string reference, int system, byte[] includes, byte[] excludes,
        double lengthErr, double angleErr,
        double a, double b, double c, double alpha, double beta, double gamma,
        double density, double densityErr,
        double d1, double d2, double d3, double d1Err, double d2Err, double d3Err)
    {
        public string Name = name;
        public string Reference = reference;
        public int System = system;
        public byte[] Includes = includes, Excludes = excludes;
        // 261105Cl 追加: 単位は 長さ nm・角度 radian (Crystal2.CellOnlyValue_nm_radian と比べる)。LengthErr は比率、AngleErr は radian。
        public double LengthErr = lengthErr, AngleErr = angleErr;
        public double A = a, B = b, C = c, Alpha = alpha, Beta = beta, Gamma = gamma;
        public double density = density, densityErr = densityErr;
        public double D1 = d1, D2 = d2, D3 = d3, D1Err = d1Err, D2Err = d2Err, D3Err = d3Err;
    }

    private void backgroundWorkerSearch_DoWork(object sender, System.ComponentModel.DoWorkEventArgs e)
    {
        var prm = (SearchParameters)e.Argument;
        var table = CrystalDatabaseControl.Table;
        var dMin = double.MaxValue;
        if (prm.D1 != 0) dMin = Math.Min(dMin, prm.D1 * (1 - 2 * prm.D1Err));
        // 260712Cl 修正: D2 の許容誤差に D3Err を使っていたコピペミス (前後行の D1×D1Err / D3×D3Err パターンから明白)。D2Err > D3Err のとき dMin が浅くなり候補が検索漏れしていた。
        // if (prm.D2 != 0) dMin = Math.Min(dMin, prm.D2 * (1 - 2 * prm.D3Err)); // 260712Cl 変更前
        if (prm.D2 != 0) dMin = Math.Min(dMin, prm.D2 * (1 - 2 * prm.D2Err));
        if (prm.D3 != 0) dMin = Math.Min(dMin, prm.D3 * (1 - 2 * prm.D3Err));

        var ignoreScatteringFactor = checkBoxIgnoreScatteringFactor.Checked;

        bool amcsd_checked = CrystalDatabaseControl.AMCSD_Checked, cod_checked = CrystalDatabaseControl.COD_Checked;
        // 261111Cl 追加: 以下のチェックボックスは Parallel.For の中で行ごとに読んでいた。検索の前に 1 回だけ読む
        bool searchElements = checkBoxSearchElements.Checked, searchCellParameter = checkBoxSearchCellParameter.Checked, searchDspacing = checkBoxDspacing.Checked;

        long time = 0;
        int count = 0;
        Parallel.For(0, table.Count, i =>
        {
            var flag = true;

            var datatype = table.GetDataType(i);

            if ((datatype == (byte)Crystal2.DataType.AMCSD && !amcsd_checked) || (datatype == (byte)Crystal2.DataType.COD && !cod_checked))
                flag = false;

            if (flag)
            {
                var cry = table.Get(i);

                //名前
                //if (flag && prm.Name != "" && !cry.name.Contains(prm.Name, StringComparison.CurrentCultureIgnoreCase)) // 261105Cl 変更前
                // 261105Cl 変更 (監査 J21): 名前・文献が null の結晶 (Crystal.Journal は既定で null) で例外にしない。
                //  以前は Parallel.For の中の例外で検索が途中で止まり、残りの行が「当たらない」扱いのまま結果に出ていた
                if (flag && prm.Name != "" && !(cry.name ?? "").Contains(prm.Name, StringComparison.CurrentCultureIgnoreCase)) // 261105Cl
                    flag = false;

                //Reference
                //if (flag && prm.Reference != "" && !(cry.jour.Contains(prm.Reference, StringComparison.CurrentCultureIgnoreCase) || // 261105Cl 変更前
                //cry.auth.Contains(prm.Reference, StringComparison.CurrentCultureIgnoreCase) || // 261105Cl 変更前
                //cry.sect.Contains(prm.Reference, StringComparison.CurrentCultureIgnoreCase))) // 261105Cl 変更前
                if (flag && prm.Reference != "" && !((cry.jour ?? "").Contains(prm.Reference, StringComparison.CurrentCultureIgnoreCase) || // 261105Cl
                (cry.auth ?? "").Contains(prm.Reference, StringComparison.CurrentCultureIgnoreCase) || // 261105Cl
                (cry.sect ?? "").Contains(prm.Reference, StringComparison.CurrentCultureIgnoreCase))) // 261105Cl
                    flag = false;

                //結晶系
                if (flag && prm.System > 0 && prm.System != SymmetryStatic.NumArray[cry.sym][5])
                    flag = false;

                //元素
                //if (flag && checkBoxSearchElements.Checked) // 261111Cl 変更前
                if (flag && searchElements) // 261111Cl 変更
                {
                    //var elements = cry.atoms.Select(a => a.AtomNo).Distinct().ToArray(); // 261105Cl 変更前
                    // 261105Cl 変更 (監査 J23): AtomNo 255 は重水素 D (Crystal2.GetCrystal で H + 同位体に戻す約束)。周期表のボタンは H (1) なので H として比べる。
                    //  以前は重水素化した結晶が「H を含む」に当たらず、「H を除く」でも除かれなかった。atoms が null の行でも例外にしない (J21)
                    var elements = (cry.atoms ?? []).Select(a => a.AtomNo == 255 ? (byte)1 : a.AtomNo).Distinct().ToArray(); // 261105Cl
                    if (prm.Excludes.Length != 0 && elements.Any(e => prm.Excludes.Contains(e)))
                        flag = false;
                    if (flag && prm.Includes.Length != 0 && !prm.Includes.All(e => elements.Contains(e)))
                        flag = false;
                    //if (flag && cry.atoms.Count == 0) // 261105Cl 変更前
                    if (flag && elements.Length == 0) // 261105Cl
                        flag = false;
                }

                //格子定数
                //if (flag && checkBoxSearchCellParameter.Checked) // 261111Cl 変更前
                if (flag && searchCellParameter) // 261111Cl 変更
                {
                    var Values = cry.CellOnlyValue_nm_radian;
                    if (!double.IsNaN(Values.A))
                    {
                        if (prm.A != 0 && (prm.A * (1 - prm.LengthErr) > Values.A || prm.A * (1 + prm.LengthErr) < Values.A))
                            flag = false;
                        if (flag && prm.B != 0 && (prm.B * (1 - prm.LengthErr) > Values.B || prm.B * (1 + prm.LengthErr) < Values.B))
                            flag = false;
                        if (flag && prm.C != 0 && (prm.C * (1 - prm.LengthErr) > Values.C || prm.C * (1 + prm.LengthErr) < Values.C))
                            flag = false;
                        if (flag && prm.Alpha != 0 && (prm.Alpha - prm.AngleErr > Values.Alpha || prm.Alpha + prm.AngleErr < Values.Alpha))
                            flag = false;
                        if (flag && prm.Beta != 0 && (prm.Beta - prm.AngleErr > Values.Beta || prm.Beta + prm.AngleErr < Values.Beta))
                            flag = false;
                        if (flag && prm.Gamma != 0 && (prm.Gamma - prm.AngleErr > Values.Gamma || prm.Gamma + prm.AngleErr < Values.Gamma))
                            flag = false;
                    }
                }

                //密度のフィルター
                if (flag && prm.density != 0 && (prm.density * (1 - prm.densityErr) > cry.density || prm.density * (1 + prm.densityErr) < cry.density))
                    flag = false;

                //d値のフィルター
                //if (flag && checkBoxDspacing.Checked) // 261111Cl 変更前
                if (flag && searchDspacing) // 261111Cl 変更
                {
                    // var dArray = cry.d; // 261201Cl 変更前
                    var dArray = ignoreScatteringFactor ? [] : cry.GetStrongLines(); // 261201Cl 変更 (cdb4): 粉末回折線から (Cu Kα で強い 16 本)
                    if (ignoreScatteringFactor)
                    {
                        var Values = cry.CellOnlyValue_nm_radian;
                        if (!double.IsNaN(Values.A))
                            dArray = calcDlist(Values.A, Values.B, Values.C, Values.Alpha, Values.Beta, Values.Gamma, dMin);
                    }

                    if (flag && prm.D1 != 0 && !dArray.Any(d => prm.D1 * (1 - prm.D1Err) < d && prm.D1 * (1 + prm.D1Err) > d))
                        flag = false;
                    if (flag && prm.D2 != 0 && !dArray.Any(d => prm.D2 * (1 - prm.D2Err) < d && prm.D2 * (1 + prm.D2Err) > d))
                        flag = false;
                    if (flag && prm.D3 != 0 && !dArray.Any(d => prm.D3 * (1 - prm.D3Err) < d && prm.D3 * (1 + prm.D3Err) > d))
                        flag = false;
                }
            }
            flags[i] = flag;

            if (Interlocked.Increment(ref count) % 1000 == 0 && sw.ElapsedMilliseconds - time > 100)
            {
                time = sw.ElapsedMilliseconds;
                backgroundWorkerSearch.ReportProgress(count);
            }
        }
        );
    }


    // 261126Cl 変更 (codex2 の査読 k1): hkl を 32 bit の鍵に詰めるのをやめ、整数 3 個のまま運ぶ。旧の鍵は k・l の欄が 10 bit しか無く、
    //  (0,0,257) を (0,0,−767) に復号した (長い軸の結晶で「散乱因子を無視」の d 値の検索が面を落とした)。探索の順 (長さで並べる) は変えない
    //static int composeKey(in int h, in int k, in int l) => ((h > 0) || (h == 0 && k > 0) || (h == 0 && k == 0 && l > 0)) ? ((h + 255) << 20) + ((k + 255) << 10) + l + 255 : -1; // 261126Cl 変更前 (4 行)
    //static (int h, int k, int l) decomposeKey(in int key) => (((key << 2) >> 22) - 255, ((key << 12) >> 22) - 255, ((key << 22) >> 22) - 255);
    //
    //static readonly int zeroKey = (255 << 20) + (255 << 10) + 255;
    static readonly (int h, int k, int l)[] directions = [(1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];//(-1, 0, 0)は除いておく (260717Cl: collection expression 化)
    static float[] calcDlist(double a, double b, double c, double alpha, double beta, double gamma, double dMin)
    {
        double SinAlfa = Math.Sin(alpha), CosAlfa = Math.Cos(alpha), CosBeta = Math.Cos(beta), CosGamma = Math.Cos(gamma);
        Vector3DBase cAxis = new(0, 0, c);
        Vector3DBase bAxis = new(0, b * SinAlfa, b * CosAlfa);
        Vector3DBase aAxis = new(
        a * Math.Sqrt(1 - CosBeta * CosBeta - (CosGamma - CosAlfa * CosBeta) * (CosGamma - CosAlfa * CosBeta) / SinAlfa / SinAlfa),
        a * (CosGamma - CosAlfa * CosBeta) / SinAlfa,
        a * CosBeta);

        var MatrixInverse = new Matrix3D(aAxis, bAxis, cAxis).Inverse();
        double aX = MatrixInverse.E11, aY = MatrixInverse.E12, aZ = MatrixInverse.E13;
        double bX = MatrixInverse.E21, bY = MatrixInverse.E22, bZ = MatrixInverse.E23;
        double cX = MatrixInverse.E31, cY = MatrixInverse.E32, cZ = MatrixInverse.E33;

        var gMax = 1 / dMin;
        var shift = directions.Select(dir => (MatrixInverse * dir).Length).Max();
        var maxGnum = 8000;
        //var outer = new List<(int key, double len)>() { (zeroKey, 0) }; // 261126Cl 変更前 (2 行)
        //var gKeys = new HashSet<int>((int)(maxGnum * 1.5)) { zeroKey };
        var outer = new List<((int h, int k, int l) key, double len)>() { ((0, 0, 0), 0) }; // 261126Cl
        var gKeys = new HashSet<(int h, int k, int l)>((int)(maxGnum * 1.5)) { (0, 0, 0) }; // 261126Cl
        var gList = new HashSet<double>((int)(maxGnum * 1.5));
        var minG = 0.0;

        while (gList.Count < maxGnum && (minG = outer.Min(o => o.len)) < gMax)
        {
            var end = outer.FindLastIndex(o => o.len - minG < shift * 2);
            foreach (var (key1, _) in CollectionsMarshal.AsSpan(outer)[..(end + 1)])
            {
                //var (h1, k1, l1) = decomposeKey(key1); // 261126Cl 変更前
                var (h1, k1, l1) = key1; // 261126Cl
                foreach ((int h2, int k2, int l2) in directions)
                {
                    //int h = h1 + h2, k = k1 + k2, l = l1 + l2, key2 = composeKey(h, k, l); // 261126Cl 変更前 (2 行)
                    //if (key2 > 0 && gKeys.Add(key2))
                    int h = h1 + h2, k = k1 + k2, l = l1 + l2; // 261126Cl
                    var key2 = (h, k, l); // 261126Cl
                    // 正の半空間 (h > 0、または h = 0 で k > 0、または h = k = 0 で l > 0) だけを数える (旧の composeKey が −1 を返した条件の逆)
                    if (key2.CompareTo((0, 0, 0)) > 0 && gKeys.Add(key2)) // 261126Cl
                    {
                        double x = h * aX + k * bX + l * cX, y = h * aY + k * bY + l * cY, z = h * aZ + k * bZ + l * cZ;
                        var len = Math.Sqrt(x * x + y * y + z * z);
                        gList.Add(len);
                        outer.Add((key2, len));
                    }
                }
            }
            outer.RemoveRange(0, end + 1);
            outer.Sort((e1, e2) => e1.len.CompareTo(e2.len));
        }
        return [.. gList.Select(g => (float)(1 / g))];
    }


    bool skipProgressEvent = false;
    private void backgroundWorkerSearch_ProgressChanged(object sender, System.ComponentModel.ProgressChangedEventArgs e)
    {
        if (skipProgressEvent) return;
        try
        {
            skipProgressEvent = true;
            // 260712Cl 修正: ElapsedMilliseconds/1000.0 は秒値なのに単位が "msec." だった (CrystalDatabaseControl 側の "sec." とも不一致)。
            ProgressChanged?.Invoke(sender, (double)e.ProgressPercentage / CrystalDatabaseControl.Table.Count, $"Searching... {sw.ElapsedMilliseconds / 1000.0:f2} sec.");
        }
        catch { }
        finally { skipProgressEvent = false; }
    }

    private void backgroundWorkerSearch_RunWorkerCompleted(object sender, System.ComponentModel.RunWorkerCompletedEventArgs e)
    {
        // 261105Cl 追加 (監査 J21): DoWork が例外で止まったときは、途中までの flags で絞り込まない (以前は未判定の行が黙って「当たらない」扱いになり、結果の一部だけが出ていた)。
        //  絞り込みは前のまま、バインディングをつなぎ直して、失敗したことを状態欄に出す (他の進捗の文と同じく英語)
        CrystalDatabaseControl.suppressCrystalChanged = autoSearchRunning; // 261112Cl 追加: 自動の検索のやり直しでは、下の Resume() で CrystalChanged を出さない
        autoSearchRunning = false; // 261112Cl 追加
        if (e.Error != null)
        {
            CrystalDatabaseControl.Resume();
            CrystalDatabaseControl.suppressCrystalChanged = false; // 261112Cl 追加
            Enabled = true;
            ProgressChanged?.Invoke(sender, 1.0, $"Search failed: {(e.Error is AggregateException ae && ae.InnerException != null ? ae.InnerException.Message : e.Error.Message)}");
            return;
        }

        //最終処理
        var flagCount = flags.Count(f => f);

        if (flagCount == CrystalDatabaseControl.Table.Count)
            CrystalDatabaseControl.SearchFilter = "";
        else
        {
            for (int i = 0; i < CrystalDatabaseControl.Table.Count; i++)
                if (CrystalDatabaseControl.Table.GetFlag(i) != flags[i])
                    CrystalDatabaseControl.Table.SetFlag(i, flags[i]);

            CrystalDatabaseControl.SearchFilter = "Flag = true";
        }

        //if (flagCount == 0)
        //    CrystalDatabaseControl.Suspend();
        //else
        CrystalDatabaseControl.Resume();//バインディングを繋げる
        CrystalDatabaseControl.suppressCrystalChanged = false; // 261112Cl 追加

        this.Enabled = true;

        //Thread.Sleep(100); // 261111Cl 変更前: UI スレッドを 0.1 秒止めるだけだった
        ProgressChanged?.Invoke(sender, 1.0, $"Completion of search. {sw.ElapsedMilliseconds / 1000.0:f2} sec.");// 260712Cl 修正: 秒値なのに "msec." だった単位表記を修正
        // 260428Cl Application.DoEvents() を削除 (RunWorkerCompleted は UI スレッドで動作するため不要)


    }

    /// <summary>テキストボックスで改行文字が押されたときに検索を実行する</summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void textBoxSearchName_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
            buttonSearch_Click(sender, e);
    }
}

