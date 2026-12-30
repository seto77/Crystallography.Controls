using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Crystallography.Controls;

[ToolboxItem(true)] // 260605Cl 追加: 基底 UserControlBase の [ToolboxItem(false)] 継承を打ち消しデザイナのツールボックスに表示
public partial class AtomCoordinateTable : UserControlBase
{
    private readonly ReaderWriterLockSlim rwLock = new();
    private bool skipEvent { get; set; } = false;

    //public AtomCoordinateTable() => InitializeComponent(); // 260704Cl 変更前
    public AtomCoordinateTable() // 260704Cl VS デザイナ保存時に Designer.cs の resx 間接参照 (GetString) が英語直書きへ巻き戻るため、翻訳ツールチップはコード側で適用する
    {
        InitializeComponent();
        // 260731Cl 追加: ダークモード時、ヒストグラム描画面の背景をキャンバス背景 (ダーク時 #202020) に合わせる (Designer は White 固定)
        if (Application.IsDarkModeEnabled)
            pictureBox.BackColor = FormBase.CanvasBackColor;
        var resources = new ComponentResourceManager(typeof(AtomCoordinateTable));
        foreach (var target in new Control[] { comboBox, dataGridView, label1, numericUpDownMaxLength, numericUpDownWidth })
            if (resources.GetString($"{target.Name}.ToolTip") is { Length: > 0 } tip) // 言語 resx に翻訳がある場合のみ上書き (EN は Designer.cs の直書き文言)
                toolTip.SetToolTip(target, tip);
    }

    private Crystal crystal;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Crystal Crystal
    {
        get => crystal;
        set
        {
            crystal = value;
            lastAtoms = null; // 260704Cl 追加: 結晶切替時にキャッシュ失効 (原子ゼロ結晶で early return しても stale な再描画をしない)
            //if (crystal?.Atoms == null || crystal.Atoms.Length == 0) return; // 261230Cl 変更前: 前の結晶の選択欄・表・グラフが残っていた
            skipEvent = true;
            comboBox.Items.Clear();
            if (crystal?.Atoms == null || crystal.Atoms.Length == 0) // 261230Cl 変更: 原子の無い結晶では、選択欄・表・グラフを空にして戻る
            {
                skipEvent = false;
                atom = null;
                dataSet.Tables[0].Clear();
                pictureBox.Image = null;
                return;
            }
            foreach (var a in crystal.Atoms)
                comboBox.Items.Add(a.Label);
            skipEvent = false;
            comboBox.SelectedIndex = 0;
        }
    }

    private Atoms atom;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Atoms Atom
    {
        get => atom;
        set
        {
            atom = value;
            if (atom == null) return;
            // 261230Cl 変更前 (6 行)
            //for (int i = 0; i < crystal.Atoms.Length; i++)
            //    if (crystal.Atoms[i] == atom)
            //    {
            //        comboBox.SelectedIndex = i;
            //        break;
            //    }
            if (Array.FindIndex(crystal.Atoms, a => a == atom) is >= 0 and var i) // 261230Cl 変更 (同じオブジェクトを探す。Array.IndexOf は値が等しい別の原子にも当たる)
                comboBox.SelectedIndex = i;
        }
    }

    private bool HasAtomsAndValidIndex =>
        //crystal?.Atoms != null && crystal.Atoms.Length > 0 && comboBox.SelectedIndex < crystal.Atoms.Length; // 261230Cl 変更前
        crystal?.Atoms != null && comboBox.SelectedIndex >= 0 && comboBox.SelectedIndex < crystal.Atoms.Length; // 261230Cl 変更: 何も選んでいないとき (-1) も無効にする (原子 0 個もここで外れる)

