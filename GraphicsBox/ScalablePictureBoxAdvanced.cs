using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Crystallography.Controls;

[Serializable]
[ToolboxItem(true)] // 260605Cl 追加: 基底 UserControlBase の [ToolboxItem(false)] 継承を打ち消しデザイナのツールボックスに表示
public partial class ScalablePictureBoxAdvanced : UserControlBase
{
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool SkipDrawing { get => scalablePictureBox.SkipDrawing; set => scalablePictureBox.SkipDrawing = value; }

    public ScalablePictureBoxAdvanced()
    {

        InitializeComponent();

        graphControl.VerticalLines = [new(0, 0), new(0, 0)]; // 260717Cl: collection expression 化
        comboBoxGradient.SelectedIndex = 0;
        comboBoxScale1.SelectedIndex = 1;
        comboBoxScale2.SelectedIndex = 0;
    }

    #region プロパティ

    //260726Cl 追加: 各パネルを「表示するつもりか」を保持する。
    //⚠ Control.Visible は setter が自分のフラグを立てるのに対し、getter は「自分と全祖先が表示されているか」を返す。
    //  そのため子の Visible を直接返すと、このコントロールが非選択のタブページに載っている状態でフォームが再シリアライズ
    //  されたときに、全ての *Visible プロパティが false と読まれ、デザイナが `= false;` を書き込んでしまう
    //  (FormEBSD の MasterPattern 2D で ColorVisible/PolarityVisible/TrackBarVisible などが勝手に消える不具合として発現。
    //   [DefaultValue(true)] のため true 側は書かれず、一度書かれた false だけが残るので設定が戻せなくなっていた)。
    //  意図した状態をここに持ち、getter はこのフィールドを返すことで、祖先の可視状態に依存せず往復できるようにする。
    bool mousePositionLabelVisible = true, magInfoVisible = true, gradientVisible = true, scaleVisible = true,
        colorVisible = true, polarityVisible = true, trackBarVisible = true, frequencyGraphVisible = true,
        imageFilterVisible = true, imageFilterGaussianBlurVisible = true, imageFilterDustAndScratchesVisible = true,
        statusVisible = true;

    // 260717Cl: 基底 UserControlBase.DesignMode と完全に同義の二重定義だったため削除 (ScalablePictureBox 側と同じ整理)。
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

    /// <summary>スクロールバーが表示されているかどうか</summary>
    public bool ScrollBarVisible { get => scalablePictureBox.ScrollBarVisible; }

    /// <summary>スクロールバーをログスケールで動かすかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool LogScaleBar { get => trackBarAdvancedMaximum.LogScrollBar; set => trackBarAdvancedMaximum.LogScrollBar = trackBarAdvancedMinimum.LogScrollBar = value; }

    /// <summary>描画しているソース画像の範囲を取得する (261230Cl 訂正)</summary>
    public RectangleD DrawingArea { get => scalablePictureBox.DrawingArea; }

