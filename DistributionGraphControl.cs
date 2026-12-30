using System;
using System.ComponentModel; // 260717Cl 追加: 属性の冗長な完全修飾を除去するため
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Crystallography.Controls
{
    [ToolboxItem(true)] // 260605Cl 追加: 基底 UserControlBase の [ToolboxItem(false)] 継承を打ち消しデザイナのツールボックスに表示
    public partial class DistributionGraphControl : UserControlBase
    {
        public DistributionGraphControl()
        {
            InitializeComponent();
        }

        public class Ellipse
        {
            public PointD Center = new PointD(0, 0);
            public Color LineColor = Color.White;
            public Color FillColor = Color.Black;

            public double Width = 0;
            public double Height = 0;
            public double LineWidth = 0;

            public Ellipse(Ellipse ellipse)
            {
                Center = ellipse.Center;
                LineColor = ellipse.LineColor;
                FillColor = ellipse.FillColor;
                Width = ellipse.Width;
                Height = ellipse.Height;
                LineWidth = ellipse.LineWidth;
            }

            public Ellipse(PointD center, double width, double height, Color fillColor, Color lineColor, double lineWidth)
            {
                Center = new PointD(center.X, center.Y);
                Width = width;
                Height = height;
                FillColor = fillColor;
                LineColor = lineColor;
                LineWidth = lineWidth;
            }
        }

        #region プロパティ

        private List<Ellipse> data = new List<Ellipse>();

        private int selectedIndex = -1;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex
        {
            set { selectedIndex = value; }
            get { return selectedIndex; }
        }

        private Color lineColor;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color LineColor
        {
            set { lineColor = value; Draw(); }
            get { return lineColor; }
        }

        private Color divisionLineColor = Color.Gray;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "Gray")] // 260607Cl
        public Color DivisionLineColor
        {
            set { divisionLineColor = value; Draw(); }
            get { return divisionLineColor; }
        }

        private Color divisionSubLineColor = Color.LightGray;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "LightGray")] // 260607Cl
        public Color DivisionSubLineColor
        {
            set { divisionSubLineColor = value; Draw(); }
            get { return divisionSubLineColor; }
        }

        private SolidBrush divisionTextBrush = new SolidBrush(Color.Black);

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SolidBrush DivisionTextBrush
        {
            set { divisionTextBrush = value; Draw(); }
            get { return divisionTextBrush; }
        }

        private Color backgroundColor = Color.White;

        // (260322Ch) WFO1000 対応: WinForms アナライザが、コントロールの public プロパティにデザイナ直列化の方針 (DesignerSerializationVisibility / Browsable / DefaultValue 等) を明示するよう要求するため。〔260726Cl: 元の日本語が文字化けで失われていたので書き直した〕
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(Color), "White")] // 260607Cl
        public Color BackgroundColor
        {
            set { backgroundColor = value; Draw(); }
            get { return backgroundColor; }
        }

        private bool xLog = false;

        /// <summary>X軸が対数スケールかどうか</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(false)] // 260607Cl
        public bool XLog
        {
            set { xLog = value; }
            get { return xLog; }
        }

        private bool yLog = false;

        /// <summary>Y軸が対数スケールかどうか</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(false)] // 260607Cl
        public bool YLog
        {
            set { yLog = value; Initialize(); Draw(); }
            get { return yLog; }
        }

        private bool isIntegerX = false;

        /// <summary>Xの値が０以上の整数値かどうか</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(false)] // 260607Cl
        public bool IsIntegerX
        {
            set { isIntegerX = value; Initialize(); Draw(); }
            get { return isIntegerX; }
        }

        private bool isIntegerY = false;

        /// <summary>Yの値が０以上の整数値かどうか</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(false)] // 260607Cl
        public bool IsIntegerY
        {
            set { isIntegerY = value; Initialize(); Draw(); }
            get { return isIntegerY; }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string LabelX
        {
            set { labelX.Text = value; }
            get { return labelX.Text; }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string LabelY
        {
            set { labelY.Text = value; }
            get { return labelY.Text; }
        }

        private Point originPosition = new Point(40, 20);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(typeof(System.Drawing.Point), "40, 20")] // 260607Cl
        public Point OriginPosition
        {
            set { originPosition = value; Draw(); }
            get { return originPosition; }
        }

        private float bottomMargin = 0f;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(0f)] // 260607Cl
        public float BottomMargin
        {
            set { bottomMargin = value; Draw(); }
            get { return bottomMargin; }
        }

        private float leftMargin = 0f;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(0f)] // 260607Cl
        public float LeftMargin
        {
            set { leftMargin = value; Draw(); }
            get { return leftMargin; }
        }

        #endregion プロパティ

        private Bitmap Bmp;
        private Graphics G;
        // 261111Cl 追加: 表示から外れた前回の Bitmap とその Graphics。大きさが同じなら次の Draw の描画先として使い回す (表示中の Bmp には描かない)。
        private Bitmap backBmp;
        private Graphics backG;
        // 261111Cl 追加: 目盛りの文字のフォント。DrawDivision のたびに new Font していたのを 1 つにする
        private static readonly Font divisionFont = new(WineCompat.Resolve("tahoma"), 8);
        public double UpperX, LowerX;
        public double UpperY, LowerY;
        public double MaximalX, MinimalX;
        public double MaximalY, MinimalY;

        private Ellipse[] destData;

        public void ClearData()
        {
            data.Clear();
            destData = Array.Empty<Ellipse>();
        }

        public void AddData(PointD center, double width, double height, Color fillColor, Color lineColor, double lineWidth, bool ReDraw)
        {
            //data.Add(new Ellipse(center, width, height, fillColor, lineColor, width)); // 260717Cl 変更前: lineWidth 引数を使わず width を二重に渡すコピペバグ
            data.Add(new Ellipse(center, width, height, fillColor, lineColor, lineWidth)); // 260717Cl 修正
            if (ReDraw)
            {
                Initialize();
                Draw();
            }
        }

        public void Initialize()
        {
            destData = Array.Empty<Ellipse>();
            if (data != null && data.Count > 2)
            {
                convertAxis();
                setDrawRangeLimit();
                resetDrawRange();
            }
        }

        public void SetInitialParameter(bool xLog, bool yLog)
        {
            this.xLog = xLog;
            this.yLog = yLog;
        }

        /// <summary>対数目盛の場合は軸を変換する</summary>
        private void convertAxis()
        {
            destData = new Ellipse[data.Count];
            //double x = 0, y = 0; // 261230Cl 変更前
            for (int i = 0; i < data.Count; i++)
            {
                destData[i] = new Ellipse(data[i]);
                // 261230Cl 変更前
                //if (!xLog)
                //    x = destData[i].Center.X;
                //else
                //{
                //    if (destData[i].Center.X == 0)
                //        x = double.NegativeInfinity;
                //    else
                //        x = Math.Log10(destData[i].Center.X);
                //}
                //
                //if (!yLog)
                //    y = destData[i].Center.Y;
                //else
                //{
                //    if (destData[i].Center.Y == 0)
                //        y = double.NegativeInfinity;
                //    else
                //        y = Math.Log10(destData[i].Center.Y);
                //}
                // 261230Cl 変更: Math.Log10(0) は −∞ なので、0 の場合分けは要らない
                double x = xLog ? Math.Log10(destData[i].Center.X) : destData[i].Center.X;
                double y = yLog ? Math.Log10(destData[i].Center.Y) : destData[i].Center.Y;
                if (!double.IsNaN(x) && !double.IsNaN(y))
                    destData[i].Center = new PointD(x, y);
            }
        }

        /// <summary>現在のプロファイルから描画範囲の上限、下限値を設定　描画範囲は変更しない</summary>
        private void setDrawRangeLimit()
        {
            if (destData == null || destData.Length < 2) return;
            if (pictureBox.Width <= 0 || pictureBox.Height <= 0) return;

            MinimalX = double.PositiveInfinity;
            MaximalX = double.NegativeInfinity;
            MinimalY = double.PositiveInfinity;
            MaximalY = double.NegativeInfinity;

            for (int i = 0; i < destData.Length; i++)
            {
                if (double.IsFinite(destData[i].Center.X))
                {
                    MinimalX = Math.Min(destData[i].Center.X, MinimalX);
                    MaximalX = Math.Max(destData[i].Center.X, MaximalX);
                }
                if (double.IsFinite(destData[i].Center.Y))
                {
                    MinimalY = Math.Min(destData[i].Center.Y, MinimalY);
                    MaximalY = Math.Max(destData[i].Center.Y, MaximalY);
                }
            }
            //if (double.IsInfinity(MinimalX)) return;

            if (xLog)
            {
                MinimalX--;
                MaximalX++;
            }
            else
            {
                if (MinimalX != MaximalX)
                {
                    double margin = (MaximalX - MinimalX) * 0.1;
                    MinimalX -= margin;
                    MaximalX += margin;
                }
                else
                {
                    MinimalX--;
                    MaximalX++;
                }
            }
            if (yLog)
            {
                MinimalY--;
                MaximalY++;
            }
            else
            {
                if (MinimalY != MaximalY)
                {
                    double margin = (MaximalY - MinimalY) * 0.1;
                    MinimalY -= margin;
                    MaximalY += margin;
                }
                else
                {
                    MinimalY--;
                    MaximalY++;
                }
            }
        }

        /// <summary>描画範囲Upper,LowerをMaximal,Minimalに設定する</summary>
        private void resetDrawRange()
        {
            LowerX = MinimalX;
            LowerY = MinimalY;
            UpperX = MaximalX;
            UpperY = MaximalY;
        }

        public void Draw()
        {
            if (pictureBox.Width <= 0 || pictureBox.Height <= 0) return;

            //Bmp = new Bitmap(pictureBox.Width, pictureBox.Height); // (260611Ch) 旧: 再描画ごとに古い Bitmap/Graphics が未解放
            var oldBmp = Bmp; // (260611Ch)
            var oldG = G; // (260611Ch)
            //Bmp = new Bitmap(pictureBox.Width, pictureBox.Height); // (260611Ch) // 261111Cl 変更前
            //G = Graphics.FromImage(Bmp); // (260611Ch) // 261111Cl 変更前
            // 261111Cl 変更: 前回表示していた Bitmap が同じ大きさなら、それを次の描画先に使い回す (表示中の Bitmap には描かない)。
            //  下の G.Clear から描き直し、Graphics の状態は SmoothingMode しか変えないので、描画結果は新しい Bitmap と同じ
            if (backBmp != null && backBmp.Width == pictureBox.Width && backBmp.Height == pictureBox.Height) // 261111Cl 追加
            {
                (Bmp, G) = (backBmp, backG);
                G.SmoothingMode = SmoothingMode.Default; // 新しい Graphics の既定値に戻す (destData が少ないときは AntiAlias にしない従来の分岐を保つ)
            }
            else // 261111Cl 追加
            {
                backG?.Dispose(); backBmp?.Dispose();
                Bmp = new Bitmap(pictureBox.Width, pictureBox.Height); // (260611Ch)
                G = Graphics.FromImage(Bmp); // (260611Ch)
            }
            (backBmp, backG) = (null, null); // 261111Cl 追加
            G.Clear(BackgroundColor);

            if (destData != null && destData.Length > 2)
            {
                G.SmoothingMode = SmoothingMode.AntiAlias;
                this.DoubleBuffered = true;

                DrawDivision();
                DrawEllipses();
            }
            pictureBox.Image = Bmp;
            //oldG?.Dispose(); // (260611Ch) // 261111Cl 変更前
            //oldBmp?.Dispose(); // (260611Ch) // 261111Cl 変更前
            if (oldBmp != null && oldG != null && oldBmp.Width == Bmp.Width && oldBmp.Height == Bmp.Height) // 261111Cl 追加: 表示から外れた前回の Bitmap は次の描画先に取っておく
                (backBmp, backG) = (oldBmp, oldG);
            else // 261111Cl 追加
            {
                oldG?.Dispose(); // (260611Ch)
                oldBmp?.Dispose(); // (260611Ch)
            }
        }

        private void DrawEllipses()
        {
            for (int i = 0; i < data.Count; i++)
            {
                PointF p = ConvToPicBoxCoord(destData[i].Center.X, destData[i].Center.Y);
                if (p.X > originPosition.X && p.X < pictureBox.ClientSize.Width && p.Y > 0 && p.Y < pictureBox.ClientSize.Height - originPosition.Y)
                {
                    //G.FillEllipse(new SolidBrush(destData[i].FillColor), p.X, p.Y, (float)destData[i].Width, (float)destData[i].Height); // (260611Ch) 旧: SolidBrush/Pen が未解放
                    using var fill = new SolidBrush(destData[i].FillColor); // (260611Ch)
                    using var pen = new Pen(destData[i].LineColor, (float)destData[i].LineWidth); // (260611Ch)
                    G.FillEllipse(fill, p.X, p.Y, (float)destData[i].Width, (float)destData[i].Height);
                    G.DrawEllipse(pen, p.X, p.Y, (float)destData[i].Width, (float)destData[i].Height);
                }
            }
        }

        /// <summary>260717Cl 追加 (/simplify): 1-2-5-10 目盛り間隔の選択梯子 (X/Y の 2 箇所に同型コピペされていたものを集約。純関数・出力不変)。</summary>
        private static float Gradiation(double lower, double upper)
        {
            double d = (upper - lower) / Math.Pow(10, (int)Math.Log10(upper - lower));
            if (d < 1.6) return (float)Math.Pow(10, (int)Math.Log10(upper - lower) - 1);
            if (d < 3.2) return (float)(2 * Math.Pow(10, (int)Math.Log10(upper - lower) - 1));
            if (d < 8.0) return (float)(5 * Math.Pow(10, (int)Math.Log10(upper - lower) - 1));
            return (float)(10 * Math.Pow(10, (int)Math.Log10(upper - lower) - 1));
        }

        public void DrawDivision()
        {
            float xGradiation = Gradiation(LowerX, UpperX);//ここより角度目盛りの描画 (260717Cl: 梯子を Gradiation へ集約)

            //Pen pen = new Pen(DivisionLineColor, 1); // (260611Ch) 旧: 再代入ごとの Pen が未解放
            using var divisionPen = new Pen(DivisionLineColor, 1); // (260611Ch)
            using var subLinePen = new Pen(DivisionSubLineColor, 1); // (260611Ch)

            G.DrawLine(divisionPen, OriginPosition.X, pictureBox.Height - OriginPosition.Y, pictureBox.Width, pictureBox.Height - OriginPosition.Y);
            //using var strFont = new Font(new FontFamily(WineCompat.Resolve("tahoma")), 8); //260610Cl Wine時フォント切替 // (260611Ch) 旧: FontFamily 一時生成が不要
            //using var strFont = new Font(WineCompat.Resolve("tahoma"), 8); //260610Cl Wine時フォント切替 // (260611Ch) // 261111Cl 変更前: 描画のたびに作っていた
            var strFont = divisionFont; // 261111Cl 変更: static に 1 つ (同じ名前・大きさ)
            for (int i = (int)(LowerX / xGradiation) + 1; i < UpperX / xGradiation; i++)
            {
                //pen = new Pen(DivisionLineColor, 1); // (260611Ch) 旧: ループ内 Pen が未解放
                G.DrawLine(divisionPen, ConvToPicBoxCoord(i * xGradiation, 0).X, pictureBox.Height - OriginPosition.Y, ConvToPicBoxCoord(i * xGradiation, 0).X, pictureBox.Height - OriginPosition.Y + 5); // (260611Ch)
                string str = "";

                if (!xLog)
                {
                    if (UpperX > 1000)
                        str = ((i * xGradiation) / Math.Pow(10, (int)Math.Log10(UpperX) - 1)).ToString("#,#.###############") + "E" + ((int)Math.Log(UpperX) - 1).ToString();
                    else
                        str = Math.Round(i * xGradiation, 5).ToString("#,#.###############");
                }
                else
                    str = "1.E" + Math.Round(i * xGradiation, 5).ToString("g");
                G.DrawString(str, strFont, DivisionTextBrush, ConvToPicBoxCoord(i * xGradiation, 0).X - 2, pictureBox.Height - OriginPosition.Y + 5);

                //if (checkBoxShowScaleLine.Checked)
                G.DrawLine(subLinePen, ConvToPicBoxCoord(i * xGradiation, 0).X, pictureBox.Height - OriginPosition.Y, ConvToPicBoxCoord(i * xGradiation, 0).X, 0); // (260611Ch)
            }

            float yGradiation = Gradiation(LowerY, UpperY);//ここより強度目盛りの描画 (260717Cl: 梯子を Gradiation へ集約)

            G.DrawLine(divisionPen, OriginPosition.X, 0, OriginPosition.X, pictureBox.Height - OriginPosition.Y);
            for (int i = (int)(LowerY / yGradiation) + 1; i < UpperY / yGradiation; i++)
            {
                //pen = new Pen(DivisionLineColor, 1); // (260611Ch) 旧: ループ内 Pen が未解放
                G.DrawLine(divisionPen, OriginPosition.X - 8, ConvToPicBoxCoord(0, i * yGradiation).Y, OriginPosition.X, ConvToPicBoxCoord(0, i * yGradiation).Y); // (260611Ch)
                string str = "";
                if (!yLog)
                {
                    if (UpperY > 1000)
                        str = ((i * yGradiation) / Math.Pow(10, (int)Math.Log10(UpperY) - 1)).ToString("#,#.###############") + "E" + ((int)Math.Log10(UpperY) - 1).ToString();
                    else
                        str = Math.Round(i * yGradiation, 5).ToString("#,#.###############");
                }
                else
                    //str = "1.E" + Math.Round(i * xGradiation, 5).ToString("g"); // 260717Cl 変更前: Y 軸対数目盛ラベルが X 側の刻みを参照するコピペバグ
                    str = "1.E" + Math.Round(i * yGradiation, 5).ToString("g"); // 260717Cl 修正

                G.DrawString(str, strFont, DivisionTextBrush, 0, ConvToPicBoxCoord(0, i * yGradiation).Y - 6);

                //if (checkBoxShowScaleLine.Checked)
                G.DrawLine(subLinePen, OriginPosition.X - 8, ConvToPicBoxCoord(0, i * yGradiation).Y, pictureBox.Width, ConvToPicBoxCoord(0, i * yGradiation).Y); // (260611Ch)
            }
        }

        #region 座標変換関係

        private PointF ConvToPicBoxCoord(double x, double y)
        {//プロファイル座標をピクチャーボックスの座標系に変換
            return new PointF((float)((pictureBox.Width - originPosition.X) / (UpperX - LowerX) * (x - LowerX)) + OriginPosition.X,
                (float)(pictureBox.Height - originPosition.Y - BottomMargin - (pictureBox.Height - OriginPosition.Y - BottomMargin) / (UpperY - LowerY) * (y - LowerY)));
        }

        // 260717Cl: PointD 版は呼び出しゼロのデッドコード ((double,double) 版のみ使用) のため無効化。
        //private PointF ConvToPicBoxCoord(PointD p)
        //{//ピクチャーボックスの座標系に変換
        //    return new PointF((float)((pictureBox.Width - OriginPosition.X) / (UpperX - LowerX) * (p.X - LowerX)) + OriginPosition.X,
        //        (float)(pictureBox.Height - OriginPosition.Y - BottomMargin - (pictureBox.Height - OriginPosition.Y - BottomMargin) / (UpperY - LowerY) * (p.Y - LowerY)));
        //}

        private PointD ConvToRealCoord(int x, int y)
        {//マウス座標をオリジナルの座標系に変換
            return new PointD(
                (double)(x - OriginPosition.X) / (pictureBox.Width - OriginPosition.X) * (UpperX - LowerX) + LowerX,
                (double)(pictureBox.Height - y - OriginPosition.Y - BottomMargin) / (pictureBox.Height - OriginPosition.Y - BottomMargin) * (UpperY - LowerY) + LowerY);
        }

        #endregion 座標変換関係

        private void GraphControl_Resize(object sender, EventArgs e)
        {
            Draw();
        }

        public Point MouseRangeStart, MouseRangeEnd;
        public PointD MouseMovingStartPt;
        public bool MouseRangingMode;
        public bool MouseMovingMode;

        private void pictureBox_MouseDown(object sender, MouseEventArgs e)
        {
            PointD pt = ConvToRealCoord(e.X, e.Y);
            if (e.Button == MouseButtons.Middle)
            {
                MouseMovingMode = true;
                MouseMovingStartPt = pt;
                pictureBox.Cursor = Cursors.SizeAll;
                return;
            }

            if (e.Button == MouseButtons.Right)
            {
                MouseRangingMode = true;
                MouseRangeStart = new Point(e.X, e.Y);
                return;
            }
        }

        private void pictureBox_MouseMove(object sender, MouseEventArgs e)
        {
            PointD pt = ConvToRealCoord(e.X, e.Y);
            double x = xLog ? Math.Pow(10, pt.X) : pt.X;
            x = IsIntegerX ? (int)(Math.Round(x)) : x;
            double y = yLog ? Math.Pow(10, pt.Y) : pt.Y;
            y = IsIntegerY ? (int)(Math.Round(y)) : y;

            pictureBox.Cursor = Cursors.SizeAll;

            labelXValue.Text = x.ToString("g");
            labelYLabel.Text = y.ToString("g");
            if (MouseMovingMode)
            {
                pictureBox.Cursor = Cursors.SizeAll;
                //MouseMovingStartPtが現在のマウスの位置に来るように描画範囲をずらす (261230Cl 訂正)
                double devX = -pt.X + MouseMovingStartPt.X;
                double devY = -pt.Y + MouseMovingStartPt.Y;

                if (devX + UpperX < MaximalX && devX + LowerX > MinimalX)
                {
                    UpperX += devX;
                    LowerX += devX;
                }
                if (devY + UpperY < MaximalY && devY + LowerY > MinimalY)
                {
                    UpperY += devY;
                    LowerY += devY;
                }
                pt = ConvToRealCoord(e.X, e.Y);
                MouseMovingStartPt = pt;
                Draw();
                return;
            }
            else
                pictureBox.Cursor = Cursors.Default;

            if (MouseRangingMode)
            {//範囲選択モードのとき
                //MouseRangeEnd = new Point(e.X, e.Y); // 261111Cl 変更前
                //pictureBox.Refresh(); // 261111Cl 変更前: マウス移動ごとに全体を同期で再描画していた
                // 261111Cl 変更: 前回と今回の選択枠を含む範囲だけ再描画を予約する (前回の枠を消すため両方を含める。線幅の分だけ広げる)
                var oldRect = Rectangle.FromLTRB(Math.Min(MouseRangeStart.X, MouseRangeEnd.X), Math.Min(MouseRangeStart.Y, MouseRangeEnd.Y), Math.Max(MouseRangeStart.X, MouseRangeEnd.X), Math.Max(MouseRangeStart.Y, MouseRangeEnd.Y));
                MouseRangeEnd = new Point(e.X, e.Y);
                var newRect = Rectangle.FromLTRB(Math.Min(MouseRangeStart.X, MouseRangeEnd.X), Math.Min(MouseRangeStart.Y, MouseRangeEnd.Y), Math.Max(MouseRangeStart.X, MouseRangeEnd.X), Math.Max(MouseRangeStart.Y, MouseRangeEnd.Y));
                var dirty = Rectangle.Union(oldRect, newRect);
                dirty.Inflate(3, 3);
                pictureBox.Invalidate(dirty);
            }
        }

        private void pictureBox_MouseUp(object sender, MouseEventArgs e)
        {
            MouseMovingMode = false;

            if (MouseRangingMode)
            {
                MouseRangingMode = false;
                MouseRangeEnd = new Point(e.X, e.Y);

                if (Math.Abs(MouseRangeEnd.X - MouseRangeStart.X) < 3 || Math.Abs(MouseRangeEnd.Y - MouseRangeStart.Y) < 3)
                {//選択範囲があまりにも小さすぎたら
                    //縮小
                    LowerX = LowerX * 1.5f - UpperX * 0.5f;
                    if (LowerX < MinimalX) LowerX = MinimalX;

                    UpperX = UpperX * 1.5f - LowerX * 0.5f;
                    if (UpperX > MaximalX) UpperX = MaximalX;

                    LowerY = LowerY * 1.5f - UpperY * 0.5f;
                    //if (LowerY < 0) LowerY = 0; // 261231Cl 変更前
                    if (LowerY < MinimalY) LowerY = MinimalY; // 261231Cl 変更: X と同じく、データの下限で止める

                    UpperY = UpperY * 1.5f - LowerY * 0.5f;
                    if (UpperY > MaximalY) UpperY = MaximalY;

                    Draw();
                    return;
                }
                else if (Math.Abs(MouseRangeEnd.X - MouseRangeStart.X) < 10 || Math.Abs(MouseRangeEnd.Y - MouseRangeStart.Y) < 10)
                {//選択範囲が中途半端に小さすぎたら
                    MouseRangingMode = false;
                    pictureBox.Refresh();
                    return;
                }
                double xmax = ConvToRealCoord(Math.Max(MouseRangeStart.X, MouseRangeEnd.X), 1).X;
                double xmin = ConvToRealCoord(Math.Min(MouseRangeStart.X, MouseRangeEnd.X), 1).X;
                double ymin = ConvToRealCoord(1, Math.Max(MouseRangeStart.Y, MouseRangeEnd.Y)).Y;
                double ymax = ConvToRealCoord(1, Math.Min(MouseRangeStart.Y, MouseRangeEnd.Y)).Y;
                if (xmax - xmin < 0.000001 || ymax - ymin < 0.00001) return;
                if (xmax > UpperX) xmax = UpperX;
                if (xmin < LowerX) xmin = LowerX;
                if (ymax > UpperY) ymax = UpperY;
                if (ymin < LowerY) ymin = LowerY;

                LowerX = xmin; UpperX = xmax; LowerY = ymin; UpperY = ymax;
                Draw();
            }
        }

        private void pictureBox_Paint(object sender, PaintEventArgs e)
        {
            if (MouseRangingMode)
            {
                //var pen = new Pen(Brushes.Gray) { DashStyle = DashStyle.Dash }; // (260611Ch) 旧: Pen が未解放
                using var pen = new Pen(Brushes.Gray) { DashStyle = DashStyle.Dash }; // (260611Ch)
                e.Graphics.DrawRectangle(pen, Math.Min(MouseRangeStart.X, MouseRangeEnd.X), Math.Min(MouseRangeStart.Y, MouseRangeEnd.Y),
                    Math.Abs(MouseRangeStart.X - MouseRangeEnd.X), Math.Abs(MouseRangeStart.Y - MouseRangeEnd.Y));
            }
        }
    }
}
