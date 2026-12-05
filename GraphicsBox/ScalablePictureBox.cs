using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

//using System.Linq;
using System.Windows.Forms;

namespace Crystallography.Controls;

[Serializable]
[ToolboxItem(true)] // 260605Cl 追加: 基底 UserControlBase の [ToolboxItem(false)] 継承を打ち消しデザイナのツールボックスに表示
public partial class ScalablePictureBox : UserControlBase
{
    private static readonly string SymbolFontName = WineCompat.Resolve("Arial"); // (260322Ch) overlay 描画で使うフォント名を一箇所へ集約する 260610Cl const→readonly化: Wine時フォント切替
    private static readonly FontFamily SymbolFontFamily = new(SymbolFontName); // 261111Cl 追加: Paint のたびに new FontFamily していたのを 1 つにする (名前は static readonly で変わらない)
    public bool SkipEvent = false;
    public bool SkipDrawing = false;
    public enum SymbolShape { Circle, Cross, Line, CircleAndCross };

    #region Symbolクラス

    [Serializable]
    public class Symbol
    {
        public object Tag { get; set; } = null;

        public bool LabelVisible { get; set; } = true;
        public bool SymbolVisible { get; set; } = true;

        public SymbolShape Shape { get; set; } = SymbolShape.Cross;

        //Circleのオプション
        public float CircleRadius { set; get; }

        public PointD CircleCenter { set; get; }
        public Color CircleColor { get; set; }

        //Cross(ペケ印)のオプション
        public PointD CrossPosition { set; get; }

        public Color CrossColor1 { get; set; } = Color.Black;
        public Color CrossColor2 { get; set; } = Color.Black;
        public float CrossSize { get; set; }

        //Lineのオプション
        public PointD LinePosition1 { set; get; }

        public PointD LinePosition2 { set; get; }
        public Color LineColor { get; set; }

        //Labelのオプション
        public bool Bold { get; set; } = false;

        public bool Italic { get; set; } = false;
        public string Label { set; get; } = "";

        public Symbol()
        {
        }

        /// <summary>Circleのコンストラクタ</summary>
        /// <param name="label"></param>
        /// <param name="position"></param>
        /// <param name="radius"></param>
        /// <param name="color"></param>
        public Symbol(string label, PointD position, double radius, Color color)
        {
            Shape = SymbolShape.Circle;
            Label = label;
            CircleCenter = position;
            CircleRadius = (float)radius;
            CircleColor = color;
        }

        public Symbol(string label, PointD position, double circleRadius, Color circleColor, double crossSize, Color crossColor1, Color crossColor2)
        {
            Shape = SymbolShape.CircleAndCross;
            Label = label;
            CircleCenter = position;
            CircleRadius = (float)circleRadius;
            CircleColor = circleColor;
            CrossPosition = position;
            CrossColor1 = crossColor1;
            CrossColor2 = crossColor2;
            CrossSize = (float)crossSize;
        }


        /// <summary>Crossのコンストラクタ</summary>
        /// <param name="position"></param>
        /// <param name="label"></param>
        /// <param name="color1"></param>
        /// <param name="color2"></param>
        public Symbol(string label, PointD position, Color color1, Color color2, double size)
        {
            Shape = SymbolShape.Cross;
            Label = label;
            CrossPosition = position;
            CrossColor1 = color1;
            CrossColor2 = color2;
            CrossSize = (float)size;
        }

        /// <summary>Lineのコンストラクタ</summary>
        /// <param name="label"></param>
        /// <param name="position1"></param>
        /// <param name="position2"></param>
        /// <param name="color"></param>
        public Symbol(string label, PointD position1, PointD position2, Color color)
        {
            Shape = SymbolShape.Line;
            Label = label;
            LinePosition1 = position1;
            LinePosition2 = position2;
            LineColor = color;
        }
    }

    #endregion Symbolクラス

    public ScalablePictureBox()
    {
        InitializeComponent();
        this.DoubleBuffered = true;
        pictureBox.Location = new Point(0, 0);
        pictureBox.ClientSize = this.Size;
        pictureBox.MouseWheel += new MouseEventHandler(pictureBox_MouseWheel);

        vScrollBar.Width = 16;
        hScrollBar.Height = 16;
        pictureBox.Controls.Add(label);
        label.BackColor = Color.Transparent;
    }

    #region プロパティ

    // 260717Cl: 基底 UserControlBase.DesignMode (親走査つき) と完全に同義の二重定義だったため削除
    // (NumericBox で 260426Cl に実施済みの整理と同じ。参照は基底プロパティへ透過的に解決される)。
    ///// <summary>VisualStudioデザイナーの編集の時はTrue</summary>
    //public new bool DesignMode
    //{
    //    get
    //    {
    //        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
    //            return true;
    //        Control ctrl = this;
    //        while (ctrl != null)
    //        {
    //            if (ctrl.Site != null && ctrl.Site.DesignMode)
    //                return true;
    //            ctrl = ctrl.Parent;
    //        }
    //        return false;
    //    }
    //}

    /// <summary>上下方向の反転をするかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool VerticalFlip
    {
        // set { PseudoBitmap.VerticalFlip = value; drawPictureBox(); } // (260322Ch) 旧コード: 再描画だけ行い scrollbar 側の状態同期は呼んでいなかった
        set
        {
            PseudoBitmap.VerticalFlip = value; // (260322Ch) flip 状態は PseudoBitmap を正とする
            ApplyDrawingAreaChange(updateLayout: false, raiseEvent: false); // (260322Ch) 表示反転後も scrollbar と描画範囲を同期する
        }
        get => PseudoBitmap.VerticalFlip;
    }

    // private bool horizontalFlip = false; // (260322Ch) 旧コード: HorizontalFlip をローカル field と PseudoBitmap で二重管理していた

    /// <summary>上下方向の反転をするかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool HorizontalFlip
    {
        // set { PseudoBitmap.HorizontalFlip = value; drawPictureBox(); } // (260322Ch) 旧コード: scrollbar 計算に使う状態と setter の更新先が分かれていた
        set
        {
            PseudoBitmap.HorizontalFlip = value; // (260322Ch) flip 状態を PseudoBitmap 側へ一本化する
            ApplyDrawingAreaChange(updateLayout: false, raiseEvent: false); // (260322Ch) 反転後の scrollbar 値も合わせて更新する
        }
        get => PseudoBitmap.HorizontalFlip;
    }

    private double minZoom = 0.1f;
    private readonly double maxZoom = 128f;

    private double _Zoom = 1;

    /// <summary>表示倍率</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(1.0)] // 260607Cl
    public double Zoom
    {
        set
        {
            if (_Zoom != value)
            {
                _Zoom = ClampZoomValue(value);// (260322Ch) clamp の責務を共通化する
                ApplyDrawingAreaChange(updateLayout: true, raiseEvent: true); // (260322Ch) Zoom/Center 更新後の共通反映処理へ集約する
            }
        }
        get { return _Zoom; }
    }