    /// <summary>マウス位置の情報を表示するかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool MousePositionLabelVisible
    {
        get => mousePositionLabelVisible; //260726Cl: 旧 label.Visible (祖先が隠れていると false を返し、デザイナに false を書かせてしまう)
        set
        {
            mousePositionLabelVisible = value; //260726Cl
            label.Visible = value;
            panelUpper.Visible = value; // 260717Cl: 呼び出し 1 箇所の UpdateUpperPanelVisibility をインライン化 (将来 CopyButtonVisible 復帰時は表示条件を再集約)
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool MagInfoVisible { set { magInfoVisible = value; panelMagInfo.Visible = value; } get => magInfoVisible; } //260726Cl: getter は意図した状態を返す

    ///// <summary>コピーボタンを表示するかどうか (261230Cl 訂正)</summary>
    //public bool CopyButtonVisible
    //{
    //    get => buttonCopyToClipBoard.Visible;
    //    set
    //    {
    //        buttonCopyToClipBoard.Visible = value;
    //        panelUpper.Visible = MousePositionLabelVisible || CopyButtonVisible;
    //    }
    //}

    /// <summary> Polarity, Scale, Colorを表示するかどうか (互換性確保のために残している) </summary>
    //260726Cl 変更: GradiaentVisible / VisibleGradient と同じ flowLayoutPanelGradient.Visible を指す別名が 3 つあり、
    //デザイナが 1 つの状態に対して 3 行を書き出していた (実際に FormEBSD.Designer.cs へ GradiaentVisible と VisibleGradient が
    //揃って書かれていた)。シリアライズ対象は GradiaentVisible の 1 本に絞り、別名は互換のため残すだけにする。
    //旧: [DesignerSerializationVisibility(Visible)][Category("Gradient")][DefaultValue(true)] + flowLayoutPanelGradient 直読み
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    [Browsable(false)]
    public bool ShowGradiaent { get => GradiaentVisible; set => GradiaentVisible = value; }

    [Category("Gradient")]
    /// <summary>Polarity, Scale, Colorを表示するかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool GradiaentVisible { get => gradientVisible; set { gradientVisible = value; flowLayoutPanelGradient.Visible = value; } } //260726Cl

    /// <summary>スケール(Log, Linear) 切り替えコンボボックスを表示するかどうか </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Gradient")]
    [DefaultValue(true)] // 260607Cl
    public bool ScaleVisible { set { scaleVisible = value; flowLayoutPanelScale.Visible = value; } get => scaleVisible; } //260726Cl

    /// <summary>カラー切り替えコンボボックスを表示するかどうか </summary>
    // (260322Ch) WFO1000 対応: WinForms アナライザが、コントロールの public プロパティにデザイナ直列化の方針 (DesignerSerializationVisibility / Browsable / DefaultValue 等) を明示するよう要求するため。〔260726Cl: 元の日本語が文字化けで失われていたので書き直した〕
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Gradient")]
    [DefaultValue(true)] // 260607Cl
    public bool ColorVisible { set { colorVisible = value; flowLayoutPanelColor.Visible = value; } get => colorVisible; } //260726Cl
   
    /// <summary>ネガ/ポジ切り替えコンボボックスを表示するかどうか </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Gradient")]
    [DefaultValue(true)] // 260607Cl
    public bool PolarityVisible { set { polarityVisible = value; flowLayoutPanelPolarity.Visible = value; } get => polarityVisible; } //260726Cl

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool TrackBarVisible { set { trackBarVisible = value; panelTrackBar.Visible = value; } get => trackBarVisible; } //260726Cl

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool FrequencyGraphVisible { set { frequencyGraphVisible = value; graphControl.Visible = value; } get => frequencyGraphVisible; } //260726Cl

    [Category("Image Filter")]
    /// <summary>ImageFilterのパネルを表示するかどうか (261230Cl 訂正)</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool ImageFilterVisible { set { imageFilterVisible = value; flowLayoutPanelImageFilter.Visible = value; } get => imageFilterVisible; } //260726Cl

    [Category("Image Filter")]
    /// <summary>GaussianFilterを有効にするかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool ImageFilter_GaussianBlur { set => checkBoxGaussianBlur.Checked = value; get => checkBoxGaussianBlur.Checked; }

    [Category("Image Filter")]
    /// <summary>GaussianFilterのチェックボックスを表示するかどうか (261230Cl 訂正)</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool ImageFilter_GaussianBlurVisible { set { imageFilterGaussianBlurVisible = value; checkBoxGaussianBlur.Visible = value; } get => imageFilterGaussianBlurVisible; } //260726Cl

    [Category("Image Filter")]
    /// <summary>GaussianFilterの半値全幅 (FWHM、ピクセル単位)。名前は Radius だが半径ではない (261230Cl 訂正)</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(1.0)] // 260607Cl
    public double ImageFilter_GaussianBlurRadius { set => numericBoxGaussianFWHM.Value = value; get => numericBoxGaussianFWHM.Value; }

    [Category("Image Filter")]
    /// <summary>Dust＆Scratchesを有効にするかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool ImageFilter_DustAndScratches { set => checkBoxDustScratches.Checked = value; get => checkBoxDustScratches.Checked; }

    [Category("Image Filter")]
    /// <summary>Dust＆Scratchesのチェックボックスを表示するかどうか (261230Cl 訂正)</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool ImageFilter_DustAndScratchesVisible { set { imageFilterDustAndScratchesVisible = value; checkBoxDustScratches.Visible = value; } get => imageFilterDustAndScratchesVisible; } //260726Cl

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Image Filter")]
    [DefaultValue(1.0)] // 260607Cl
    public double ImageFilter_DustAndScratchesRadius { set => numericBoxDustScratchesRadius.Value = value; get => numericBoxDustScratchesRadius.Value; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Image Filter")]
    [DefaultValue(3.0)] // 260607Cl
    public double ImageFilter_DustAndScratchesThreshold { set => numericBoxDustScratchesThreshold.Value = value; get => numericBoxDustScratchesThreshold.Value; }

    //260726Cl 変更: GradiaentVisible の別名。シリアライズは GradiaentVisible に一本化する (旧: Visible + DefaultValue(true))
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    [Browsable(false)]
    public bool VisibleGradient { set => GradiaentVisible = value; get => GradiaentVisible; }

    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] // 260329Cl 変更: Visible→Hidden+ReadOnly (Designer.csへのシリアライズを抑止。resources.ApplyResources()で設定したSizeを上書きしてしまうため)
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    [Browsable(true)]
    [System.ComponentModel.ReadOnly(true)]
    [Description("現在の画像表示領域サイズ (読み取り専用)。サイズ変更はコントロールのSizeプロパティで行ってください。")]
    public Size PictureSize
    {
        set
        {
            this.Width = value.Width;
            this.Height = (this.Height - scalablePictureBox.Size.Height) + value.Height;
        }
        get => scalablePictureBox.Size;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public PseudoBitmap PseudoBitmap
    {
        set
        {
            scalablePictureBox.PseudoBitmap = value;
            Initialize();
        }
        get => scalablePictureBox.PseudoBitmap;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public (double Zoom, PointD Center) ZoomAndCenter
    {
        set { scalablePictureBox.ZoomAndCenter = value; }
        get { return scalablePictureBox.ZoomAndCenter; }
    }

    /// <summary>ZoomやCenter位置を固定するかどうか</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool FixZoomAndCenter { get => scalablePictureBox.FixZoomAndCenter; set => scalablePictureBox.FixZoomAndCenter = value; }

    /// <summary>新しい画像を設定したとき、現在の強度レンジをその画像のデータ範囲へクランプするかどうか</summary>
    /// <remarks>
    /// true のときは、新しい画像の実データ範囲 <c>[dataMin, dataMax]</c> に合わせて
    /// <c>LowerIntensity</c> / <c>UpperIntensity</c> を調整する。 false のときは、
    /// 既存の <c>LowerIntensity</c> / <c>UpperIntensity</c> を優先して保持し、
    /// それらを含めるように <c>MinimumIntensity</c> / <c>MaximumIntensity</c> を広げる。 // (260322Ch)
    /// </remarks>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Intensity")]
    // public bool ClampIntensityRange { get; set; } = true; // (260322Ch) 旧名
    [DefaultValue(true)] // 260607Cl
    public bool ClampIntensityRangeToNewData { get; set; } = true; // (260322Ch) 既定では従来どおり新しい画像データ範囲へクランプする


    #region  Intensity
  
    private double upperIntensity = 255;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Intensity")]
    [DefaultValue(255.0)] // 260607Cl
    public double UpperIntensity
    {
        set
        {
            if (value > MaximumIntensity)
                value = MaximumIntensity;
            else if (value < LowerIntensity)
                value = LowerIntensity;
            upperIntensity = value;
            trackBarAdvancedMaximum.Value = value;

            UpdateIntensityGraphPosition(isUpper: true, value); // (260322Ch) graph 側の同期処理を共通化する

            PseudoBitmap.MaxValue = value;
            RedrawScalablePictureBox(); // (260322Ch) 再描画経路を一箇所に揃える

            BrightnessAndColorChanged?.Invoke(this, EventArgs.Empty); // (260322Ch) 共通 EventArgs を使う
        }
        get => upperIntensity;
    }

    private double lowerIntensity = 0;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Intensity")]
    [DefaultValue(0.0)] // 260607Cl
    public double LowerIntensity
    {
        set
        {
            if (value > UpperIntensity)
                value = UpperIntensity;
            else if (value < MinimumIntensity)
                value = MinimumIntensity;
            lowerIntensity = value;
            trackBarAdvancedMinimum.Value = value;

            UpdateIntensityGraphPosition(isUpper: false, value); // (260322Ch) lower 側も同じ helper で graph と同期する

            PseudoBitmap.MinValue = value;
            RedrawScalablePictureBox(); // (260322Ch) 再描画経路を一箇所に揃える

            BrightnessAndColorChanged?.Invoke(this, EventArgs.Empty); // (260322Ch) 共通 EventArgs を使う
        }
        get => lowerIntensity;
    }

    //画像中の最大強度
    private double maximumIntensity = 255;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Intensity")]
    [DefaultValue(255.0)] // 260607Cl
    public double MaximumIntensity
    {
        get => maximumIntensity;
        set
        {
            maximumIntensity = value;
            trackBarAdvancedMinimum.Maximum = trackBarAdvancedMaximum.Maximum = maximumIntensity;
        }
    }

    //画像中の最小強度
    private double minimumIntensity = 0;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Intensity")]
    [DefaultValue(0.0)] // 260607Cl
    public double MinimumIntensity
    {
        get => minimumIntensity;
        set
        {
            minimumIntensity = value;
            trackBarAdvancedMinimum.Minimum = trackBarAdvancedMaximum.Minimum = MinimumIntensity;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Intensity")]
    [DefaultValue(0)] // 260607Cl
    public int DecimalPlacesForIntensity { get => trackBarAdvancedMaximum.DecimalPlaces; set => trackBarAdvancedMaximum.DecimalPlaces = trackBarAdvancedMinimum.DecimalPlaces = value; }

    #endregion

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ScalablePictureBox ScalablePictureBox => scalablePictureBox;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<ScalablePictureBox.Symbol> Symbols { get => scalablePictureBox.Symbols; set => scalablePictureBox.Symbols = value; }

    private double progress = 0;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double StatusProgress
    {
        set
        {
            if (progress != value)
            {
                progress = value;
                toolStripProgressBar1.Value = (int)(toolStripProgressBar1.Maximum * value);
                StatusChanged?.Invoke(this, null);
            }
        }
        get => progress;
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string StatusLabel
    {
        set
        {
            if (toolStripStatusLabel1.Text != value)
            {
                toolStripStatusLabel1.Text = value;
                StatusChanged?.Invoke(this, null);
            }
        }
        get => toolStripStatusLabel1.Text;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool StatusVisible { set { statusVisible = value; statusStrip1.Visible = value; } get => statusVisible; } //260726Cl


    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool TitleVisible { get => scalablePictureBox.TitleVisible; set => scalablePictureBox.TitleVisible = value; }
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public (string Text, Font Font, Color Color1, Color Color2) Title { get => scalablePictureBox.Title; set => scalablePictureBox.Title = value; }


    #endregion プロパティ

    // 260717Cl: 1 行・呼び出し 1 箇所のためインライン化して削除。
    //private void UpdateUpperPanelVisibility()
    //{
    //    panelUpper.Visible = MousePositionLabelVisible; // (260322Ch) 現状の表示条件を一箇所へ寄せ、将来 CopyButtonVisible 復帰時も直しやすくする
    //}

    private void UpdateResolutionLabel()
    {
        labelResolution.Text = scalablePictureBox.Zoom.ToString("g4"); // (260322Ch) ズーム表示更新を helper 化する
    }

    private void RedrawScalablePictureBox()
    {
        scalablePictureBox.drawPictureBox(); // (260322Ch) drawPictureBox 呼び出し箇所を共通化する
    }

    private bool InvokeMouseEventHandler(MouseEvent handler, object sender, MouseEventArgs e, PointD pt)
        => handler != null && handler(sender, e, pt); // (260322Ch) 中継イベントの null 判定を共通化する

    private void UpdateIntensityGraphPosition(bool isUpper, double value)
    {
        int index = isUpper
            ? (graphControl.VerticalLines[0].X > graphControl.VerticalLines[1].X ? 0 : 1)
            : (graphControl.VerticalLines[0].X < graphControl.VerticalLines[1].X ? 0 : 1);
        //graphControl.VerticalLines[index].X = value; // 261231Cl 変更前: VerticalLines は写しを返すので、線は動いていなかった
        var lines = graphControl.VerticalLines; // 261231Cl 変更
        lines[index].X = value;
        graphControl.VerticalLines = lines;
        graphControl.Draw(); // (260322Ch) graph の vertical line 再描画を一箇所へ集約する
    }

    private void ApplyScaleSelectionToPseudoBitmap()
    {
        var linear = comboBoxScale1.SelectedIndex == 1;

        // 261230Cl 変更前
        //if (comboBoxScale2.SelectedIndex == 0)//Gray
        //    PseudoBitmap.SetScaleGray(linear);
        //else if (comboBoxScale2.SelectedIndex == 1)//Cold-Warm
        //    PseudoBitmap.SetScaleColdWarm(linear);
        //else if (comboBoxScale2.SelectedIndex == 2)//Spectrum
        //    PseudoBitmap.SetScaleSpectrum(linear);
        //else if (comboBoxScale2.SelectedIndex == 3)//Fire
        //    PseudoBitmap.SetScaleFire(linear);
        switch (comboBoxScale2.SelectedIndex) // 261230Cl 変更
        {
            case 0: PseudoBitmap.SetScaleGray(linear); break;
            case 1: PseudoBitmap.SetScaleColdWarm(linear); break;
            case 2: PseudoBitmap.SetScaleSpectrum(linear); break;
            case 3: PseudoBitmap.SetScaleFire(linear); break;
        }
    }

    private void SyncScaleSelectionFromPseudoBitmap()
    {
        comboBoxGradient.SelectedIndex = PseudoBitmap.IsNegative ? 1 : 0;
        // 261231Cl 変更前: SetScaleGray なども GrayScale を false にするので、一度でも配色を変えると、いつも Cold-warm と表示していた
        //comboBoxScale2.SelectedIndex = PseudoBitmap.GrayScale ? 0 : 1;
        //if (PseudoBitmap.GrayScale)
        //    comboBoxScale1.SelectedIndex = PseudoBitmap.ColorScale == PseudoBitmap.ColorScaleGrayLog ? 0 : 1;
        //else
        //    comboBoxScale1.SelectedIndex = PseudoBitmap.ColorScale == PseudoBitmap.ColorScaleColdWarmLog ? 0 : 1; // (260322Ch) 現状サポートする scale との対応を helper へまとめる
        // 261231Cl 変更: 実際に使っている配色の表で決める
        var scale = PseudoBitmap.ColorScale;
        (comboBoxScale2.SelectedIndex, comboBoxScale1.SelectedIndex) =
            scale == PseudoBitmap.ColorScaleGrayLiner ? (0, 1) : scale == PseudoBitmap.ColorScaleGrayLog ? (0, 0) :
            scale == PseudoBitmap.ColorScaleColdWarmLiner ? (1, 1) : scale == PseudoBitmap.ColorScaleColdWarmLog ? (1, 0) :
            scale == PseudoBitmap.ColorScaleSpectrumLiner ? (2, 1) : scale == PseudoBitmap.ColorScaleSpectrumLog ? (2, 0) :
            scale == PseudoBitmap.ColorScaleFireLiner ? (3, 1) : scale == PseudoBitmap.ColorScaleFireLog ? (3, 0) :
            (PseudoBitmap.GrayScale ? 0 : 1, 1);
    }

    private void ApplyIntensityState(double min, double max, double lower, double upper)
    {
        // MaximumIntensity = max;
        // MinimumIntensity = min;
        // MaximumIntensity = max;
        // UpperIntensity = upper;
        // LowerIntensity = lower;
        // UpperIntensity = upper;
        MaximumIntensity = max;
        MinimumIntensity = min;
        MaximumIntensity = max; // (260322Ch) 旧コードの再代入を helper へ閉じ込め、trackbar/designer 同期の癖を維持する
        UpperIntensity = upper;
        LowerIntensity = lower;
        UpperIntensity = upper;
        if (PseudoBitmap.MaxValue != upper)
            PseudoBitmap.MaxValue = upper;
        if (PseudoBitmap.MinValue != lower)
            PseudoBitmap.MinValue = lower;
    }
    /// <summary>画像更新時に使う intensity 関連 4 値を決める。</summary>
    /// <remarks>
    /// 返り値の <c>Lower</c> / <c>Upper</c> は実際に表示へ使うレンジ、
    /// <c>Minimum</c> / <c>Maximum</c> は trackbar が取り得る許容範囲。
    /// <c>ClampIntensityRangeToNewData</c> が false のときは、新データ範囲より外でも
    /// 既存の表示レンジを維持できるように <c>Minimum</c> / <c>Maximum</c> を広げる。 // (260322Ch)
    /// </remarks>
    private (double Minimum, double Maximum, double Lower, double Upper) ResolveIntensityRangeOnImageUpdate(double dataMin, double dataMax, double requestedLower, double requestedUpper)
    {
        var lower = requestedLower;
        var upper = requestedUpper;

        // if (ClampIntensityRange) // (260322Ch) 旧名
        if (ClampIntensityRangeToNewData)
        {
            // if (upper > dataMax || upper < dataMin || upper < lower)
            //     upper = dataMax;
            if (upper > dataMax || upper < dataMin || upper < lower)
                upper = dataMax; // (260322Ch) 既定では従来どおり新しい画像の上限へ合わせる

            // if (lower < dataMin || lower < dataMin || lower > upper)
            //     lower = dataMin;
            if (lower < dataMin || lower < dataMin || lower > upper)
                lower = dataMin; // (260322Ch) 既定では従来どおり新しい画像の下限へ合わせる

            return (dataMin, dataMax, lower, upper);
        }

        if (upper < lower)
        {
            // upper = dataMax;
            // lower = dataMin;
            (lower, upper) = (Math.Min(lower, upper), Math.Max(lower, upper)); // (260322Ch) クランプ無効時でもレンジの前後関係だけは保つ
        }

        // minimum / maximum は新データ範囲と表示レンジの外側を採用し、
        // lower / upper 自体は既存表示レンジをそのまま維持する。 // (260322Ch)
        return (Math.Min(dataMin, lower), Math.Max(dataMax, upper), lower, upper); // (260322Ch) 現在レンジを維持できるよう trackbar 許容範囲も拡張する
    }

    private void UpdateIntensityGraphBounds(double minimum, double maximum)
    {
        graphControl.MinimalX = Math.Min(graphControl.MinimalX, minimum); // (260322Ch) クランプ無効時は保持レンジも histogram 上に載るようにする
        graphControl.MaximalX = Math.Max(graphControl.MaximalX, maximum);
        graphControl.LowerX = graphControl.MinimalX;
        graphControl.UpperX = graphControl.MaximalX;
    }

    private void UpdateMousePositionInfo(PointD pt)
    {
        if (PseudoBitmap == null)
            return;

        string text = $"X: {(int)pt.X:0000}, Y: {(int)pt.Y}"; // 260717Cl: 連結+ToString を補間文字列へ (生成文字列は同一)
        if (scalablePictureBox.PseudoBitmap.IsSrcGray)
            text += ", Value: " + PseudoBitmap.GetPixelRawValue(pt);
        label.Text = text;
        UpdateResolutionLabel(); // (260322Ch) mouse move と倍率ボタンのズーム表示更新を同じ helper へ寄せる
    }

    #region イベント

    /// <summary>マウスイベント用のデリゲート</summary>
    /// <param name="pt">ソース画像座標</param>
    /// <returns>その後のイベントをキャンセルする場合: true</returns>
    public delegate bool MouseEvent(object sender, MouseEventArgs e, PointD pt);

    public event MouseEvent MouseMove2;

    public event MouseEvent MouseUp2;

    public event MouseEvent MouseDown2;

    public event MouseEvent MouseWheel2;

    /// <summary>マウスが押されたとき。コントロール本体でのその後のイベントをキャンセルする場合、返り値はtrue</summary>
    private bool scalablePictureBox_MouseDown2(object sender, MouseEventArgs e, PointD pt)
    {
        return InvokeMouseEventHandler(MouseDown2, sender, e, pt); // (260322Ch) event 中継の null 判定を helper 化する
    }

    /// <summary>マウスが上がったとき。コントロール本体でのその後のイベントをキャンセルする場合、返り値はtrue</summary>
    private bool scalablePictureBox_MouseUp2(object sender, MouseEventArgs e, PointD pt)
    {
        return InvokeMouseEventHandler(MouseUp2, sender, e, pt); // (260322Ch) event 中継の null 判定を helper 化する
    }

    /// <summary>マウスホイールが回ったとき。コントロール本体でのその後のイベントをキャンセルする場合、返り値はtrue</summary>
    private bool scalablePictureBox_MouseWheel2(object sender, MouseEventArgs e, PointD pt)
    {
        return InvokeMouseEventHandler(MouseWheel2, sender, e, pt); // (260322Ch) event 中継の null 判定を helper 化する
    }

    /// <summary>マウスが動いた時に画面上部にマウス位置、強度を示す。コントロール本体でのその後のイベントをキャンセルする場合、返り値はtrue</summary>
    private bool scalablePictureBox1_MouseMove2(object sender, MouseEventArgs e, PointD pt)
    {
        UpdateMousePositionInfo(pt); // (260322Ch) マウス位置ラベル更新を helper へまとめる
        //scalablePictureBox.Refresh(); // 261111Cl 変更前: ホバーのマウス移動ごとに画像全体を同期で再描画していた。描画内容はマウス位置に依らず (ラバーバンドは内側の ScalablePictureBox が自分で再描画する)、ラベルの更新には不要。MouseMove2/Paint2 の購読者は 4 アプリに無い (261124Cl 注記: その後 ReciPro の Spot ID v2 が角の測定で MouseMove2/Paint2 を購読した。どちらも軽い処理)
        return InvokeMouseEventHandler(MouseMove2, sender, e, pt); // (260322Ch) event 中継の null 判定を helper 化する
    }

    /// <summary>輝度が変更された時のイベントハンドラー</summary>
    public event EventHandler BrightnessAndColorChanged;

    public delegate void DrawingAreaChangedEvent(object sender, double zoom, PointD center);

    public event DrawingAreaChangedEvent DrawingAreaChanged;

    private void scalablePictureBox_DrawingAreaChanged(object sender, double zoom, PointD center)
    {
        DrawingAreaChanged?.Invoke(sender, zoom, center);
    }

    /// <summary>ステータスラベルやプログレスバーが変更されたとき（現在はフィルター処理のために使用）</summary>
    public event EventHandler StatusChanged;

    /// <summary>Filter(Gaussian BlurやDust & Scrach)が変更されたとき</summary>
    public event EventHandler FilterChanged;


    #endregion イベント

    //画像が読み込まれた時の初期化作業
    private void Initialize()
    {
        if (PseudoBitmap.SrcValuesGrayOriginal == null || PseudoBitmap.SrcValuesGrayOriginal.Length == 0) return;
        // double max = PseudoBitmap.SrcValuesGrayOriginal.Max(); // 261111Cl 変更前 (SimdLinq。NaN の扱いが位置で変わっていた)
        // double min = PseudoBitmap.SrcValuesGrayOriginal.Min();
        var (min, max) = PseudoBitmap.SrcValuesGrayOriginal.MinMaxIgnoreNaN(); // 261111Cl 変更: NaN を除いた最小・最大 (作者判断)

        //まず、頻度ダイアグラムを作成
        if (FrequencyGraphVisible && PseudoBitmap.FrequencyProfile == null)
        {
            var temp = Statistics.GetFrequency(PseudoBitmap.SrcValuesGrayOriginal);
            if (temp == null) return;

            PseudoBitmap.FrequencyProfile = new Profile();
            for (int i = 0; i < temp.Count; i++)
                PseudoBitmap.FrequencyProfile.Pt.Add(new PointD(temp.Keys[i], temp.Values[i]));
            //見やすいように上限、下限を広げる
            PseudoBitmap.FrequencyProfile.Pt.Insert(0, new PointD(min - (max - min) * 0.05, 0));
            PseudoBitmap.FrequencyProfile.Pt.Add(new PointD(max + (max - min) * 0.05, 0));
        }

        //画像のスケールの判定
        skipEvent = true;
        SyncScaleSelectionFromPseudoBitmap(); // (260322Ch) UI への scale 反映を helper へ集約する

        //Blurの判定
        //checkBoxGaussianBlur.Checked = PseudoBitmap.BlurMode == Crystallography.PseudoBitmap.BlurModeEnum.Gaussian;
        //numericUpDownGaussianRadius.Value = (decimal)PseudoBitmap.BlurRadius;

        skipEvent = false;

        graphControl.Profile = PseudoBitmap.FrequencyProfile;
        graphControl.UpperX = graphControl.MaximalX;
        graphControl.LowerX = graphControl.MinimalX;

        //最大、最小強度などを設定
        double upper = PseudoBitmap.MaxValue;
        double lower = PseudoBitmap.MinValue;

        // if (upper > max || upper < min || upper < lower)
        //     upper = max;
        // if (lower < min || lower < min || lower > upper)
        //     lower = min;
        var (minimumIntensity, maximumIntensity, resolvedLower, resolvedUpper)
            = ResolveIntensityRangeOnImageUpdate(min, max, lower, upper); // (260322Ch) 画像更新時の intensity clamp 可否をプロパティで切り替える
        lower = resolvedLower;
        upper = resolvedUpper;
        UpdateIntensityGraphBounds(minimumIntensity, maximumIntensity); // (260322Ch) 保持した intensity range を graph / trackbar 両方で扱えるようにする

        graphControl.VerticalLines = [new PointD(lower, double.NaN), new PointD(upper, double.NaN)];

        //書き換えの干渉が起こっているようなので、同じのを繰り返す
        ApplyIntensityState(minimumIntensity, maximumIntensity, lower, upper); // (260322Ch) clamp 無効時は保持レンジを含む trackbar 範囲で初期化する
        UpdateResolutionLabel(); // (260322Ch) 初期化直後の倍率表示もここで揃える
        this.Refresh();
        graphControl.Draw();
    }

    private bool skipEvent = false;

    private void graphControl_LinePositionChanged()
    {
        if (skipEvent) return;
        if (graphControl.VerticalLines[1].X == graphControl.VerticalLines[0].X) return;
        skipEvent = true;
        LowerIntensity = Math.Min(graphControl.VerticalLines[0].X, graphControl.VerticalLines[1].X);
        UpperIntensity = Math.Max(graphControl.VerticalLines[0].X, graphControl.VerticalLines[1].X);
        skipEvent = false;
    }

    private bool trackBarAdvancedMinimum_ValueChanged(object sender, double value)
    {
        if (skipEvent) return true;
        skipEvent = true;
        LowerIntensity = trackBarAdvancedMinimum.Value;
        skipEvent = false;
        return default;
    }

    private bool trackBarAdvancedMaximum_ValueChanged(object sender, double value)
    {
        if (skipEvent) return true;
        skipEvent = true;
        UpperIntensity = trackBarAdvancedMaximum.Value;
        skipEvent = false;
        return default;
    }

    public void DrawPictureBox()
    {
        if (!SkipDrawing)
            RedrawScalablePictureBox(); // (260322Ch) public wrapper も helper を通す
    }

    private void comboBoxScale_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (skipEvent) return;
        PseudoBitmap.IsNegative = comboBoxGradient.SelectedIndex == 1;
        ApplyScaleSelectionToPseudoBitmap(); // (260322Ch) combo box 選択からの scale 適用を helper へまとめる
        RedrawScalablePictureBox();
        BrightnessAndColorChanged?.Invoke(sender, e);
    }

    #region ImageFilter関連

    private void imageFilterProperty_Changed(object sender, EventArgs e)
    {
        if (skipEvent) return;

        numericBoxGaussianFWHM.Visible = checkBoxGaussianBlur.Checked;
        //PseudoBitmap.BlurRadius = numericBoxGaussianRadius.Value;

        numericBoxDustScratchesRadius.Visible = numericBoxDustScratchesThreshold.Visible = checkBoxDustScratches.Checked;
        //PseudoBitmap.BlurMode = flowLayoutPanelGaussianBlur2.Enabled ? Crystallography.PseudoBitmap.BlurModeEnum.Gaussian : Crystallography.PseudoBitmap.BlurModeEnum.None;
        ProcessImageFilter();
        FilterChanged?.Invoke(sender, e);
    }

    public void ProcessImageFilter()
    {
        Stopwatch sw = new Stopwatch();

        bool originalFlag = true;
        StatusLabel = "Elapsed time:    ";
        sw.Start();
        if (checkBoxDustScratches.Checked)
        {
            PseudoBitmap.SetDustAndScratches(numericBoxDustScratchesRadius.Value, numericBoxDustScratchesThreshold.Value, originalFlag);
            originalFlag = false;
            //StatusLabel += "Dust && Scratches: " + (sw.ElapsedMilliseconds / 1000.0).ToString("f3") + "msec.  "; // 261231Cl 変更前
            StatusLabel += "Dust && Scratches: " + (sw.ElapsedMilliseconds / 1000.0).ToString("f3") + " sec.  "; // 261231Cl 変更: 値は秒
        }
        sw.Restart();
        if (checkBoxGaussianBlur.Checked)
        {
            PseudoBitmap.SetBlurImage(numericBoxGaussianFWHM.Value / 2, PseudoBitmap.BlurModeEnum.Gaussian, originalFlag);
            originalFlag = false;
            //StatusLabel += "Gaussian Blur: " + (sw.ElapsedMilliseconds / 1000.0).ToString("f3") + "msec.  "; // 261231Cl 変更前
            StatusLabel += "Gaussian Blur: " + (sw.ElapsedMilliseconds / 1000.0).ToString("f3") + " sec.  "; // 261231Cl 変更: 値は秒
        }
        if (originalFlag)
        {
            PseudoBitmap.SetOriginalGray();
            StatusLabel = "";
        }

        RedrawScalablePictureBox(); // (260322Ch) filter 後の再描画も helper 経由に揃える
    }

    #endregion ImageFilter関連

    public event PaintEventHandler Paint2;

    private void scalablePictureBox_Paint2(object sender, PaintEventArgs e)
    {
        if (DesignMode)
            return;

        Paint2?.Invoke(sender, e);
    }

    // 261230Cl 変更前: どこからも結ばれていない (ボタン buttonCopyToClipBoard は Designer に無く、上の CopyButtonVisible もコメントアウト済み)
    //private void buttonCopyToClipBoard_Click(object sender, EventArgs e)
    //{
    //    //Clipboard.SetDataObject(PseudoBitmap.GetImage(new RectangleD(0, 0, PseudoBitmap.Width, PseudoBitmap.Height), new Size(PseudoBitmap.Width, PseudoBitmap.Height))); // 261125Cl 変更前
    //    // 261125Cl 変更 (IPAnalyzer の依頼): 内部のキャッシュを貸し出さず (copy: false だと後の描画で中身が変わる・破棄される)、自分の画像を作って書き写す
    //    using var bmp = PseudoBitmap.CreateImage(new RectangleD(0, 0, PseudoBitmap.Width, PseudoBitmap.Height), new Size(PseudoBitmap.Width, PseudoBitmap.Height));
    //    if (bmp != null) Clipboard.SetImage(bmp); // copy: true で書き写すので直後に破棄してよい (CopyAsBitmap と同じ)
    //}

    public void ReadImage(string fileName)
    {
        if (ImageIO.ReadImage(fileName))
        {
            PseudoBitmap = new PseudoBitmap(Ring.Intensity.ToArray(), Ring.SrcImgSize.Width);
            ProcessImageFilter();
        }
    }

    //260801Cl 削除: このコントロール自身の DragDrop / DragEnter ハンドラは一度も発火しない死に配線だった (作者判断で削除)。
    //WinForms は AllowDrop = false のコントロールには DragEnter/DragDrop を一切発生させないが、
    //AllowDrop を true にする箇所がライブラリにもホスト (FormEBSD / FormSpotIDV2) にも存在しなかった。
    //画像へのドラッグ&ドロップ自体はホストのフォーム側の配線で動いているので、ユーザーから見た挙動は変わらない。
    //旧:
    //private void ScalablePictureBoxAdvanced_DragDrop(object sender, DragEventArgs e)
    //{
    //    string[] fileName = (string[])e.Data.GetData(DataFormats.FileDrop, false);
    //    Array.Sort(fileName);
    //    //まず、フォルダかどうかを判断する
    //    if (fileName.Length == 1 && Directory.Exists(fileName[0]))
    //    {//フォルダの場合
    //    }
    //    else
    //    {//ファイル群の場合
    //        ReadImage(fileName[0]);
    //    }
    //}
    //
    //private void ScalablePictureBoxAdvanced_DragEnter(object sender, DragEventArgs e)
    //{
    //    e.Effect = (e.Data.GetData(DataFormats.FileDrop) != null) ? DragDropEffects.Copy : DragDropEffects.None;
    //}

    #region 座標変換関連 scalablePictureBoxで定義されているものを呼び出すだけ
    /// <summary>クライアントのPointをソースのPointに変換</summary>
    public PointD ConvertToSrcPt(Point clientPt) => scalablePictureBox.ConvertToSrcPt(clientPt);

    /// <summary>クライアントのPointDをソースのPointDに変換</summary>
    public PointD ConvertToSrcPt(PointD clientPt) => scalablePictureBox.ConvertToSrcPt(clientPt);

    /// <summary>クライアントのRectangleをSrcのRectangleに変換</summary>
    public RectangleD ConvertToSrcRect(Rectangle clientRect) => scalablePictureBox.ConvertToSrcRect(clientRect);

    /// <summary>クライアントのRectangleDをSrcのRectangleDに変換</summary>
    public RectangleD ConvertToSrcRect(RectangleD clientRect) => scalablePictureBox.ConvertToSrcRect(clientRect);

    /// <summary>ソースのPointDをクライアントのPointDに変換</summary>
    public PointD ConvertToClientPt(PointD srcPt) => scalablePictureBox.ConvertToClientPt(srcPt);

    /// <summary>ソースのRectangleDをクライアントのRectangleDに変換</summary>
    public RectangleD ConvertToClientRect(RectangleD srcRect) => scalablePictureBox.ConvertToClientRect(srcRect);
    #endregion 座標変換関連

    #region 画像の保存/コピー関連 scalablePictureBoxで定義されているものを呼び出すだけ
    public void SaveAsPNG() => scalablePictureBox.SaveAsPNG();

    public void CopyAsBitmap() => scalablePictureBox.CopyAsBitmap();

    public void SaveAsMetafile() => scalablePictureBox.SaveAsMetafile();

    public void copyAsMetafile() => scalablePictureBox.CopyAsMetafile();

    #endregion

    private void buttonMag_Click(object sender, EventArgs e)
    {
        // 261230Cl 変更前
        //var name = (sender as Button).Name;
        //if (name.Contains("Mag1"))
        //    scalablePictureBox.Zoom = 1;
        //else if (name.Contains("Mag2"))
        //    scalablePictureBox.Zoom = 2;
        //else if (name.Contains("Mag4"))
        //    scalablePictureBox.Zoom = 4;
        //else if (name.Contains("Mag_2"))
        //    scalablePictureBox.Zoom = 0.5;
        //else if (name.Contains("Mag_4"))
        //    scalablePictureBox.Zoom = 0.25;
        //else if (name.Contains("Mag_8"))
        //    scalablePictureBox.Zoom = 0.125;
        //else if (name.Contains("Mag_16"))
        //    scalablePictureBox.Zoom = 0.0625;
        scalablePictureBox.Zoom = (sender as Button).Name switch // 261230Cl 変更: 名前は Designer の 7 個のボタン
        {
            "buttonMag1" => 1,
            "buttonMag2" => 2,
            "buttonMag4" => 4,
            "buttonMag_2" => 0.5,
            "buttonMag_4" => 0.25,
            "buttonMag_8" => 0.125,
            "buttonMag_16" => 0.0625,
            _ => scalablePictureBox.Zoom, // 同じ値なら setter は何もしない
        };
        UpdateResolutionLabel(); // (260322Ch) 倍率ボタン後の表示更新を helper へ寄せる
    }
}