    private void comboBox_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (skipEvent) return;
        if (!HasAtomsAndValidIndex) return;
        atom = Crystal.Atoms[comboBox.SelectedIndex];
        RefreshTable();
    }

    private List<(string Label, double Distance)> lastAtoms; // 260704Cl 追加: 探索結果キャッシュ (バー幅変更・リサイズ時の全並列再探索を回避)

    private void RefreshTable()
    {
        if (!HasAtomsAndValidIndex) return;
        //var atoms = Search(Crystal, Atom, (double)numericUpDownMaxLength.Value); // 260704Cl 旧: NumericUpDown (decimal) 時代のキャスト
        var atoms = Search(Crystal, Atom, numericUpDownMaxLength.Value); // 260704Cl NumericBox.Value は double のためキャスト不要
        lastAtoms = atoms; // 260704Cl 追加
        dataSet.Tables[0].Clear();
        dataSet.Tables[0].BeginLoadData(); // 261231Cl 追加: 行ごとの通知を止める (最大距離が長いと行が多い)
        foreach (var (label, distance) in atoms)
            dataSet.Tables[0].Rows.Add([label, distance]);
        dataSet.Tables[0].EndLoadData(); // 261231Cl 追加
        DrawGraph(atoms);
    }

    // 260704Cl 追加: 探索結果を変えない操作 (バー幅変更・リサイズ) 用。キャッシュ未生成時のみ全更新へフォールバック
    private void RedrawGraph()
    {
        if (lastAtoms != null) DrawGraph(lastAtoms);
        else RefreshTable();
    }

    public List<(string Label, double Distance)> Search(Crystal crystal, Atoms targetAtom, double maxLengthAngstrom)
    {
        var mat = 10 * crystal.MatrixReal;
        Vector3DBase pos = mat * targetAtom.Atom[0];
        var max2 = maxLengthAngstrom * maxLengthAngstrom;
        var atoms = new List<(string Label, double Distance)>();
        // 隣接単位格子の原子位置を全探索しリストへ蓄積
        // 261231Cl 変更前: ±7 胞で打ち切っていたので、格子定数の約 7 倍より遠い原子が、知らせずに抜けた
        //for (int max = 0; max < 8; max++)
        //{
        //    bool flag = false;
        //    Parallel.For(-max, max + 1, xShift =>
        //    {
        //        for (int yShift = -max; yShift <= max; yShift++)
        //            for (int zShift = -max; zShift <= max; zShift++)
        //            {
        //                if (Math.Abs(xShift) != max && Math.Abs(yShift) != max && Math.Abs(zShift) != max)
        //                    continue;
        //                (原子ごとの判定は下と同じ。見つかれば flag = true)
        //            }
        //    });
        //    if (!flag && max > 2) break;
        //}
        // 261231Cl 変更: 探す胞の範囲を、最大距離 ÷ 格子面の間隔 (= 最大距離 × 逆格子ベクトルの長さ) から軸ごとに決める。+1 は胞の中の座標の差 (1 未満) の分
        if (crystal.A_Star == null) crystal.SetAxis();
        var (xMax, yMax, zMax) = (range(crystal.A_Star), range(crystal.B_Star), range(crystal.C_Star));
        int range(Vector3DBase star) => (int)(maxLengthAngstrom / 10 * star.Length) + 1;
        Parallel.For(-xMax, xMax + 1, xShift =>
        {
            for (int yShift = -yMax; yShift <= yMax; yShift++)
                for (int zShift = -zMax; zShift <= zMax; zShift++)
                    foreach (var atm in crystal.Atoms)
                        foreach (var v in atm.Atom)
                        {
                            var tempPos = mat * (v + new Vector3DBase(xShift, yShift, zShift));
                            if (max2 > (tempPos - pos).Length2)
                            {
                                rwLock.EnterWriteLock();
                                try { atoms.Add((atm.Label, (tempPos - pos).Length)); }
                                finally { rwLock.ExitWriteLock(); }
                            }
                        }
        });
        atoms.Sort((a1, a2) => a1.Distance.CompareTo(a2.Distance));
        return atoms;
    }

    private Bitmap bmp;
    private Graphics g;
    private Point OriginPos = new(30, 30);
    private double UpperX, LowerX, UpperY, LowerY;
    private readonly Profile profile = new();
    private double BottomMargin = 0;

    private void DrawGraph(List<(string Label, double Distance)> atoms)
    {
        //if (pictureBox.Width <= 0 || pictureBox.Height <= 0 || atoms.Count == 0) return; // 261230Cl 変更前
        if (pictureBox.Width <= 0 || pictureBox.Height <= 0) return; // 261230Cl 変更
        // 前回の bmp/g を破棄してリーク防止 (pictureBox.Image にも握られているため Image を先に外す)
        pictureBox.Image = null;
        if (atoms.Count == 0) return; // 261230Cl 追加: 1 件も無いとき (最大距離 0 など) は、前のグラフを消して終わる
        if (bmp == null || bmp.Width != pictureBox.Width || bmp.Height != pictureBox.Height) // 260704Cl 追加: 同サイズなら Bitmap/Graphics を再利用 (バー幅連打・リサイズ時の LOH churn 回避)
        {
            //bmp?.Dispose(); g?.Dispose(); // (260611Ch) 旧: Graphics より先に Bitmap を破棄していた
            g?.Dispose(); // (260611Ch)
            bmp?.Dispose(); // (260611Ch)
            bmp = new Bitmap(pictureBox.Width, pictureBox.Height);
            g = Graphics.FromImage(bmp);
        }
        //g.Clear(Color.White); //260731Cl 変更前
        g.Clear(FormBase.CanvasBackColor); //260731Cl 変更: ダークモード追随 (ダーク時 #202020 の一元定義)
        g.SmoothingMode = SmoothingMode.AntiAlias;
        DoubleBuffered = true;

        //double width = (double)numericUpDownWidth.Value; // 260704Cl 旧: NumericUpDown (decimal) 時代のキャスト
        double width = numericUpDownWidth.Value; // 260704Cl NumericBox.Value は double のためキャスト不要
        LowerX = 0;
        UpperX = atoms[^1].Distance + width * 2;
        LowerY = 0;

        // 各原子の存在範囲 [d-w, d+w] を始点(true)/終点(false) として並べる
        var controlPoints = new List<ControlPoint>(atoms.Count * 2);
        foreach (var a in atoms)
        {
            controlPoints.Add(new(a.Distance - width, true));
            controlPoints.Add(new(a.Distance + width, false));
        }
        controlPoints.Sort();

        double height = 0;
        UpperY = 2;
        profile.Clear();
        profile.Pt.Add(new PointD(-width * 2, 0));
        foreach (var cp in controlPoints)
        {
            profile.Pt.Add(new PointD(cp.X, height));
            height += cp.Flag ? 1 : -1;
            profile.Pt.Add(new PointD(cp.X, height));
            if (UpperY < height) UpperY = height;
        }
        profile.Pt.Add(new PointD(UpperX, 0));
        UpperY += 2;

        DrawHistogram();
        DrawGraduation();
        DrawLabel(atoms);

        pictureBox.Image = bmp;
    }

    private class ControlPoint(double x, bool flag) : IComparable
    {
        public double X = x;
        public bool Flag = flag;
        public int CompareTo(object obj) => X.CompareTo(((ControlPoint)obj).X);
    }

    private void DrawHistogram()
    {
        var zero = ConvToPicBoxCoord(0, 0).Y;
        for (int i = 0; i < profile.Pt.Count - 1; i++)
        {
            var p1 = ConvToPicBoxCoord(profile.Pt[i]);
            var p2 = ConvToPicBoxCoord(profile.Pt[i + 1]);
            if (Math.Abs(p1.X - p2.X) > 0.2)
                g.FillRectangle(Brushes.LawnGreen, new RectangleF(p1.X, p1.Y, p2.X - p1.X, zero - p1.Y));
        }
    }

    private void DrawLabel(List<(string Label, double Distance)> atoms)
    {
        var prevPt = new PointF(-10, -10);
        int times = 1;
        const int shiftY = 15;
        using var font = new Font(WineCompat.Resolve("Tahoma"), 9); //260610Cl Wine時フォント切替
        for (int i = 0; i < atoms.Count; i++)
        {
            // 同じラベルかつほぼ同じ距離の原子は (n) でまとめる
            while (i < atoms.Count - 1 && Math.Abs(atoms[i].Distance - atoms[i + 1].Distance) < 1e-11 && atoms[i].Label == atoms[i + 1].Label)
            {
                times++;
                i++;
            }
            PointF pt = ConvToPicBoxCoord(atoms[i].Distance, 0);

            // 字がかぶらないように Y を調整
            pt.Y = pt.X - prevPt.X < 40 && prevPt.Y - shiftY > 0 ? prevPt.Y - shiftY : pt.Y - shiftY * 2;
            prevPt = pt;

            var label = atoms[i].Label.TrimEnd(' ');
            var text = times == 1 ? label : $"{label}({times})";
            g.DrawString(text, font, Brushes.Red, pt);
            times = 1;
        }
    }

    private static float ChooseGradiation(double range, ReadOnlySpan<double> thresholds)
    {
        int log = (int)Math.Log10(range);
        double d = range / Math.Pow(10, log);
        double basePow = Math.Pow(10, log - 1);
        if (d < thresholds[0]) return (float)(basePow);
        if (d < thresholds[1]) return (float)(2 * basePow);
        if (d < thresholds[2]) return (float)(5 * basePow);
        return (float)(10 * basePow);
    }

    private void DrawGraduation()
    {
        //260731Cl 変更: ダークモード対応。軸外マスクの White→背景色、軸線/目盛り文字の Black→ControlText (ダーク時 白)、
        //グリッド線の LightGray→ダーク時は暗色版 (GraphControl.DivisionLineColor と同系の #505050)。
        //g.FillRectangle(Brushes.White, 0, 0, OriginPos.X, pictureBox.Height); //260731Cl 変更前
        //g.FillRectangle(Brushes.White, 0, pictureBox.Height - OriginPos.Y, pictureBox.Width, pictureBox.Height); //260731Cl 変更前
        using var bgBrush = new SolidBrush(FormBase.CanvasBackColor);
        g.FillRectangle(bgBrush, 0, 0, OriginPos.X, pictureBox.Height);
        g.FillRectangle(bgBrush, 0, pictureBox.Height - OriginPos.Y, pictureBox.Width, pictureBox.Height);
        using var gridPenDark = new Pen(Color.FromArgb(80, 80, 80)); //260731Cl 追加
        var gridPen = Application.IsDarkModeEnabled ? gridPenDark : Pens.LightGray; //260731Cl 追加

        // 距離方向 (横軸) の目盛り (261230Cl 訂正)
        float angleGrad = ChooseGradiation(UpperX - LowerX, [1.1, 2.2, 5.0]);
        g.DrawLine(SystemPens.ControlText, OriginPos.X, pictureBox.Height - OriginPos.Y, pictureBox.Width, pictureBox.Height - OriginPos.Y); //260731Cl: Pens.Black→ControlText
        //using var strFont = new Font(new FontFamily(WineCompat.Resolve("tahoma")), 8); //260610Cl Wine時フォント切替 // (260611Ch) 旧: FontFamily 一時生成が不要
        using var strFont = new Font(WineCompat.Resolve("tahoma"), 8); //260610Cl Wine時フォント切替 // (260611Ch)
        for (int i = (int)(LowerX / angleGrad) + 1; i < UpperX / angleGrad; i++)
        {
            float x = ConvToPicBoxCoord(i * angleGrad, 0).X;
            g.DrawLine(SystemPens.ControlText, x, pictureBox.Height - OriginPos.Y, x, pictureBox.Height - OriginPos.Y + 5); //260731Cl: Pens.Black→ControlText
            g.DrawString(Math.Round(i * angleGrad, 5).ToString("#,#.###############"), strFont, SystemBrushes.ControlText, x - 2, pictureBox.Height - OriginPos.Y + 5); //260731Cl: Brushes.Black→ControlText
            g.DrawLine(gridPen, x, pictureBox.Height - OriginPos.Y, x, 0); //260731Cl: Pens.LightGray→gridPen
        }

        // 個数方向 (縦軸) の目盛り (261230Cl 訂正)
        float intensityGrad = ChooseGradiation(UpperY - LowerY, [1.6, 2.2, 8.0]);
        g.DrawLine(SystemPens.ControlText, OriginPos.X, 0, OriginPos.X, pictureBox.Height - OriginPos.Y); //260731Cl: Pens.Black→ControlText
        for (int i = (int)(LowerY / intensityGrad) + 1; i < UpperY / intensityGrad; i++)
        {
            float y = ConvToPicBoxCoord(0, i * intensityGrad).Y;
            g.DrawLine(SystemPens.ControlText, OriginPos.X - 8, y, OriginPos.X, y); //260731Cl: Pens.Black→ControlText
            g.DrawString((i * intensityGrad).ToString("#,#.###############"), strFont, SystemBrushes.ControlText, 0, y - 6); //260731Cl: Brushes.Black→ControlText
            g.DrawLine(gridPen, OriginPos.X - 8, y, pictureBox.Width, y); //260731Cl: Pens.LightGray→gridPen
        }
    }

    #region 座標変換
    private PointF ConvToPicBoxCoord(double x, double y) => new(
        (float)((pictureBox.Width - OriginPos.X) / (UpperX - LowerX) * (x - LowerX)) + OriginPos.X,
        (float)(pictureBox.Height - OriginPos.Y - BottomMargin - (pictureBox.Height - OriginPos.Y - BottomMargin) / (UpperY - LowerY) * (y - LowerY)));

    private PointF ConvToPicBoxCoord(PointD p) => ConvToPicBoxCoord(p.X, p.Y);
    #endregion

    //private void numericUpDownWidth_ValueChanged(object sender, EventArgs e) => RefreshTable(); // 260704Cl 変更前: 描画にしか影響しないバー幅変更/リサイズでも全並列探索+表再構築を払い直していた
    private void numericUpDownWidth_ValueChanged(object sender, EventArgs e) => RedrawGraph(); // 260704Cl バー幅は描画のみに影響
    private void numericUpDownMaxLength_ValueChanged(object sender, EventArgs e) => RefreshTable();
    //private void AtomCoordinateTable_Resize_1(object sender, EventArgs e) => RefreshTable(); // 260704Cl 変更前
    private void AtomCoordinateTable_Resize_1(object sender, EventArgs e) => RedrawGraph(); // 260704Cl リサイズは再描画のみ
}