    private PointD _Center = new(double.NaN, double.NaN);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    /// <summary>中心ピクセル</summary>
    public PointD Center
    {
        set
        {
            if (!value.IsNaN)
            {
                _Center = value;
                ApplyDrawingAreaChange(updateLayout: false, raiseEvent: true); // (260322Ch) Center 更新後の反映処理を共通化する
            }
        }
        get => _Center.IsNaN ? new PointD(0, 0) : _Center;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public (double Zoom, PointD Center) ZoomAndCenter
    {
        set
        {
            if (FixZoomAndCenter) return;
            _Zoom = ClampZoomValue(value.Zoom); // (260322Ch) zoom clamp のロジックを setter 間で揃える
            _Center = new PointD(value.Center);
            ApplyDrawingAreaChange(updateLayout: true, raiseEvent: true); // (260322Ch) ZoomAndCenter 反映も共通経路へ寄せる
        }
        get { return (Zoom, new PointD(Center.X, Center.Y)); }
    }

    /// <summary>ZoomやCenter位置を固定するかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool FixZoomAndCenter { get; set; } = false;

    public Size CanvasSize { get { return pictureBox.ClientSize; } }

    /// <summary>フォーカスイベント(Enter)を有効にするかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool FocusEventEnabled { get; set; } = false;

    private bool showFocusRectangle = false;

    /// <summary>外枠を表示する</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool ShowRimRentangle
    {
        get => showFocusRectangle;
        set
        {
            if (showFocusRectangle != value)
            {
                showFocusRectangle = value;
                this.Refresh();
            }
        }
    }

    private bool showAreaRectangle = false;

    /// <summary>AreaRectangleで指定した矩形を表示するかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool ShowAreaRectangle
    {
        set
        {
            if (showAreaRectangle != value)
            {
                showAreaRectangle = value;
                this.Refresh();
            }
        }
        get => showAreaRectangle;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    private RectangleD areaRentagle = new();
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public RectangleD AreaRectangle
    {
        set { areaRentagle = value; this.Refresh(); }
        get => areaRentagle;
    }



    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<Symbol> Symbols { set; get; } = [];

    /// <summary>左上に表示するテキスト</summary>
    public override string Text { get => label.Text; set => label.Text = value; }

    /// <summary>左上に表示するテキストの色</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TextColor { get => label.ForeColor; set => label.ForeColor = value; }

    private PseudoBitmap _pseudoBitmap = new();

    /// <summary>261125Cl 追加 (IPAnalyzer の依頼): この画面が所有する描画先。PseudoBitmap の内部キャッシュ (GetImage) を借りると、
    /// 同じ PseudoBitmap を大きさの違う別の画面 (主画面とサムネイルなど) でも描くたびに作り直し・破棄が起きるので、画面ごとに持つ</summary>
    private Bitmap ownImage;

    /// <summary>261206Cl 追加: 控えの描画先。描画は表示していない控えにして、描き終えたら ownImage と入れ替える (<see cref="renderOwnImage"/>)。pictureBox.Image には入らない</summary>
    private Bitmap ownImageBack;

    /// <summary>261125Cl 追加: 今の Center・Zoom・大きさで描いて返す (大きさか画素形式が変わったときだけ作り直す)。描けなければ null。
    /// 261206Cl 変更: 表示していない控え (ownImageBack) に描き、描けたら ownImage と入れ替えて返す。表示中の Bitmap は外さずに、呼び出し側が返り値を入れるまで表示したまま。
    /// 旧は表示中の Bitmap を外して (pictureBox.Image = null) から描いていたので、RenderInto の Parallel.For を待つ間に UI スレッドが WM_PAINT を処理すると、
    /// 背景の白だけが描かれて画面が一瞬白く光った (IPAnalyzer の手動マスクで作者が確認、2026-12-05。同じ形の IPAnalyzer の FormMain.Draw も同様に直した)</summary>
    private Bitmap renderOwnImage()
    {
        var size = pictureBox.ClientSize;
        if (PseudoBitmap == null || size.Width <= 0 || size.Height <= 0 || Center.IsNaN) return null;
        var format = PseudoBitmap.ImagePixelFormat;
        #region 261206Cl 変更前: ownImage 1 枚に描いていた (表示中なら呼び出し側が先に外す)
        //if (ownImage == null || ownImage.Width != size.Width || ownImage.Height != size.Height || ownImage.PixelFormat != format)
        //{
        //    var next = new Bitmap(size.Width, size.Height, format); // 先に確保する (失敗しても ownImage は生きたまま)
        //    if (ReferenceEquals(pictureBox.Image, ownImage)) pictureBox.Image = null;
        //    var previous = ownImage;
        //    ownImage = next;
        //    previous?.Dispose();
        //}
        //return PseudoBitmap.RenderInto(PseudoBitmap.GetDrawingArea(Center, Zoom, size), ownImage) ? ownImage : null;
        #endregion
        if (ReferenceEquals(pictureBox.Image, ownImageBack)) (ownImage, ownImageBack) = (ownImageBack, ownImage); // 261206Cl 追加: 念のため、表示中の方には描かない
        if (ownImageBack == null || ownImageBack.Width != size.Width || ownImageBack.Height != size.Height || ownImageBack.PixelFormat != format) // 261206Cl
        {
            var next = new Bitmap(size.Width, size.Height, format); // 261206Cl 先に確保する (失敗しても前の Bitmap は生きたまま)
            ownImageBack?.Dispose(); // 261206Cl 表示していないので、すぐに破棄してよい
            ownImageBack = next; // 261206Cl
        }
        if (!PseudoBitmap.RenderInto(PseudoBitmap.GetDrawingArea(Center, Zoom, size), ownImageBack)) return null; // 261206Cl
        (ownImage, ownImageBack) = (ownImageBack, ownImage); // 261206Cl 描いた方を ownImage にする。前の方 (表示中かもしれない) は次の描画の控え
        return ownImage; // 261206Cl
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public PseudoBitmap PseudoBitmap
    {
        set
        {
            if (value != null)
            {
                if (value.Width * value.Height == 0) return;
                //260802Cl 追加: 差し替え前に表示中の Image を手放す。GetImage() が返すのは PseudoBitmap 内部の
                //キャッシュ destBmp で、その PseudoBitmap が別サイズで再描画されると Dispose される。
                //ここで外さないと「このコントロールは新しい PseudoBitmap を持っているのに、pictureBox.Image は
                //前の PseudoBitmap のキャッシュを指したまま」になり、前のオブジェクトが他所で再描画された瞬間に
                //破棄済み Bitmap を描こうとして PictureBox.OnPaint が ArgumentException で落ちる (実機で再現)。
                //261125Cl 注: 今は標準の描画が自分の ownImage に描く (キャッシュを借りない) ので、この問題は起きない。古い絵を残さないために外すのは続ける
                if (!ReferenceEquals(_pseudoBitmap, value))
                    pictureBox.Image = null;
                _pseudoBitmap = value;
                ResetMinimumZoomValue(); // 260717Cl: 同一計算式の重複を既存メソッド呼び出しへ (代入直後なので同値)
                if (!FixZoomAndCenter)
                {
                    Zoom = minZoom;
                    Center = new PointD(value.Width / 2, value.Height / 2);
                }
                checkInvalidCenter();
            }
        }
        get { return _pseudoBitmap; }
    }

    /// <summary>マウスによるスケーリングが可能かどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool MouseScaling { set; get; }//マウスによるスケーリングが可能かどうか

    /// <summary>マウスによる平行移動が可能かどうか </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool MouseTranslation { set; get; }

    private bool hScrollBarVisible = false;
    private bool vScrollBarVisible = false;

    /// <summary>クライアント領域の左上にタイトルを表示するか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool TitleVisible { get; set; } = false;
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public (string Text, Font Font, Color Color1, Color Color2) Title { get; set; }


    #endregion プロパティ

    /// <summary>スクロールバーが表示されているかどうかを取得する。読み取り専用.</summary>
    public bool ScrollBarVisible => hScrollBar.Visible || vScrollBarVisible;

    /// <summary>現在のソース画像中の描画範囲 RectangleD　を得る。読み取り専用.</summary>
    public RectangleD DrawingArea => PseudoBitmap.GetDrawingArea(Center, Zoom, pictureBox.ClientSize);

    private double ClampZoomValue(double value)
        => Math.Min(maxZoom, Math.Max(minZoom, value)); // (260322Ch) Zoom の上下限判定を一箇所で扱う

    private void ExecuteWithoutScrollBarEvents(Action action)
    {
        skipScrollBarEvent = true; // (260322Ch) scrollbar 同期中の再入を抑止する
        try
        {
            action?.Invoke();
        }
        finally
        {
            skipScrollBarEvent = false;
        }
    }

    private void ApplyDrawingAreaChange(bool updateLayout, bool raiseEvent)
    {
        if (hScrollBar == null || vScrollBar == null || _pseudoBitmap == null)
            return;

        ExecuteWithoutScrollBarEvents(() =>
        {
            if (updateLayout)
                setControlLayout(); // (260322Ch) Zoom 変化時だけ layout 計算を更新する
            checkInvalidCenter(); // (260322Ch) Center / flip / scrollbar の整合を共通で保つ
        });

        drawPictureBox();

        if (raiseEvent && !SkipEvent)
            DrawingAreaChanged?.Invoke(this, Zoom, Center); // (260322Ch) 反映後の通知を一箇所へ集約する
    }

    private void UpdateScrollBarVisibility()
    {
        if (PseudoBitmap == null)
            return;

        if (hScrollBarVisible != hScrollBar.Visible)
            hScrollBar.Visible = hScrollBarVisible; // (260322Ch) visible state の差分だけを反映する
        if (vScrollBarVisible != vScrollBar.Visible)
            vScrollBar.Visible = vScrollBarVisible;
    }

    private Image GetCurrentPictureImage()
    {
        if (pictureBox.Image != null)
            return pictureBox.Image; // (260322Ch) 画面上にある最新描画を優先して export に使う

        if (PseudoBitmap == null || pictureBox.ClientSize.Width == 0 || pictureBox.ClientSize.Height == 0 || Center.IsNaN)
            return null;

        //return PseudoBitmap.GetImage(Center, Zoom, pictureBox.ClientSize); // (260322Ch) 画面描画前でも現在条件から再構成できるようにする // 261125Cl 変更前
        return renderOwnImage(); // 261125Cl 変更: PseudoBitmap の内部キャッシュではなく、この画面の描画先に描く (pictureBox.Image が null のときだけ来るので、表示中の画像は触らない)
    }

    private void PaintPictureBoxOverlay(Graphics graphics)
    {
        using var args = new PaintEventArgs(graphics, pictureBox.ClientRectangle); // (260322Ch) export 時も通常 Paint と同じ overlay を流用する
        pictureBox_Paint(this, args);
    }

    private Bitmap CreateSnapshotBitmap()
    {
        var width = Math.Max(1, pictureBox.ClientSize.Width);
        var height = Math.Max(1, pictureBox.ClientSize.Height);
        var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(bitmap);

        graphics.Clear(pictureBox.BackColor); // (260322Ch) 画像未設定時でも export 背景を一定にする
        if (GetCurrentPictureImage() is Image image)
            graphics.DrawImage(image, new Rectangle(Point.Empty, new Size(width, height)));
        PaintPictureBoxOverlay(graphics);

        return bitmap;
    }

    private bool IsPointInExtendedClientArea(PointF pt)
        => pt.X > -pictureBox.ClientSize.Width
        && pt.X < 2 * pictureBox.ClientSize.Width
        && pt.Y > -pictureBox.ClientSize.Height
        && pt.Y < 2 * pictureBox.ClientSize.Height; // (260322Ch) overlay 描画の可視判定を共通化する



    /// <summary>centerの位置が適切かどうか(=はみ出していないか)チェックする</summary>
    /// <returns></returns>
    private void checkInvalidCenter()
    {
        if (_Center.IsNaN) return;
        if (hScrollBarVisible)//水平スクロールバーが出ているとき
        {
            // if (!horizontalFlip) // (260322Ch) 旧コード: local field 参照
            if (!HorizontalFlip)
            {
                if (hScrollBar.Maximum - hScrollBar.LargeChange + 1 < _Center.X)
                    _Center.X = hScrollBar.Maximum - hScrollBar.LargeChange + 1;
                else if (hScrollBar.Minimum > _Center.X)
                    _Center.X = hScrollBar.Minimum;
                hScrollBar.Value = (int)_Center.X;
            }
            else
            {
                if (hScrollBar.Maximum - hScrollBar.LargeChange + 1 < hScrollBar.Maximum - hScrollBar.Minimum - _Center.X)
                    _Center.X = -hScrollBar.Minimum + hScrollBar.LargeChange - 1;
                else if (hScrollBar.Minimum > hScrollBar.Maximum - hScrollBar.Minimum - _Center.X)
                    _Center.X = hScrollBar.Maximum - 2 * hScrollBar.Minimum;
                hScrollBar.Value = (int)(hScrollBar.Maximum - hScrollBar.Minimum - _Center.X);
            }
        }
        else
            _Center.X = (int)(PseudoBitmap.Width / 2.0 + 0.5);

        if (vScrollBarVisible)//垂直するロールバーが出ているとき
        {
            if (!VerticalFlip)
            {
                if (vScrollBar.Maximum - vScrollBar.LargeChange + 1 < _Center.Y)
                    _Center.Y = vScrollBar.Maximum - vScrollBar.LargeChange + 1;
                else if (vScrollBar.Minimum > _Center.Y)
                    _Center.Y = vScrollBar.Minimum;

                vScrollBar.Value = (int)_Center.Y;
            }
            else
            {
                if (vScrollBar.Maximum - vScrollBar.LargeChange < vScrollBar.Maximum - vScrollBar.Minimum - _Center.Y)
                    _Center.Y = -vScrollBar.Minimum + vScrollBar.LargeChange - 1;
                else if (vScrollBar.Minimum > vScrollBar.Maximum - vScrollBar.Minimum - _Center.Y)
                    _Center.Y = vScrollBar.Maximum - 2 * vScrollBar.Minimum;

                vScrollBar.Value = (int)(vScrollBar.Maximum - vScrollBar.Minimum - _Center.Y);
            }
        }
        else
            _Center.Y = (int)(PseudoBitmap.Height / 2.0 + 0.5);
    }

    public void drawPictureBox()
    {
        if (SkipEvent || SkipDrawing)
            return;


        UpdateScrollBarVisibility(); // (260322Ch) scrollbar visible の同期を helper に集約する

        if (Draw != null)//Drawイベントを発生 このときは自前で描画せず、通知先に任せる。
        {
            Draw();
            this.Refresh();
            return;
        }

        if (PseudoBitmap == null || pictureBox.Size.Width == 0 || pictureBox.Size.Height == 0 || Center.IsNaN)
            return;
        //pictureBox.Image = PseudoBitmap.GetImage(Center, Zoom, pictureBox.ClientSize); //260802Cl 変更前
        //260802Cl 変更: GetImage を呼ぶ前に、表示中の Image を必ず手放す。GetImage が返すのは PseudoBitmap の
        //内部キャッシュ destBmp で、サイズが変われば「まず破棄 → 作り直し」となる。その区間は pictureBox.Image が
        //破棄済み Bitmap を指したままであり、STA スレッドでは GetImage 内部の待機でメッセージがポンプされ得るので、
        //そこへ WM_PAINT が入ると GDI+ が ArgumentException ("Parameter is not valid.") を投げてアプリが落ちる。
        //(実測: dispose から代入までの 20 ms の間に paint が入っていた)
        //261125Cl 注: 今は ownImage に描く (下)。描画中は ownImage をロックするので、表示から外す理由は今も同じ
        //pictureBox.Image = null; // 261206Cl 変更前: 外している間に WM_PAINT が入ると白く光る。今は控えに描くので、外さなくてもロックと表示が重ならない
        //pictureBox.Image = PseudoBitmap.GetImage(Center, Zoom, pictureBox.ClientSize); // 261125Cl 変更前
        //pictureBox.Image = renderOwnImage(); // 261125Cl 変更: この画面が所有する描画先へ描く (上で外したので描画中のロックと表示が重ならない) // 261206Cl 変更前
        pictureBox.Image = renderOwnImage(); // 261206Cl 変更: 控えに描いてから差し替える (描いている間は前の絵が表示されたまま。描けなければ従来どおり null)
        //if(pictureBox.Image !=null)
        // justBeforeImage = new Bitmap(pictureBox.Image);

        //if(showAreaRectangle)
        //    DrawAreaRectangle();

        //this.Refresh(); // 261111Cl 変更前
        // 261111Cl 変更: パン (マウスのドラッグ) 中は同期の Refresh をせず、PictureBox の再描画を予約するだけにする (連続するマウス移動で描画がまとまる)。
        //  それ以外 (外部からの呼び出し・ズーム・画像の差し替えなど) は従来どおり同期で描画する。
        if (deferRefreshWhilePanning) // 261111Cl 追加
            pictureBox.Invalidate(); // 261111Cl 追加
        else // 261111Cl 追加
            this.Refresh();
    }

    /// <summary>261111Cl 追加: true の間、drawPictureBox の最後の Refresh を pictureBox.Invalidate に替える (パン中のマウス移動だけで使う)。</summary>
    private bool deferRefreshWhilePanning = false;

    #region マウスイベント
    private void pictureBox_MouseWheel(object sender, MouseEventArgs e)
    {
        if (MouseWheel2 != null && MouseWheel2(this, e, ConvertToSrcPt(e.Location)))
            return;

        // if (e.Delta > 0 && MouseScaling)
        // {//縮小モード
        //     _Center = ConvertToSrcPt(e.Location);//イベントを起こさないように小文字のcenterに代入
        //     Zoom *= 0.5f;
        // }
        // else if (e.Delta < 0 && MouseScaling)
        // {//拡大モード
        //     _Center = ConvertToSrcPt(e.Location);//イベントを起こさないように小文字のcenterに代入
        //     Zoom *= 2f;
        // }
        // 260717Cl: 倍率係数以外が同一だった 2 分岐を統合 (上回転=ズームイン/下回転=ズームアウトの向きは 260322Ch のまま)。
        if (e.Delta != 0 && MouseScaling)
        {
            _Center = ConvertToSrcPt(e.Location);//イベントを起こさないように小文字のcenterに代入
            Zoom *= e.Delta > 0 ? 2f : 0.5f;
        }
    }

    private Point justBeforePoint;

    private void pictureBox_MouseDown(object sender, MouseEventArgs e)
    {
        pictureBox.Focus();
        justBeforePoint = e.Location; // 261124Cl 追加: パンの起点は押下を外側 (MouseDown2) が使っても更新する。更新しないと、使われた押下のあとのドラッグで、前の押下の位置からの差だけ画像が跳んでいた

        if (MouseDown2 != null && MouseDown2(this, e, ConvertToSrcPt(e.Location)))
            return;

        if (e.Button == MouseButtons.Right && e.Clicks == 1 && MouseScaling)
        {
            MouseRangeMode = true;
            mouseRangeStart = e.Location;
        }
        else if (e.Button == MouseButtons.Right && e.Clicks == 2 && MouseScaling)
        {
            _Center = ConvertToSrcPt(e.Location);//イベントを起こさないように小文字のcenterに代入
            //Zoom *= 0.5f; // 261124Cl 変更前
            Zoom /= (float)GraphicsBox.ClickZoomOutFactor; // 261124Cl 変更 (ReciPro 作者の決定): 右クリックの縮小率を ReciPro の全表示で 1/1.2 に揃える
        }
        else if ((e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle) && e.Clicks == 1)
        {
            justBeforePoint = e.Location;
        }
    }


    private bool manualSpotMode = false;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool ManualSpotMode
    {
        set { manualSpotMode = value; if (manualSpotMode) MouseRangeMode = false; }
        get { return manualSpotMode; }
    }

    public bool MouseRangeMode = false;
    private Point mouseRangeStart, mouseRangeEnd;

    private void pictureBox_MouseMove(object sender, MouseEventArgs e)
    {
        if (MouseMove2 != null && MouseMove2(this, e, ConvertToSrcPt(e.Location)))
            return;

        if (MouseRangeMode)
        {
            //mouseRangeEnd = e.Location; // 261111Cl 変更前
            //pictureBox.Refresh(); // 261111Cl 変更前: マウス移動ごとに画像全体を同期で再描画していた
            // 261111Cl 変更: 前回と今回のラバーバンドを含む範囲だけ再描画を予約する (前回の枠を消すため両方を含める。線幅と AntiAlias のにじみの分だけ広げる)
            var oldRect = Rectangle.FromLTRB(Math.Min(mouseRangeStart.X, mouseRangeEnd.X), Math.Min(mouseRangeStart.Y, mouseRangeEnd.Y), Math.Max(mouseRangeStart.X, mouseRangeEnd.X), Math.Max(mouseRangeStart.Y, mouseRangeEnd.Y)); // 261111Cl 追加
            mouseRangeEnd = e.Location; // 261111Cl
            var newRect = Rectangle.FromLTRB(Math.Min(mouseRangeStart.X, mouseRangeEnd.X), Math.Min(mouseRangeStart.Y, mouseRangeEnd.Y), Math.Max(mouseRangeStart.X, mouseRangeEnd.X), Math.Max(mouseRangeStart.Y, mouseRangeEnd.Y)); // 261111Cl 追加
            var dirty = Rectangle.Union(oldRect, newRect); // 261111Cl 追加
            dirty.Inflate(3, 3); // 261111Cl 追加
            pictureBox.Invalidate(dirty); // 261111Cl 追加
        }
        else if ((e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle) && MouseTranslation && justBeforePoint != e.Location)
        {
            //Center = new PointD(Center.X + (justBeforePoint.X - e.Location.X) / Zoom, Center.Y + (justBeforePoint.Y - e.Location.Y) / Zoom); // 261111Cl 変更前
            deferRefreshWhilePanning = true; // 261111Cl 追加: パン中は再描画を予約だけにする (drawPictureBox 参照)
            try { Center = new PointD(Center.X + (justBeforePoint.X - e.Location.X) / Zoom, Center.Y + (justBeforePoint.Y - e.Location.Y) / Zoom); } // 261111Cl
            finally { deferRefreshWhilePanning = false; } // 261111Cl 追加
            justBeforePoint = e.Location;
        }
    }

    private void pictureBox_MouseUp(object sender, MouseEventArgs e)
    {
        if (MouseUp2 != null && MouseUp2(this, e, ConvertToSrcPt(e.Location)))
            return;

        if (MouseRangeMode && MouseScaling)
        {
            MouseRangeMode = false;
            mouseRangeEnd = e.Location;
            if ((Control.ModifierKeys & Keys.Control) != Keys.Control)//CTRLキーが押されていない場合
            {
                if (Math.Abs(mouseRangeStart.X - mouseRangeEnd.X) < 3 && Math.Abs(mouseRangeStart.Y - mouseRangeEnd.Y) < 3)
                {//縮小モード
                    PointD start = ConvertToSrcPt(mouseRangeStart);
                    PointD end = ConvertToSrcPt(mouseRangeEnd);
                    _Center = new PointD((start.X + end.X) / 2.0, (start.Y + end.Y) / 2.0);//イベントを起こさないように小文字のcenterに代入
                    //Zoom *= 0.5f; // 261124Cl 変更前
                    Zoom /= (float)GraphicsBox.ClickZoomOutFactor; // 261124Cl 変更 (ReciPro 作者の決定): 右クリックの縮小率を 1/1.2 に揃える
                }
                else if (Math.Abs(mouseRangeStart.X - mouseRangeEnd.X) > 10 && Math.Abs(mouseRangeStart.Y - mouseRangeEnd.Y) > 10)
                {//拡大モード
                    PointD start = ConvertToSrcPt(mouseRangeStart);
                    PointD end = ConvertToSrcPt(mouseRangeEnd);
                    _Center = new PointD((start.X + end.X) / 2.0, (start.Y + end.Y) / 2.0 + 0.5);//イベントを起こさないように小文字のcenterに代入
                    Zoom = ((float)pictureBox.Width / Math.Abs(start.X - end.X) + (float)pictureBox.Height / Math.Abs(start.Y - end.Y)) / 2.0f;
                }
                else
                    pictureBox.Refresh();
                return;
            }
            else//コントロールキーが押されていた場合
            {
                ShowAreaRectangle = false;
                if (Math.Abs(mouseRangeStart.X - mouseRangeEnd.X) > 10 && Math.Abs(mouseRangeStart.Y - mouseRangeEnd.Y) > 10)
                {
                    ShowAreaRectangle = true;
                    var start = ConvertToSrcPt(mouseRangeStart);
                    var end = ConvertToSrcPt(mouseRangeEnd);
                    AreaRectangle = new RectangleD(start, end);
                    MouseUp2?.Invoke(this, e, ConvertToSrcPt(e.Location));
                }
                pictureBox.Refresh();
                return;
            }
        }
    }

    private void pictureBox_MouseLeave(object sender, EventArgs e)
    {
        //drawPictureBox();
    }

    #endregion

    /// <summary>PictureBoxのPaintイベント</summary>
    public event PaintEventHandler Paint2;
    private void pictureBox_Paint(object sender, PaintEventArgs e)
    {
        Paint2?.Invoke(this, e);
        var g = e.Graphics;

        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (MouseRangeMode)
        {
            using var pen = new Pen((ModifierKeys & Keys.Control) == Keys.Control ? Color.Yellow : Color.Pink); // (260322Ch) disposable Pen を Paint スコープ内で閉じる
            pen.DashStyle = DashStyle.Dash;
            g.DrawRectangle(pen, Math.Min(mouseRangeStart.X, mouseRangeEnd.X), Math.Min(mouseRangeStart.Y, mouseRangeEnd.Y),
                Math.Abs(mouseRangeStart.X - mouseRangeEnd.X), Math.Abs(mouseRangeStart.Y - mouseRangeEnd.Y));
        }
        if (showFocusRectangle)
        {
            using Brush b = new HatchBrush(HatchStyle.Percent10, Color.Green, Color.Transparent);
            g.FillRectangle(b, pictureBox.ClientRectangle);
        }
        if (ShowAreaRectangle)
        {
            using var pen = new Pen(Color.Yellow);
            var rect = ConvertToClientRect(areaRentagle).ToRectangleF();
            g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
        }

        //drawSymbols(e)
        if (!DesignMode)
        {
            #region 261111Cl 変更前: Paint のたびに FontFamily を、記号ごとに Brush 2 個と Pen 2 個を作っていた
            //using var symbolFontFamily = new FontFamily(SymbolFontName); // (260322Ch) symbol label 用 FontFamily を Paint ごとに再利用する
            //if (Symbols != null)
            //    foreach (var s in Symbols)
            //    {
            //        if (s.SymbolVisible)
            //        {
            //            if (s.Shape == SymbolShape.Cross || s.Shape == SymbolShape.CircleAndCross)
            //            {
            //                using var brush1 = new SolidBrush(s.CrossColor1);
            //                using var brush2 = new SolidBrush(s.CrossColor2);
            //                using Pen pen1 = new(brush1), pen2 = new(brush2);
            //                pen1.Width = pen2.Width = s.Bold ? 2f : 1f;
            //                var pt = ConvertToClientPt(s.CrossPosition).ToPointF();
            //                if (IsPointInExtendedClientArea(pt))
            //                {
            //                    g.DrawLine(pen2, new PointF(pt.X - s.CrossSize + 1, pt.Y - s.CrossSize - 1), new PointF(pt.X + s.CrossSize + 1, pt.Y + s.CrossSize - 1));
            //                    g.DrawLine(pen2, new PointF(pt.X - s.CrossSize - 1, pt.Y - s.CrossSize + 1), new PointF(pt.X + s.CrossSize - 1, pt.Y + s.CrossSize + 1));
            //                    g.DrawLine(pen2, new PointF(pt.X + s.CrossSize - 1, pt.Y - s.CrossSize - 1), new PointF(pt.X - s.CrossSize - 1, pt.Y + s.CrossSize - 1));
            //                    g.DrawLine(pen2, new PointF(pt.X + s.CrossSize + 1, pt.Y - s.CrossSize + 1), new PointF(pt.X - s.CrossSize + 1, pt.Y + s.CrossSize + 1));
            //
            //                    g.DrawLine(pen1, new PointF(pt.X - s.CrossSize, pt.Y - s.CrossSize), new PointF(pt.X + s.CrossSize, pt.Y + s.CrossSize));
            //                    g.DrawLine(pen1, new PointF(pt.X + s.CrossSize, pt.Y - s.CrossSize), new PointF(pt.X - s.CrossSize, pt.Y + s.CrossSize));
            //                    pen1.Width = pen2.Width = 1f;
            //                    if (s.LabelVisible)
            //                    {
            //                        using var gp = new GraphicsPath();
            //                        gp.AddString(s.Label, symbolFontFamily, (int)FontStyle.Bold, s.Bold ? 18f : 16f, new PointF(pt.X + 5, pt.Y + 5), StringFormat.GenericDefault);
            //
            //                        if (s.Bold)
            //                        {
            //                            g.FillPath(brush2, gp);
            //                            g.DrawPath(pen1, gp);
            //                        }
            //                        else
            //                        {
            //                            g.FillPath(brush1, gp);
            //                            g.DrawPath(pen2, gp);
            //                        }
            //                    }
            //                }
            //            }
            //            if (s.Shape == SymbolShape.Circle || s.Shape == SymbolShape.CircleAndCross)
            //            {
            //                using var pen1 = new Pen(Color.FromArgb(128, s.CircleColor)) { Width = s.Bold ? 2f : 1f };
            //
            //                var pt = ConvertToClientPt(s.CircleCenter).ToPointF();
            //                if (IsPointInExtendedClientArea(pt))
            //                {
            //                    var rect = ConvertToClientRect(new RectangleD(s.CircleCenter.X - s.CircleRadius, s.CircleCenter.Y - s.CircleRadius, s.CircleRadius * 2, s.CircleRadius * 2)).ToRectangleF();
            //                    g.DrawEllipse(pen1, rect);
            //                }
            //            }
            //            if (s.Shape == SymbolShape.Line)
            //            {
            //                using var pen1 = new Pen(Color.FromArgb(128, s.LineColor)) { Width = 2f };
            //                var pt1 = ConvertToClientPt(s.LinePosition1).ToPointF();
            //                var pt2 = ConvertToClientPt(s.LinePosition2).ToPointF();
            //                if (IsPointInExtendedClientArea(pt1))
            //                {
            //                    g.DrawLine(pen1, pt1, pt2);
            //                }
            //            }
            //        }
            //    }
            #endregion
            // 261111Cl 変更: FontFamily は static に 1 つ (SymbolFontFamily)。Brush/Pen は、この Paint の中で色 (と線幅) が同じものを使い回し、最後にまとめて破棄する。
            //  描く内容・順序・色・線幅は従来と同じ (Pen(SolidBrush) と Pen(Color) はどちらも単色のペン)。点が描画範囲外の記号では作らない。
            var symbolFontFamily = SymbolFontFamily; // 261111Cl
            Dictionary<int, SolidBrush> brushCache = null; // 261111Cl 追加
            Dictionary<(int Argb, float Width), Pen> penCache = null; // 261111Cl 追加
            SolidBrush brushOf(Color c) // 261111Cl 追加
            {
                brushCache ??= [];
                if (!brushCache.TryGetValue(c.ToArgb(), out var b))
                    brushCache[c.ToArgb()] = b = new SolidBrush(c);
                return b;
            }
            Pen penOf(Color c, float width) // 261111Cl 追加
            {
                penCache ??= [];
                if (!penCache.TryGetValue((c.ToArgb(), width), out var pen))
                    penCache[(c.ToArgb(), width)] = pen = new Pen(c, width);
                return pen;
            }
            try // 261111Cl 追加
            {
            if (Symbols != null)
                foreach (var s in Symbols)
                {
                    if (s.SymbolVisible)
                    {
                        if (s.Shape == SymbolShape.Cross || s.Shape == SymbolShape.CircleAndCross)
                        {
                            var pt = ConvertToClientPt(s.CrossPosition).ToPointF();
                            if (IsPointInExtendedClientArea(pt))
                            {
                                Pen pen1 = penOf(s.CrossColor1, s.Bold ? 2f : 1f), pen2 = penOf(s.CrossColor2, s.Bold ? 2f : 1f);
                                g.DrawLine(pen2, new PointF(pt.X - s.CrossSize + 1, pt.Y - s.CrossSize - 1), new PointF(pt.X + s.CrossSize + 1, pt.Y + s.CrossSize - 1));
                                g.DrawLine(pen2, new PointF(pt.X - s.CrossSize - 1, pt.Y - s.CrossSize + 1), new PointF(pt.X + s.CrossSize - 1, pt.Y + s.CrossSize + 1));
                                g.DrawLine(pen2, new PointF(pt.X + s.CrossSize - 1, pt.Y - s.CrossSize - 1), new PointF(pt.X - s.CrossSize - 1, pt.Y + s.CrossSize - 1));
                                g.DrawLine(pen2, new PointF(pt.X + s.CrossSize + 1, pt.Y - s.CrossSize + 1), new PointF(pt.X - s.CrossSize + 1, pt.Y + s.CrossSize + 1));

                                g.DrawLine(pen1, new PointF(pt.X - s.CrossSize, pt.Y - s.CrossSize), new PointF(pt.X + s.CrossSize, pt.Y + s.CrossSize));
                                g.DrawLine(pen1, new PointF(pt.X + s.CrossSize, pt.Y - s.CrossSize), new PointF(pt.X - s.CrossSize, pt.Y + s.CrossSize));
                                if (s.LabelVisible)
                                {
                                    using var gp = new GraphicsPath();
                                    gp.AddString(s.Label, symbolFontFamily, (int)FontStyle.Bold, s.Bold ? 18f : 16f, new PointF(pt.X + 5, pt.Y + 5), StringFormat.GenericDefault);

                                    //ラベルの縁取りは線幅 1 (従来は pen1/pen2 の Width を 1 に戻してから描いていた)
                                    if (s.Bold)
                                    {
                                        g.FillPath(brushOf(s.CrossColor2), gp);
                                        g.DrawPath(penOf(s.CrossColor1, 1f), gp);
                                    }
                                    else
                                    {
                                        g.FillPath(brushOf(s.CrossColor1), gp);
                                        g.DrawPath(penOf(s.CrossColor2, 1f), gp);
                                    }
                                }
                            }
                        }
                        if (s.Shape == SymbolShape.Circle || s.Shape == SymbolShape.CircleAndCross)
                        {
                            var pt = ConvertToClientPt(s.CircleCenter).ToPointF();
                            if (IsPointInExtendedClientArea(pt))
                            {
                                var rect = ConvertToClientRect(new RectangleD(s.CircleCenter.X - s.CircleRadius, s.CircleCenter.Y - s.CircleRadius, s.CircleRadius * 2, s.CircleRadius * 2)).ToRectangleF();
                                g.DrawEllipse(penOf(Color.FromArgb(128, s.CircleColor), s.Bold ? 2f : 1f), rect);
                            }
                        }
                        if (s.Shape == SymbolShape.Line)
                        {
                            var pt1 = ConvertToClientPt(s.LinePosition1).ToPointF();
                            var pt2 = ConvertToClientPt(s.LinePosition2).ToPointF();
                            if (IsPointInExtendedClientArea(pt1))
                            {
                                g.DrawLine(penOf(Color.FromArgb(128, s.LineColor), 2f), pt1, pt2);
                            }
                        }
                    }
                }
            } // 261111Cl 追加
            finally // 261111Cl 追加
            {
                if (brushCache != null) foreach (var b in brushCache.Values) b.Dispose();
                if (penCache != null) foreach (var pen in penCache.Values) pen.Dispose();
            }

            //if (TitleVisible) // 260813Cl 旧: Title 未設定 (Font=null) のまま TitleVisible だけ true だと Paint で NullReferenceException (SpotID v2 で Show zone axis が復元 checked のとき、画像読込直後〜Identify 前に発生)
            if (TitleVisible && Title.Font != null) // 260813Cl
            {
                var ff = Title.Font.FontFamily;
                using var gp = new GraphicsPath();
                gp.AddString(Title.Text, ff, (int)FontStyle.Bold, Title.Font.Size, new PointF(0, 0), StringFormat.GenericDefault);

                using var brush = new SolidBrush(Title.Color1);
                using var pen = new Pen(Title.Color2, 1f);
                g.FillPath(brush, gp);
                g.DrawPath(pen, gp);


                //g.DrawString(Title.Text, Title.Font, Title.Brush, new Point(0, 0));

            }
        }
        /*
                    if (ShowSpots1)
                        drawSpots(e, Spots1, Spots1Label,Brushes.Pink, Brushes.DarkRed, ShowSpots1Label, EmphasizeNumberOfSpots1);

                    if (ShowSpots2)
                        drawSpots(e, Spots2, Spots2Label, Brushes.LightBlue, Brushes.DarkBlue, ShowSpots2Label, EmphasizeNumberOfSpots2);

                    if (ShowSpots3)
                        drawSpots(e, Spots3, Spots3Label, Brushes.LightGreen, Brushes.DarkGreen, ShowSpots3Label, EmphasizeNumberOfSpots3);
          */

    }

    // 260717Cl: drawSymbols は private かつ生きた呼び出しゼロ (693 行の「//drawSymbols(e)」はシグネチャも不一致) のデッドコードだったため無効化。
//    private void drawSymbols(PaintEventArgs e, List<PointD> spot, List<string> spotLabel, Brush brush1, Brush brush2, bool showLabel, int? emphasizeNum)
//    {
//        using var ff = new FontFamily(SymbolFontName); // (260322Ch) 旧 helper も同じ FontFamily 共通定数を使う
//        using Pen pen1 = new(brush1), pen2 = new(brush2);
//        if (spot != null && spot.Count > 0)
//            for (int i = 0; i < spot.Count; i++)
//            {
//                pen1.Width = pen2.Width = i == emphasizeNum ? 2f : 1f;
//
//                PointF pt = ConvertToClientPt(spot[i]).ToPointF();
//
//                e.Graphics.DrawLine(pen2, new PointF(pt.X - 4, pt.Y - 6), new PointF(pt.X + 6, pt.Y + 4));
//                e.Graphics.DrawLine(pen2, new PointF(pt.X - 6, pt.Y - 4), new PointF(pt.X + 4, pt.Y + 6));
//                e.Graphics.DrawLine(pen2, new PointF(pt.X + 4, pt.Y - 6), new PointF(pt.X - 6, pt.Y + 4));
//                e.Graphics.DrawLine(pen2, new PointF(pt.X + 6, pt.Y - 4), new PointF(pt.X - 4, pt.Y + 6));
//
//                e.Graphics.DrawLine(pen1, new PointF(pt.X - 5, pt.Y - 5), new PointF(pt.X + 5, pt.Y + 5));
//                e.Graphics.DrawLine(pen1, new PointF(pt.X + 5, pt.Y - 5), new PointF(pt.X - 5, pt.Y + 5));
//                pen1.Width = pen2.Width = 1f;
//                if (showLabel)
//                {
//                    using var gp = new GraphicsPath();
//                    string label = spotLabel == null || spotLabel.Count != spot.Count ? i.ToString("000") : spotLabel[i];
//                    gp.AddString(label, ff, (int)FontStyle.Bold, i == emphasizeNum ? 18f : 16f, new PointF(pt.X + 5, pt.Y + 5), StringFormat.GenericDefault);
//
//                    if (i == emphasizeNum)
//                    {
//                        e.Graphics.FillPath(brush2, gp);
//                        e.Graphics.DrawPath(pen1, gp);
//                    }
//                    else
//                    {
//                        e.Graphics.FillPath(brush1, gp);
//                        e.Graphics.DrawPath(pen2, gp);
//                    }
//                }
//            }
//    }

    /// /// <summary>コントロール全体のペイントイベント</summary>
    public event PaintEventHandler PaintControl;

    private void ScalablePictureBox_Paint(object sender, PaintEventArgs e) => PaintControl?.Invoke(sender, e);

    /// <summary>コントロール全体がリサイズされたとき</summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void ScalablePictureBox_Resize(object sender, EventArgs e)
    {
        if (PseudoBitmap != null)//イメージが存在するときは
        {
            ResetMinimumZoomValue();
            if (Zoom < minZoom)
                Zoom = minZoom;
            setControlLayout();
            drawPictureBox();
        }
    }

    public void ResetMinimumZoomValue()
    {
        minZoom = Math.Min((double)(this.ClientSize.Width - 1) / PseudoBitmap.Width, (double)(this.ClientSize.Height - 1) / PseudoBitmap.Height);
    }

    #region イベント

    /// <summary>マウスイベント用のデリゲート</summary>
    /// <param name="sender">sender</param>
    /// <param name="e">e</param>
    /// <param name="pt">ソース画像座標</param>
    /// <returns>その後のイベントをキャンセルする場合: true</returns>
    public delegate bool MouseEvent(object sender, MouseEventArgs e, PointD pt);

    public event MouseEvent MouseMove2;

    public event MouseEvent MouseUp2;

    public event MouseEvent MouseDown2;

    public event MouseEvent MouseWheel2;

    public delegate void DrawEvent();

    public event DrawEvent Draw;

    public delegate void DrawingAreaChangedEvent(object sender, double zoom, PointD center);

    public event DrawingAreaChangedEvent DrawingAreaChanged;

    #endregion イベント

    /// <summary>初期化直後、画面リサイズ後、Zoom変更後にPictureBox,ScrollBarコントロールなどを適切に配置するメソッド</summary>
    private void setControlLayout()
    {
        hScrollBar.Location = new Point(0, this.ClientSize.Height - hScrollBar.Height);
        hScrollBar.Size = new Size(this.ClientSize.Width - vScrollBar.Width, hScrollBar.Height);

        vScrollBar.Location = new Point(this.ClientSize.Width - vScrollBar.Width, 0);
        vScrollBar.Size = new Size(vScrollBar.Width, this.ClientSize.Height - hScrollBar.Height);

        if (this.ClientSize.Width <= 0 || this.ClientSize.Height <= 0) return;
        //クライアントサイズ内に収まる時
        if (this.ClientSize.Width >= PseudoBitmap.Width * _Zoom && this.ClientSize.Height >= PseudoBitmap.Height * _Zoom)
        {
            hScrollBarVisible = vScrollBarVisible = false;
            pictureBox.Location = new Point((int)((this.ClientSize.Width - PseudoBitmap.Width * _Zoom) / 2.0), (int)((this.ClientSize.Height - PseudoBitmap.Height * _Zoom) / 2.0));
            pictureBox.Width = (int)(PseudoBitmap.Width * _Zoom);
            pictureBox.Height = (int)(PseudoBitmap.Height * _Zoom);
        }
        //横スクロールだけ出すとき
        else if (this.ClientSize.Width <= PseudoBitmap.Width * _Zoom && this.ClientSize.Height - hScrollBar.Height > PseudoBitmap.Height * _Zoom)
        {
            hScrollBarVisible = true;
            vScrollBarVisible = false;

            pictureBox.Location = new Point(0, (int)((this.ClientSize.Height - hScrollBar.Height - PseudoBitmap.Height * _Zoom) / 2.0 + 0.5));
            pictureBox.Width = this.ClientSize.Width;
            pictureBox.Height = (int)(PseudoBitmap.Height * _Zoom + 0.5);

            hScrollBar.LargeChange = (int)(this.ClientSize.Width / _Zoom + 0.5);//移動量
            hScrollBar.Maximum = (int)(PseudoBitmap.Width - this.ClientSize.Width / 2.0 / _Zoom + 0.5) + hScrollBar.LargeChange;//center.Xの上限値
            hScrollBar.Minimum = (int)(this.ClientSize.Width / 2.0 / _Zoom + 0.5);//center.Xの下限値
        }
        //縦スクロールだけ出すとき
        else if (this.ClientSize.Width - vScrollBar.Width > PseudoBitmap.Width * _Zoom && this.ClientSize.Height <= PseudoBitmap.Height * _Zoom)
        {
            hScrollBarVisible = false;
            vScrollBarVisible = true;

            pictureBox.Location = new Point((int)((this.ClientSize.Width - vScrollBar.Width - PseudoBitmap.Width * _Zoom) / 2.0), 0);
            pictureBox.Width = (int)(PseudoBitmap.Width * _Zoom);
            pictureBox.Height = this.Height;

            vScrollBar.LargeChange = (int)(this.ClientSize.Height / _Zoom + 0.5);
            vScrollBar.Maximum = (int)(PseudoBitmap.Height - this.ClientSize.Height / 2.0 / _Zoom + 0.5) + vScrollBar.LargeChange;
            vScrollBar.Minimum = (int)(this.Height / 2.0 / _Zoom + 0.5);
        }
        //両方のスクロールを出さなければいけないとき
        else
        {
            hScrollBarVisible = vScrollBarVisible = true;

            pictureBox.Location = new Point(0, 0);
            pictureBox.Width = this.ClientSize.Width - vScrollBar.Width;
            pictureBox.Height = this.ClientSize.Height - hScrollBar.Height;

            int hLargeChange = (int)((this.ClientSize.Width - vScrollBar.Width) / _Zoom + 0.5);

            hScrollBar.Maximum = (int)(PseudoBitmap.Width - (this.ClientSize.Width - vScrollBar.Width) / 2.0 / _Zoom + 0.5) + hLargeChange - 1;//center.Xの上限値
            hScrollBar.Minimum = (int)((this.ClientSize.Width - vScrollBar.Width) / 2.0 / _Zoom);//center.Xの下限値
            if (hLargeChange > 0)
                hScrollBar.LargeChange = hLargeChange;//移動量

            int vLargeChange = (int)((this.ClientSize.Height - hScrollBar.Height) / _Zoom + 0.5);
            vScrollBar.Maximum = (int)(PseudoBitmap.Height - (this.ClientSize.Height - hScrollBar.Height) / 2.0 / _Zoom + 0.5) + vLargeChange - 1;
            vScrollBar.Minimum = (int)((this.ClientSize.Height - hScrollBar.Height) / 2.0 / _Zoom);
            if (vLargeChange > 0)
                vScrollBar.LargeChange = vLargeChange;
        }
    }

    private bool skipScrollBarEvent = false;

    private void vScrollBar_ValueChanged(object sender, EventArgs e)
    {
        if (skipScrollBarEvent) return;
        if (_Center.Y != vScrollBar.Value)
        {
            if (!VerticalFlip)
                Center = new PointD(_Center.X, vScrollBar.Value);
            else
                Center = new PointD(_Center.X, vScrollBar.Maximum - vScrollBar.Minimum - vScrollBar.Value);
        }
    }

    private void hScrollBar_ValueChanged(object sender, EventArgs e)
    {
        if (skipScrollBarEvent) return;
        if (_Center.X != hScrollBar.Value)
        {
            if (!HorizontalFlip)
                Center = new PointD(hScrollBar.Value, _Center.Y);
            else
                Center = new PointD(hScrollBar.Maximum - hScrollBar.Minimum - hScrollBar.Value, _Center.Y);
        }
    }

    private void SpecialPictureBox_MouseDown(object sender, MouseEventArgs e)
    {
        //範囲外をクリックされると最低倍率に戻す
        Zoom = minZoom;
    }

    #region 座標変換関連

    /// <summary>クライアントのPointをソースのPointに変換</summary>
    /// <param name="clientPt"></param>
    /// <returns></returns>
    public PointD ConvertToSrcPt(Point clientPt)
    { return ConvertToSrcPt(new PointD(clientPt.X, clientPt.Y)); }

    /// <summary>クライアントのPointDをソースのPointDに変換</summary>
    /// <param name="clientPt"></param>
    /// <returns></returns>
    public PointD ConvertToSrcPt(PointD clientPt)
    {
        double x, y;
        if (!HorizontalFlip)
            x = (clientPt.X - pictureBox.ClientSize.Width / 2.0) / _Zoom + _Center.X;
        else
            x = -(clientPt.X - pictureBox.ClientSize.Width / 2.0) / _Zoom + _Center.X;

        if (!VerticalFlip)
            y = (clientPt.Y - pictureBox.ClientSize.Height / 2.0) / _Zoom + _Center.Y;
        else
            y = -(clientPt.Y - pictureBox.ClientSize.Height / 2.0) / _Zoom + _Center.Y;

        return new PointD(x, y);
    }

    /// <summary>クライアントのRectangleをSrcのRectangleに変換</summary>
    /// <param name="clientRect"></param>
    /// <returns></returns>
    public RectangleD ConvertToSrcRect(Rectangle clientRect)
    { return ConvertToSrcRect(new RectangleD(clientRect.X, clientRect.Y, clientRect.Width, clientRect.Height)); }

    /// <summary>クライアントのRectangleDをSrcのRectangleDに変換</summary>
    /// <param name="clientRect"></param>
    /// <returns></returns>
    public RectangleD ConvertToSrcRect(RectangleD clientRect)
    {
        PointD ul = ConvertToSrcPt(new PointD(clientRect.X, clientRect.Y));
        PointD lr = ConvertToSrcPt(new PointD(clientRect.X + clientRect.Width, clientRect.Y + clientRect.Height));
        return new RectangleD(ul, new SizeD(lr.X - ul.X, lr.Y - ul.Y));
    }

    /// <summary>ソースのPointDをクライアントのPointDに変換</summary>
    /// <param name="srcPt"></param>
    /// <returns></returns>
    public PointD ConvertToClientPt(PointD srcPt)
    {
        return new PointD(((srcPt.X - _Center.X) * Zoom + pictureBox.ClientSize.Width / 2.0f), ((srcPt.Y - _Center.Y) * Zoom + pictureBox.ClientSize.Height / 2.0f));
    }

    /// <summary>ソースのRectangleDをクライアントのRectangleDに変換</summary>
    /// <param name="srcRect"></param>
    /// <returns></returns>
    public RectangleD ConvertToClientRect(RectangleD srcRect)
    {
        PointD ul = ConvertToClientPt(new PointD(srcRect.X, srcRect.Y));
        PointD lr = ConvertToClientPt(new PointD(srcRect.X + srcRect.Width, srcRect.Y + srcRect.Height));
        return new RectangleD(ul, new SizeD(lr.X - ul.X, lr.Y - ul.Y));
    }

    #endregion 座標変換関連

    private void vScrollBar_VisibleChanged(object sender, EventArgs e)
    {
    }

    /// <summary>現在表示している画像をBitmapクラスで返す</summary>
    /// <returns></returns>
    public Bitmap GetBitmapImage()
    {
        return CreateSnapshotBitmap(); // (260322Ch) 画面 export 用の bitmap 生成を共通 helper へ集約する
    }

    public void SaveAsPNG()
    {
        using var dlg = new SaveFileDialog() { Filter = "*.png|*.png" };
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            using var bmp = GetBitmapImage();
            bmp.Save(dlg.FileName); // (260322Ch) 保存専用の bitmap は即座に破棄する
        }
    }

    public void CopyAsBitmap()
    {
        //Clipboard.SetDataObject(GetBitmapImage(), true); // 261111Cl 変更前: Bitmap を破棄していなかった
        using var bmp = GetBitmapImage(); // 261111Cl 変更
        Clipboard.SetImage(bmp); // 261111Cl 変更: copy:true で書き写すので直後に破棄してよい
    }

    public void SaveAsMetafile() => metafile(true);

    public void CopyAsMetafile() => metafile(false);

    private void metafile(bool save)
    {
        using Graphics grfx = CreateGraphics();
        IntPtr ipHdc = grfx.GetHdc();
        using MemoryStream ms = new();
        using Metafile mf = new(ms, ipHdc, EmfType.EmfPlusDual);
        grfx.ReleaseHdc(ipHdc);
        using (var g = Graphics.FromImage(mf))
        {
            var width = Math.Max(1, pictureBox.ClientSize.Width);
            var height = Math.Max(1, pictureBox.ClientSize.Height);
            g.Clear(pictureBox.BackColor); // (260322Ch) export 先でも背景を画面表示に合わせる

            if (GetCurrentPictureImage() is Image image)
                g.DrawImage(image, new Rectangle(0, 0, width, height));

            PaintPictureBoxOverlay(g); // (260322Ch) metafile export も bitmap export と同じ overlay 経路へ揃える
        }

        if (save)
        {
            using SaveFileDialog dlg = new() { Filter = "*.emf|*.emf" };
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                using FileStream fsm = new(dlg.FileName, FileMode.Create, FileAccess.Write);
                fsm.Write(ms.GetBuffer(), 0, (int)ms.Length);
            }
        }
        else
            ClipboardMetafileHelper.PutEnhMetafileOnClipboard(this.Handle, mf);
    }

    //このコントロールがフォーカスを浴びた時の処理
    private void ScalablePictureBox_Enter(object sender, EventArgs e)
    {
        if (FocusEventEnabled)
            ShowRimRentangle = true;
    }

    private void ScalablePictureBox_Leave(object sender, EventArgs e)
    {
        if (FocusEventEnabled)
            ShowRimRentangle = false;
    }
}

