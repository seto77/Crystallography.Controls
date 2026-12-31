using MathNet.Numerics;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
// using ZLinq; // 261111Cl 削除: ZLinq を外したため

namespace Crystallography.Controls;

// 260424Cl 追加 NumericBoxのHeader/Footerラベルの配置方向
public enum NumericBoxOrientation { Horizontal, Vertical }

[TypeConverter(typeof(DefinitionOrderTypeConverter))]
[DefaultEvent("ValueChanged")]
[ToolboxItem(true)] // 260504Cl 追加: UserControlBase の [ToolboxItem(false)] が継承されてツールボックスに出ないため明示的に true を指定
public partial class NumericBox : UserControlBase
{
    #region イベント

    public delegate void MyEventHandler(object sender, EventArgs e);

    public event MyEventHandler ValueChanged;

    public event MyEventHandler ReadOnlyChanged;

    public event MyEventHandler Click2;

    public new event KeyEventHandler KeyDown; //260317Cl new追加 (Control.KeyDown隠蔽を明示)

    #endregion イベント

    #region プロパティ

    // 260426Cl 削除: DesignMode は UserControlBase で同等の実装を提供しているため重複定義を撤去
    //public new bool DesignMode
    //{
    //    get
    //    {
    //        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
    //            return true;
    //        System.Windows.Forms.Control ctrl = this;
    //        while (ctrl != null)
    //        {
    //            if (ctrl.Site != null && ctrl.Site.DesignMode)
    //                return true;
    //            ctrl = ctrl.Parent;
    //        }
    //        return false;
    //    }
    //}

    /// <summary>
    /// 丸め誤差が生じているとき(例えば7.11のはずなのに 7.110000000000001とか、6.011のはずなのに6.010999999999999とか)
    /// その誤差を解消して表示する
    /// </summary>
    // 260426Cl 修正: 属性 [DefaultValue] を doc-comment の前に置いていたため doc が外れていた。順序を入れ替え
    [DefaultValue(-1)]
    [Category("Value format")] // 260521Cl 追加: デザイナカテゴリ
    [Description("表示時に丸め誤差を補正する有効桁数 (例: 7.110000001 → 7.11)。-1 で無効。")] // 260521Cl 追加
    public int RoundErrorAccuracy { get; set; } = -1;


    [DefaultValue(false)]
    [Category("Spin button")]
    public bool ShowUpDown
    {
        get => showUpDown;
        set
        {
            showUpDown = value;
            if (spinButtonPanel == null) return;                                                                                                      // 260413Cl デザイン時でもPanelはあるが念のためガード
            spinButtonPanel.Visible = false;
            spinButtonPanel.Visible = showUpDown;
            applyDockOrder();                                                                                                                         // (260428Ch)
            Refresh();
        }
    }
    private bool showUpDown = false;

    /// <summary>UpDownボタンの横幅(96dpi 論理値)。Dock=Rightのspinボタン用Panelの幅を設定する。
    /// 260728Cl 変更: 受け取った値を物理ピクセルとして直接 spinButtonPanel.Width に入れていたため、
    /// 高DPI でも spin ボタンが 17px のままで数値欄だけが広がる (=相対的に細い) 状態だった。
    /// HeaderWidth/ValueBoxWidth と同じく 96dpi 論理値として保持し、applyUpDownWidth() で DeviceDpi へスケールする。</summary>
    [DefaultValue(17)]                                                                                                                                // 260423Cl 追加
    [Category("Spin button")]
    [Description("UpDown ボタンの幅 (96dpi 論理値)。実行時に DeviceDpi に応じてスケールされる。")]                                                    // 260728Cl 追加
    public int UpDownWidth
    {
        get => upDownWidth;
        set
        {
            if (value < 1) value = 1;
            if (upDownWidth == value) return;                                                                                                         // 260730Cl 追加: 同値ガード (ValueBoxWidth/HeaderWidth と同じ定石)
            upDownWidth = value;
            //if (spinButtonPanel == null) return;                                                                                                    // 260728Cl 変更前: 論理値をそのまま物理pxとして適用していた
            //spinButtonPanel.Width = value;
            //alignSpinButton();
            applyUpDownWidth();
        }
    }
    private int upDownWidth = 17;                                                                                                                     // 260423Cl 追加 既定値はresxと同値

    // 260728Cl 追加: UpDownWidth (96dpi 論理値) を DeviceDpi へスケールして spinButtonPanel に反映する。
    // プロパティ設定/コンストラクタは Handle 生成前 (DeviceDpi=96) に走るため等倍で stamp される。実際の DPI が
    // 確定する OnHandleCreated と、モニタ移動時の OnDpiChangedAfterParent で再計算する (ValueBoxWidth と同じ定石)。
    private void applyUpDownWidth()
    {
        if (spinButtonPanel == null) return;                                                                                                          // 260413Cl デザイン時でもPanelはあるが念のためガード
        var w = LogicalToDeviceUnits(upDownWidth);
        if (spinButtonPanel.Width != w) spinButtonPanel.Width = w;
        alignSpinButton();
    }

    /// <summary>UpDownボタンが有効な場合、Incrementを取得/設定</summary>
    [DefaultValue(1.0)]
    [Category("Spin button")]
    public double UpDown_Increment { set; get; } = 1.0;


    /// <summary>UpDownボタンが有効な場合、Incrementを自動で調整するかどうか</summary>
    [DefaultValue(false)]
    [Category("Spin button")]
    public bool SmartIncrement { set; get; } = false;

    [DefaultValue(double.PositiveInfinity)]
    [Category("Value")]
    public double Maximum
    {
        set
        {
            if (value > minimum)
            {
                maximum = value;

                if (RestrictLimitValue && Value > maximum)
                    Value = maximum;
            }
        }
        get => maximum;
    }
    private double maximum = double.PositiveInfinity;

    [DefaultValue(double.NegativeInfinity)]
    [Category("Value")]
    public double Minimum
    {
        set
        {
            if (value < maximum)
            {
                minimum = value;

                if (RestrictLimitValue && Value < Minimum)
                    Value = Minimum;
            }
        }
        get => minimum;
    }
    private double minimum = double.NegativeInfinity;

    /// <summary>260820Cl 追加: Minimum と Maximum を一括で設定する。
    /// 個別の setter は「Minimum &lt; Maximum」を満たす代入しか受け付けず、満たさないと**黙って無視**されるため
    /// (順序依存)、呼び出し側が「Maximum を +∞ に解放してから入れる」迂回を書く羽目になっていた (FormALCHEMI / PDIndexer)。
    /// min &gt; max と NaN は ArgumentException。min == max は退化範囲として許容する (Value はその値に固定される)。</summary>
    public void SetRange(double min, double max)
    {
        if (double.IsNaN(min) || double.IsNaN(max) || min > max)
            throw new ArgumentException($"NumericBox.SetRange: invalid range [{min}, {max}]");
        minimum = min;
        maximum = max;
        if (RestrictLimitValue)
        {
            if (Value < min) Value = min;
            else if (Value > max) Value = max;
        }
    }

    /// <summary>Maximum, Minimumの範囲に入力値を制限する。範囲外の場合は、自動的にどちらかの場合に変更される</summary>
    [DefaultValue(true)]
    [Category("Value")]
    public bool RestrictLimitValue { set; get; } = true;


    [DefaultValue("")]
    [Localizable(true)]
    [Browsable(false)] // 260531Cl 追加: デザイナのプロパティグリッドから隠す。標準 ToolTip 拡張子("ToolTip on toolTip1")と二重に並んで「どちらに書くか」迷う問題を解消。Localizable は残すので既存 resx 値は従来通り適用され、子(textBox/ラベル)への配布=hover も維持される
    [EditorBrowsable(EditorBrowsableState.Never)] // 260531Cl 追加: IntelliSense からも隠す(廃止予定プロパティ。ValueFont 等と同作法)
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] // 260607Cl 追加: 廃止予定プロパティを今後一切シリアライズさせない。Browsable(false)/DefaultValue("") だけでは抑止しきれず消費側に "= \"\"" が再発し得るため。Hidden は書込のみ抑止し、ApplyResources による既存 resx 値の読込/子への配布(hover)には影響しない
    [Category("Behavior")]
    public string ToolTip
    {
        get => toolTip.GetToolTip(textBox);
        set
        {
            toolTip.SetToolTip(textBox, value);
            toolTip.SetToolTip(labelFooter, value);
            toolTip.SetToolTip(labelHeader, value);
            toolTip.SetToolTip(this, value);

        }
    }

    // 260531Cl 追加: 配置先 Form が標準 ToolTip でこの NumericBox 本体にチップを設定した場合の配布先 (内部子)。
    // これにより textBox/ラベル上で hover してもチップが表示される (UserControlBase.RelayHostToolTip 参照)。
    //protected override System.Windows.Forms.Control[] GetToolTipTargets() => [textBox, labelHeader, labelFooter]; // 260717Cl: collection expression 化 (完全修飾は MathNet.Numerics.Control との衝突回避のため必須)
    // 260820Cl 変更: ShowUpDown=true のとき右端 17px を占めるスピンボタン領域が配布先に無く、そこではチップが出なかった。
    // spinButtonPanel / spinButton も配布先に加える (relayInto は null を読み飛ばすので未生成でも安全)
    protected override System.Windows.Forms.Control[] GetToolTipTargets() => [textBox, labelHeader, labelFooter, spinButtonPanel, spinButton];

    // 260531Cl 追加: 独自プロパティ由来の内部 ToolTip。親がチップを設定した場合はこれを抑止して親のバルーンへ一本化する。
    protected internal override System.Windows.Forms.ToolTip InternalToolTip => toolTip;

    [Category("Value")]
    public double MinimalStep => DecimalPlaces >= 0 ? Math.Pow(10, -DecimalPlaces) : 1;

    #region ヘッダー＆フッター の文字、フォント、色

    /// <summary>ヘッダ/フッタラベルの配置方向 (Horizontal: Header=Left, Footer=Right / Vertical: Header=Top, Footer=Bottom)</summary>
    [DefaultValue(NumericBoxOrientation.Horizontal)]                                                                                                  // 260424Cl 追加
    [Category("Header && Footer")]
    public NumericBoxOrientation LabelOrientation
    {
        get => labelOrientation;
        set
        {
            if (labelOrientation == value) return;
            labelOrientation = value;
            applyLabelOrientation();
        }
    }
    private NumericBoxOrientation labelOrientation = NumericBoxOrientation.Horizontal;                                                                // 260424Cl 追加

    /// <summary>数値の前に表示するテキスト</summary>
    [DefaultValue("")]
    [Localizable(true)]
    [Category("Header && Footer")]
    //public string HeaderText { set => labelHeader.Text = value; get => labelHeader.Text; }                                                           // 260424Cl 変更
    public string HeaderText                                                                                                                          // 260424Cl 変更 空文字の場合はVerticalモード時にラベルを非表示化
    {
        set
        {
            if (labelHeader.Text == value) return;
            labelHeader.Text = value;
            updateLabelVisibility();
        }
        get => labelHeader.Text;
    }

    /// <summary>ヘッダラベル(labelHeader)の固定幅(論理px)。-1 (既定) で従来どおり AutoSize=true。
    /// >=0 で labelHeader.AutoSize=false にして Width をこの値(論理px→DPIスケール)に固定する。
    /// NumericBox を縦に並べたとき、ヘッダ文字長に依らず数値欄(textBox)の開始 X 位置を揃える用途。
    /// Horizontal 配置(ヘッダ=Left)のときのみ有効。Vertical 配置(ヘッダ=Top)では無視され従来どおり AutoSize。
    /// 文字が幅に収まらない場合は ellipsis でクリップし、hover で全文を tooltip 表示する。</summary>
    [DefaultValue(-1)]                                                                                                                                // 260617Cl 追加
    [Category("Header && Footer")]
    [Description("ヘッダラベルの固定幅(論理px)。-1 で従来どおり AutoSize。>=0 で Width を固定し、縦並び時に数値欄の開始位置を揃える。")] // 260617Cl 追加
    public int HeaderWidth                                                                                                                            // 260617Cl 追加
    {
        get => headerWidth;
        set { if (headerWidth == value) return; headerWidth = value; applyWidthMode(); }                                                              // ヘッダ/数値欄幅モードへ一括反映
    }
    private int headerWidth = -1;                                                                                                                     // 260617Cl 追加 -1=AutoSize(従来), >=0=固定幅

    [Category("Header && Footer")]
    [Localizable(true)]
    //[DefaultValue(typeof(Padding), "0,2,0,0")] // 260428Cl 変更: TextAlign=Middle 化に伴い既定 Padding を 0 に
    [DefaultValue(typeof(Padding), "0,0,0,0")]
    public Padding HeaderPadding { set => labelHeader.Padding = value; get => labelHeader.Padding; }

    [Localizable(true)]
    //[DefaultValue(typeof(Font), "Segoe UI Symbol, 9.75pt")]                                                                                          // 260607Cl 修正: "Segoe UI Symbol" は記号フォントで誤り。resx の labelHeader.Font は "Segoe UI, 9.75pt" なので属性も実値に合わせる (font policy: Segoe UI / Yu Gothic UI)
    [DefaultValue(typeof(Font), "Segoe UI, 9.75pt")]
    [Category("Header && Footer")]
    public Font HeaderFont { set => labelHeader.Font = value; get => labelHeader.Font; }

    [DefaultValue(typeof(Color), "ControlText")]
    [Category("Header && Footer")]
    public Color HeaderForeColor { set => labelHeader.ForeColor = value; get => labelHeader.ForeColor; }

    //[DefaultValue(typeof(Color), "Transparent")]                                                                                                     // 260607Cl 修正: 実測で構築直後の getter (labelHeader.BackColor) は SystemColors.Control を返す (resx に BackColor 指定が無く、未設定 Label は親 Transparent を継承せず DefaultBackColor=Control に解決)。属性を実値に合わせ、消費側 146 件の冗長 "= SystemColors.Control" を抑止
    [DefaultValue(typeof(Color), "Control")]
    [Category("Header && Footer")]
    public Color HeaderBackColor { set => labelHeader.BackColor = value; get => labelHeader.BackColor; }

    /// <summary>数値の後に表示するテキスト</summary>
    [DefaultValue("")]
    [Category("Header && Footer")]
    [Localizable(true)]
    //public string FooterText { set => labelFooter.Text = value; get => labelFooter.Text; }                                                           // 260424Cl 変更
    public string FooterText                                                                                                                          // 260424Cl 変更 空文字の場合はVerticalモード時にラベルを非表示化
    {
        set
        {
            if (labelFooter.Text == value) return;
            labelFooter.Text = value;
            updateLabelVisibility();
        }
        get => labelFooter.Text;
    }

    /// <summary>フッタラベル(labelFooter)の固定幅(論理px)。-1 (既定) で従来どおり AutoSize=true。
    /// >=0 で labelFooter.AutoSize=false にして Width をこの値(論理px→DPIスケール)に固定する。
    /// HeaderWidth と対称。Horizontal 配置(フッタ=Right)のときのみ有効。Vertical 配置(フッタ=Bottom)では無視され従来どおり AutoSize。
    /// 文字が幅に収まらない場合は ellipsis でクリップし、hover で全文を tooltip 表示する。</summary>
    [DefaultValue(-1)]                                                                                                                                // 260621Cl 追加 (HeaderWidth と対称)
    [Category("Header && Footer")]
    [Description("フッタラベルの固定幅(論理px)。-1 で従来どおり AutoSize。>=0 で Width を固定する (HeaderWidth と対称)。")] // 260621Cl 追加
    public int FooterWidth                                                                                                                            // 260621Cl 追加
    {
        get => footerWidth;
        set { if (footerWidth == value) return; footerWidth = value; applyWidthMode(); }
    }
    private int footerWidth = -1;                                                                                                                     // 260621Cl 追加 -1=AutoSize(従来), >=0=固定幅

    [Category("Header && Footer")]
    //[DefaultValue(typeof(Padding), "0,2,0,0")] // 260428Cl 変更: TextAlign=Middle 化に伴い既定 Padding を 0 に
    [DefaultValue(typeof(Padding), "0,0,0,0")]
    [Localizable(true)]
    public Padding FooterPadding { set => labelFooter.Padding = value; get => labelFooter.Padding; }

    [Category("Header && Footer")]
    //[DefaultValue(typeof(Font), "Segoe UI Symbol, 9.75pt")]                                                                                          // 260607Cl 修正: HeaderFont と同様 "Segoe UI Symbol" は誤り。resx の labelFooter.Font = "Segoe UI, 9.75pt" に合わせる
    [DefaultValue(typeof(Font), "Segoe UI, 9.75pt")]
    [Localizable(true)]
    public Font FooterFont { set => labelFooter.Font = value; get => labelFooter.Font; }

    [DefaultValue(typeof(Color), "ControlText")]
    [Category("Header && Footer")]
    public Color FooterForeColor { set => labelFooter.ForeColor = value; get => labelFooter.ForeColor; }

    //[DefaultValue(typeof(Color), "Transparent")]                                                                                                     // 260607Cl 修正: HeaderBackColor と同様、構築直後の getter は SystemColors.Control。属性を実値に合わせ消費側 146 件の冗長行を抑止
    [DefaultValue(typeof(Color), "Control")]
    [Category("Header && Footer")]
    public Color FooterBackColor { set => labelFooter.BackColor = value; get => labelFooter.BackColor; }
    #endregion


    [DefaultValue(typeof(Color), "WindowText")]
    [Category("Value box")]
    public Color ValueForeColor { set => textBox.ForeColor = value; get => textBox.ForeColor; }

    [Category("Value box")]
    [DefaultValue(typeof(Color), "Window")]
    public Color ValueBackColor { set => textBox.BackColor = value; get => textBox.BackColor; }

    [Category("Value box")]
    [DefaultValue(HorizontalAlignment.Left)]
    public HorizontalAlignment ValueTextAlign { set => textBox.TextAlign = value; get => textBox.TextAlign; } // (260427Ch) 表示専用 NumericBox でも TextBox と同じ中央寄せを使えるよう公開

    // 260428Cl 変更: ValueFont は Segoe UI 固定とし、デザイナから非表示にする (フォント差で数値の見た目が崩れるのを防ぐ)。 260521Cl コメント修正: 実装は new Font("Segoe UI", ...) なので "Variable Text" 表記を実態に合わせた
    // サイズだけはインスタンスごとに変えたいので ValueFontSize を別途公開する。
    [Browsable(false)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Font ValueFont
    {
        set => textBox.Font = value;                                                                                                                  // 260424Cl 変更 MinimumSize/MaximumSizeの自動クランプを撤廃
        get => textBox.Font;
    }

    // 260428Cl 追加: テキスト部のフォントサイズだけ公開する。フォントファミリは Segoe UI 固定 (setter の new Font("Segoe UI", ...) 参照)。
    [Category("Value box")]
    [DefaultValue(9.75f)]
    public float ValueFontSize
    {
        get => textBox.Font.Size;
        set => textBox.Font = new Font(WineCompat.Resolve("Segoe UI"), value, textBox.Font.Style); //260610Cl Wine時フォント切替
    }

    // 260428Cl 追加: NumericBox 全体の Font プロパティはデザイナから非表示にする。
    // ヘッダ/フッタは HeaderFont/FooterFont、テキスト部は ValueFontSize で個別管理する設計のため、
    // $this.Font を経由した一括設定はデザイナから封じる。
    [Browsable(false)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public override Font Font { get => base.Font; set => base.Font = value; }

    // 260621Cl 追加: 全体幅は ValueBoxWidth (>=0 で本体 AutoSize) で制御するため、基底の AutoSize / AutoSizeMode は
    // デザイナ/IntelliSense から隠す (consumer が直接いじると幅モデルと競合するため)。内部 applyWidthMode は
    // base.AutoSize を引き続き使用する。
    [Browsable(false)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public override bool AutoSize { get => base.AutoSize; set => base.AutoSize = value; }

    [Browsable(false)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public new AutoSizeMode AutoSizeMode { get => base.AutoSizeMode; set => base.AutoSizeMode = value; }


    [DefaultValue(false)]
    [Category("Value format")]
    public bool ShowPositiveSign { set; get; } = false;



    /// <summary>コントロールが保持している値</summary>
    [DefaultValue(0.0)]
    [Category("Value")]
    public double Value
    {
        set
        {
            // 260426Cl 整理: Invoke の args 引数 (null) を省略, EventArgs.Empty を使用
            if (InvokeRequired)
                //Invoke(new Action(() => Value = value)); // 261111Cl 変更前
                Invoke(() => { Value = value; }); // 261111Cl 変更: Invoke(Action) (ブロック本体にして Func<double> 版に解決されないようにする)
            else if (this.numericalValue != value)
            {
                if (RoundErrorAccuracy > 0)
                {
                    value = value.Round(RoundErrorAccuracy);
                }

                if (RestrictLimitValue)
                {
                    if (Maximum < value)
                        value = Maximum;
                    if (Minimum > value)
                        value = Minimum;
                }
                this.numericalValue = value;
                refreshText(); // 260729Cl 変更 (旧: skipTextChangeEvent = true; textBox.Text = GetString(); skipTextChangeEvent = false;)
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        get => numericalValue;
    }
    private double numericalValue = 0;

    /// <summary>コントロールが保持している値の整数値 (getのみ)</summary>
    [Category("Value")]
    [DefaultValue(0)]
    public int ValueInteger { get => (int)numericalValue; }

    /// <summary>Radianとして値を入力/取得</summary>
    //[DefaultValue(0.0)] // 260704Cl 変更前: Value の派生エイリアスなのに直列化対象で、Value≠0 の全インスタンスへ冗長な RadianValue 行 (可読性ゼロの radian 定数) が Designer.cs に出力されていた
    [Browsable(false)] // 260704Cl 追加: Value と二重指定になるためプロパティグリッドから隠す
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] // 260704Cl 追加: 書込のみ抑止 (コードからの利用は不変)
    [Category("Value")]
    public double RadianValue { set => Value = value * 180.0 / Math.PI; get => Value / 180.0 * Math.PI; }

    /// <summary>3桁区切りでカンマを表示させる。
    /// 260729Cl 修正: このフラグは GetString() から参照されておらず、区切りが常に入る = プロパティが死んでいた。
    /// 参照を繋ぐにあたり、既定を true (=これまでの実機挙動) にして現状の表示を変えないようにする。
    /// これにより既存 Designer の `ThousandsSeparator = true;` は既定値と同じになり、次回再シリアライズで消える (無害)。</summary>
    //[DefaultValue(false)]                                                                                                                           // 260729Cl 変更前
    [DefaultValue(true)]
    [Category("Value format")]
    public bool ThousandsSeparator { set { if (thousandsSeparator == value) return; thousandsSeparator = value; refreshText(); } get => thousandsSeparator; } // 260520Cl: typo fix (ThonsandsSeparator → ThousandsSeparator) / 260729Cl: refreshText 経由へ / 260730Cl: 同値ガード追加 (DecimalPlaces/FormatSpecifier と同様)
    //public bool ThousandsSeparator { set { thousandsSeparator = value; textBox.Text = GetString(); } get => thousandsSeparator; }
    //private bool thousandsSeparator = false;                                                                                                        // 260729Cl 変更前
    private bool thousandsSeparator = true;

    /// <summary>260729Cl 追加: 値/書式(桁数・区切り・書式指定子)の変更に伴う表示の再生成。
    /// skipTextChangeEvent で囲まないと textBox_TextChanged が丸め後の表示文字列を読み戻して
    /// numericalValue を破壊し (例: 160.1826 → 160.2000)、ValueChanged まで誤発火する。
    /// 元の値を復元するのは、既に抑止中 (Calculate 等) から呼ばれても抑止を解除しないため。</summary>
    private void refreshText()
    {
        var skip = skipTextChangeEvent;
        skipTextChangeEvent = true;
        textBox.Text = GetString();
        skipTextChangeEvent = skip;
    }

    [DefaultValue(-1)]
    [Category("Value format")]
    public int DecimalPlaces
    {
        set
        {
            if (value >= -1 && value < 11 && decimalPlaces != value) // 260729Cl: 同値ガード追加 (HeaderWidth/FooterText 等と同様)
            {
                decimalPlaces = value;
                refreshText(); // 260729Cl 変更 (旧: textBox.Text = GetString();)
            }
        }
        get => decimalPlaces;
    }
    private int decimalPlaces = -1;

    /// <summary>
    /// 数値書式指定子 (.NET の数値書式文字列。例: "f3", "e2", "0.###", "N0")。
    /// 空文字 (既定) または不正な書式の場合は <see cref="DecimalPlaces"/> に従う従来どおりの挙動。
    /// 有効な書式が指定されている場合は <see cref="DecimalPlaces"/> を無視してこちらを優先する。
    /// </summary>
    [DefaultValue("")]
    [Category("Value format")]
    public string FormatSpecifier // 260608Cl 追加
    {
        set
        {
            if (formatSpecifier == (value ?? "")) return; // 260729Cl: 同値ガード追加 (IsValidFormatSpecifier の try/catch 判定を毎回走らせない)
            formatSpecifier = value ?? "";
            formatSpecifierValid = IsValidFormatSpecifier(formatSpecifier); // 有効性を判定してキャッシュ (判定は UserControlBase に集約)
            refreshText(); // 260729Cl 変更 (旧: textBox.Text = GetString();)
        }
        get => formatSpecifier;
    }
    private string formatSpecifier = ""; // 260608Cl 追加
    private bool formatSpecifierValid = false; // 260608Cl 追加 FormatSpecifier が有効な書式かどうかのキャッシュ (判定は UserControlBase.IsValidFormatSpecifier)

    /// <summary>小数点以下のゼロの記号を削除するかどうか</summary>
    [DefaultValue(false)]
    [Category("Value format")]
    public bool TrimEndZero { get; set; } = false;

    [DefaultValue(false)]
    [Category("Behavior")]
    public bool ReadOnly                                                                                                                              // 260413Cl null安全化
    {
        set
        {
            textBox.ReadOnly = value;
            //if (spinButton != null) spinButton.Enabled = !value;
            spinButton?.Enabled = !value; // (261106Ch) デザイン時の null ガードを代入式へ集約
        }
        get => textBox.ReadOnly;
    }

    [DefaultValue(false)]
    [Category("Value box")]
    public bool Multiline                                                                                                                             // 260424Cl 変更 MinimumSize/MaximumSizeの自動クランプを撤廃
    {
        set => textBox.Multiline = value;
        get => textBox.Multiline;
    }

    /// <summary>値が分数に出来る場合、分数表示をするか</summary>
    [Category("Value format")]
    [DefaultValue(false)]
    public bool ShowFraction { set; get; } = false;

    /// <summary>値が NaN のときに表示する文字列。null (既定) なら従来どおり double.NaN.ToString()。261025Cl 追加</summary>
    [Category("Value format")]
    [DefaultValue(null)]
    //public string NaNText { get => nanText; set { nanText = value; refreshText(); } } // 261026Cl 変更前
    public string NaNText { get => nanText; set { if (nanText == value) return; nanText = value; refreshText(); } } // 261026Cl 変更: 同値ガード (ThousandsSeparator などと同じ)
    private string nanText = null; // 261025Cl 追加

    /// <summary>値が三角関数に出来る場合、三角関数で表示するか</summary>
    [DefaultValue(false)]
    [Category("Value format")]
    public bool ShowTrigonomeric { set; get; } = false;

    [DefaultValue("0")]
    [Category("Value box")]
    public new string Text
    {
        set
        {
            textBox.Text = value;
            // 260426Cl 整理: sender に空 object、引数に new EventArgs() を渡していた箇所を素直な値へ
            textBox_Leave(this, EventArgs.Empty);
            if (RoundErrorAccuracy > 0)
            {
                var val = Value;
                Value = val;
            }
        }
        get => numericalValue.ToString();
    }

    [Category("Value box")]
    [DefaultValue(true)]
    public bool WordWrap { set => textBox.WordWrap = value; get => textBox.WordWrap; }

    [DefaultValue(true)]
    [Category("Behavior")]
    public bool SkipEventDuringInput { set; get; } = true;

    #endregion プロパティ

    private void textBox_ReadOnlyChanged(object sender, EventArgs e) => ReadOnlyChanged?.Invoke(sender, e);

    private void textBox_Click(object sender, EventArgs e) => Click2?.Invoke(sender, e);

    public NumericBox()
    {
        InitializeComponent();
        // 260428Cl 変更: ベースライン整合方式を変更。
        // - MiddleLeft 方式 (em-box 中心で揃える) はフォントの行間・ascent/descent 比率の差で
        //   日本語 (BIZ UDPGothic) と Latin (Segoe UI Variable Text) の混在時に視覚的なずれが残る。
        // - TopLeft + フォントメトリクスから計算した Padding.Top で textBox のベースラインに合わせる方式に変更。
        // - また、UseCompatibleTextRendering=false (GDI/TextRenderer 描画) で日本語フォントの
        //   アンチエイリアスを改善し、TextBox (常に GDI で描画) と描画パスを揃える。
        labelHeader.UseCompatibleTextRendering = false;
        labelFooter.UseCompatibleTextRendering = false;

        // 260607Cl 追加: labelHeader/labelFooter の BackColor を Label 標準既定 (SystemColors.Control) に明示固定する。
        // 未設定だと親 NumericBox.BackColor=Transparent を継承して実行時は Transparent に解決される一方、
        // 設計時シリアライザは (親未接続のタイミングで) DefaultBackColor=Control を返すため設計時/実行時で
        // getter 値が食い違い、消費側 Designer.cs に "HeaderBackColor = Control" が大量直列化されていた。
        // 明示的に Control を設定して両者を一致させ、[DefaultValue(Control)] が冗長直列化を正しく抑止する。
        // (260607Cl: 旧来の見た目=灰背景を維持。透明にしたい場合は SystemColors.Control → Color.Transparent + DefaultValue を Transparent に)
        labelHeader.BackColor = SystemColors.Control;
        labelFooter.BackColor = SystemColors.Control;

        applyLabelOrientation();                                                                                                                      // 260428Cl 追加: orientation 別の Dock/TextAlign を初期化

        labelHeader.FontChanged += (_, _) => updateLabelBaselines();
        labelFooter.FontChanged += (_, _) => updateLabelBaselines();
        textBox.FontChanged += (_, _) => updateLabelBaselines();
        SizeChanged += (_, _) => updateLabelBaselines();
        HandleCreated += (_, _) => updateLabelBaselines();
        DockChanged += (_, _) => applyWidthMode();                                                                                                    // 260621Cl 追加: 本体 Dock 変化で ValueBoxWidth 固定の有効/無効が変わるため再適用

        if (DesignMode) return;

        // 260413Cl SpinButtonはDesigner.cs/resxに載せるとVSデザイナに剥がされるため、実行時にのみ動的生成する。
        // spinButtonPanelはDesigner.csで管理されており、そのClientRect内に配置する。
        spinButton = new SpinButton
        {
            Name = "spinButton",
            Enabled = !textBox.ReadOnly,
            Margin = new Padding(0,0,0,0),
            Padding = new Padding(0,0,0,0),
        };
        spinButton.UpClick += spinButton_UpClick;
        spinButton.DownClick += spinButton_DownClick;
        spinButtonPanel.Controls.Add(spinButton);
        //spinButtonPanel.Width = upDownWidth;                                                                                                        // 260423Cl 追加 UpDownWidthプロパティ値をPanelへ反映 / 260728Cl 変更: DPI スケールを通す
        applyUpDownWidth();                                                                                                                           // 260728Cl UpDownWidth(論理値)を DeviceDpi へスケールして反映
        spinButtonPanel.Visible = showUpDown;

        // 260413Cl textBoxの高さに追従させるためsizeChangedを購読
        textBox.SizeChanged += (_, _) => alignSpinButton();
        spinButtonPanel.SizeChanged += (_, _) => alignSpinButton();
        alignSpinButton();

        // 260621Cl 改修: 幅モデル(HeaderWidth/FooterWidth/ValueBoxWidth)を初期適用。旧 ParentChanged/SizeChanged 配線(Flow/Table 検出・M2 全幅追従)は撤去。
        applyWidthMode();
    }

    // (260428Ch) Visible切替でDock順が変わることがあるため、spinButtonPanelをlabelFooterの左に戻す。
    // 260726Cl 追加: ②b フッタ伸縮モード(ValueBoxWidth>=0 かつ本体 Dock)では Fill 役が textBox から labelFooter へ移るため z-order を入れ替える。
    // WinForms の dock は z-order の後ろ(index 大)から順に処理され、最後に残った領域を index 0 の控えが受け取るので、
    // Fill にしたい控えを index 0 に置く必要がある。並び順はどちらのモードでも
    // labelHeader | textBox | spinButtonPanel | labelFooter で同じ。
    // 260727Cl (/simplify): 「4 つ GetChildIndex で確認 → 4 つ SetChildIndex」の 8 行ブロックがモード別に 2 本並び、
    //   コントロール名が 16 回書き下されていたので、望む z-order を 1 本の配列で表すだけにした。
    //   index 昇順に確定させるので最終的な並びは旧実装と同一。要素ごとにスキップするぶん Layout 発火はむしろ減る。
    //   旧: if (footerStretches) { 4 つ比較して return / labelFooter,spinButtonPanel,textBox,labelHeader を 0..3 へ; return; }
    //       その後 textBox,spinButtonPanel,labelHeader,labelFooter を 0..3 へ (同じ形の 8 行)
    private void applyDockOrder()
    {
        System.Windows.Forms.Control[] order = footerStretches //260727Cl: 型名は完全修飾 (MathNet.Numerics.Control と曖昧になるため)
            ? [labelFooter, spinButtonPanel, textBox, labelHeader]   // ②b: Fill 役はフッタ
            : [textBox, spinButtonPanel, labelHeader, labelFooter];  // 従来: Fill 役は数値欄
        // 260428Cl: 既に正しい順序なら SetChildIndex を呼ばない (各呼び出しが Layout を発火するため)。
        for (int i = 0; i < order.Length; i++)
            if (Controls.GetChildIndex(order[i]) != i)
                Controls.SetChildIndex(order[i], i);
    }

    // 260413Cl 追加 SpinButtonをtextBoxと同じY座標・同じ高さに揃える
    // (spinButtonPanel.Top=0なので、textBox.Top(NumericBox座標系)と
    //  spinButton.Top(spinButtonPanel座標系)は同値として扱える)
    private void alignSpinButton()
    {
        if (spinButton == null || spinButtonPanel == null) return;
        spinButton.Width = spinButtonPanel.ClientSize.Width;
        spinButton.Height = textBox.Height;
        spinButton.Left = 0;
        spinButton.Top = textBox.Top - spinButtonPanel.Top;
    }

    // 260424Cl 追加 LabelOrientationに応じてlabelHeader/labelFooterのDockを切り替える
    private void applyLabelOrientation()
    {
        if (labelHeader == null || labelFooter == null) return;
        if (labelOrientation == NumericBoxOrientation.Vertical)
        {
            // 260428Cl 追加: 垂直配置ではラベルは独立行になるため、ベースライン整合用 Padding.Top をリセットし、
            // ラベル底辺/上辺を textBox に寄せる配置 (header=BottomLeft, footer=TopLeft) にする。
            labelHeader.Dock = DockStyle.Top;
            labelFooter.Dock = DockStyle.Bottom;
            labelHeader.TextAlign = ContentAlignment.BottomLeft;
            labelFooter.TextAlign = ContentAlignment.TopLeft;
        }
        else
        {
            labelHeader.Dock = DockStyle.Left;
            labelFooter.Dock = DockStyle.Right;
            labelHeader.TextAlign = ContentAlignment.TopLeft;
            labelFooter.TextAlign = ContentAlignment.TopRight;
        }
        applyWidthMode();                                                                                                                             // 260617Cl 追加: 配置変更時にヘッダ固定幅(HeaderWidth)/数値欄幅モードを再評価 (Vertical では固定解除→AutoSize へ)
        updateLabelVisibility();
        updateLabelBaselines();                                                                                                                       // 260428Cl 追加: 配置変更時にも再計算
    }

    // 260424Cl 追加 HeaderText/FooterTextが空ならラベルを非表示にして余白(Vertical時は改行、Horizontal時はPadding分)を詰める
    private void updateLabelVisibility()
    {
        if (labelHeader == null || labelFooter == null) return;
        labelHeader.Visible = !string.IsNullOrEmpty(labelHeader.Text);
        labelFooter.Visible = !string.IsNullOrEmpty(labelFooter.Text);
        applyDockOrder();                                                                                                                             // (260428Ch) Visible更新でRight dockのfooter/spin順が入れ替わるのを防ぐ
        applyWidthMode(); // 260621Cl: ヘッダ/フッタ可視変化を幅モデルへ反映 (旧 refreshWidthMode)
    }

    #region 260621Cl 改修: NumericBox の幅モデルを HeaderWidth/FooterWidth/ValueBoxWidth に整理 (旧 i18n M1/M2/M3 + DefaultValueBoxWidth + AutoSizeWidth を撤去)
    // 設計 (Horizontal 配置のみ。Vertical はラベルが独立行のため横幅ルール非適用):
    //   ①  HeaderWidth   : -1=labelHeader AutoSize / >=0=固定幅 (AutoEllipsis でクリップ + hover tooltip)
    //   ①' FooterWidth   : -1=labelFooter AutoSize / >=0=固定幅 (HeaderWidth と対称)
    //   ②  ValueBoxWidth : -1=textBox Dock=Fill (残り幅を占有・全体幅は外形/親が決める)。本体を Dock=Fill/Top/Bottom
    //                          にした場合は数値欄が横に伸び縮みする。
    //                      >=0=textBox を固定幅 (Dock=Left) にする。外形幅の決まり方で 2 モードに分かれる:
    //                        ②a 本体が横に引き伸ばされない場合: 本体を AutoSize にして全体サイズを
    //                            「ヘッダ + 数値欄 + フッタ + spin」へ自動決定する (デザイナ上でもサイズ変更不可)。
    //                        ②b 本体が Dock=Fill/Top/Bottom で横に引き伸ばされる場合 (260726Cl 変更): 外形幅は親が
    //                            決めるので本体 AutoSize は false のまま、数値欄は ValueBoxWidth 固定を維持し、
    //                            余り幅は labelFooter を Dock=Fill にして吸収させる (FooterText 側が伸び縮みする)。
    //                            260726Cl 変更前は「>=0 でも固定を解除し数値欄を Fill に戻す」だった。
    //   基底の AutoSize/AutoSizeMode はデザイナ非表示 (②aで内部管理。consumer 直接操作は不可)。
    // 旧実装(260617〜)の DefaultValueBoxWidth(静的 54px 全体レバー)・M2(ヘッダ自動クリップ)・親 Flow/Table 自動 M3・
    // 独立した AutoSizeWidth プロパティは撤去した (ValueBoxWidth>=0 が AutoSize を兼ねる)。最低可読幅が要る箇所は
    // 各フォームで HeaderWidth/ValueBoxWidth を明示設定する方針。旧コードは git 履歴の本リビジョン以前を参照。

    private int valueBoxWidth = -1;   // -1=Fill(本体 Dock 時は数値欄が伸縮), >=0=固定幅(論理px)。本体 Dock 時はフッタが伸縮

    /// <summary>数値欄(textBox)の幅(論理px)。-1 (既定) で残り幅を Fill (全体幅は外形/親が決める)。
    /// このとき本体を Dock=Fill/Top/Bottom にすると数値欄が横に伸び縮みする。
    /// >=0 で textBox をこの幅(論理px→DPIスケール)に固定する。Horizontal 配置のときのみ有効。
    /// 本体が横に引き伸ばされない場合は本体を AutoSize にして全体サイズを「ヘッダ + 数値欄 + フッタ + spin」へ
    /// 自動決定する (デザイナ上でもサイズ変更不可)。本体が Dock=Fill/Top/Bottom で横に引き伸ばされる場合は
    /// 外形幅を親に任せたまま数値欄の固定幅を維持し、余り幅は labelFooter (FooterText) が Dock=Fill で吸収して
    /// 伸び縮みする (260726Cl 変更。フッタ文字は数値欄の直後に置かれ <see cref="FooterWidth"/> は無視される)。</summary>
    [DefaultValue(-1)]
    [Category("Value box")]
    //[Description("数値欄の幅(論理px)。-1 で残り幅を Fill。>=0 で固定幅+本体 AutoSize。本体が Dock で横伸縮する場合は Fill に戻る。")] // 260726Cl 変更前
    [Description("数値欄の幅(論理px)。-1 で残り幅を Fill (本体 Dock 時は数値欄が伸縮)。>=0 で固定幅 (本体 Dock 時は代わりにフッタが伸縮、非 Dock 時は本体 AutoSize)。")]
    public int ValueBoxWidth
    {
        get => valueBoxWidth;
        set { if (valueBoxWidth == value) return; valueBoxWidth = value; applyWidthMode(); }
    }

    // Horizontal 配置か (Vertical ではヘッダ=Dock.Top で横幅ルールは無意味)。
    private bool horizontalLayout => labelOrientation == NumericBoxOrientation.Horizontal;
    // ① ヘッダ固定幅モードが有効か (Horizontal かつ HeaderWidth>=0)。
    private bool headerWidthFixed => headerWidth >= 0 && horizontalLayout;
    // ①' フッタ固定幅モードが有効か (Horizontal かつ FooterWidth>=0)。HeaderWidth と対称。
    private bool footerWidthFixed => footerWidth >= 0 && horizontalLayout;
    // 本体が Dock で横に引き伸ばされるか (Fill/Top/Bottom)。このとき外形幅は親が決まるため本体 AutoSize は使えない。
    private bool dockStretchesHorizontally => Dock is DockStyle.Fill or DockStyle.Top or DockStyle.Bottom;
    // ② 数値欄を固定幅にするか (Horizontal かつ ValueBoxWidth>=0)。260726Cl: 本体が Dock で横伸縮する場合も固定を維持する
    // (変更前は !dockStretchesHorizontally を含み、Dock 時は固定を解除して数値欄を Fill に戻していた)。
    private bool valueBoxWidthFixed => valueBoxWidth >= 0 && horizontalLayout;                                                                        // 260726Cl 追加
    // ②a 数値欄固定幅 + 本体 AutoSize モードが有効か (②かつ本体が横に引き伸ばされない)。
    private bool valueBoxFixed => valueBoxWidthFixed && !dockStretchesHorizontally;
    // ②b 260726Cl 追加 フッタ伸縮モードが有効か (②かつ本体が Dock で横に引き伸ばされる)。
    // このとき数値欄は固定幅のまま、余り幅は labelFooter(Dock=Fill) が吸収する。本体 AutoSize は false のまま (外形幅は親が決める)。
    private bool footerStretches => valueBoxWidthFixed && dockStretchesHorizontally;

    // HeaderWidth/FooterWidth/ValueBoxWidth を現在値からレイアウトへ一括反映する。
    private void applyWidthMode()
    {
        if (labelHeader == null || textBox == null) return;

        // ②b 260726Cl 追加: フッタ伸縮モードの付け外し。Fill 役が textBox ↔ labelFooter で入れ替わるため、
        // フッタと spin の Dock、および z-order をここで切り替える (Vertical では footerStretches=false なので従来どおり)。
        var stretch = footerStretches;
        if (labelFooter != null && horizontalLayout)
        {
            if (stretch)
            {   // Label は AutoSize=true だと Dock=Fill でも文字幅までしか伸びないため、Fill にする前に AutoSize を落とす
                if (labelFooter.AutoSize) labelFooter.AutoSize = false;
                if (!labelFooter.AutoEllipsis) labelFooter.AutoEllipsis = true;                  // 親が狭くて余り幅が負のときは省略記号でクリップ
            }
            var footerDock = stretch ? DockStyle.Fill : DockStyle.Right;
            var footerAlign = stretch ? ContentAlignment.TopLeft : ContentAlignment.TopRight;   // 伸びた領域の左端 (=数値欄/spin の直後) にフッタ文字を置く
            if (labelFooter.Dock != footerDock) labelFooter.Dock = footerDock;
            if (labelFooter.TextAlign != footerAlign) labelFooter.TextAlign = footerAlign;
        }
        // spin ボタンは常に数値欄の直後に置く (伸縮モードで Dock=Right のままだと伸びたフッタの更に右端へ飛ぶ)。
        var spinDock = stretch ? DockStyle.Left : DockStyle.Right;
        if (spinButtonPanel != null && spinButtonPanel.Dock != spinDock) spinButtonPanel.Dock = spinDock;
        applyDockOrder();

        // Vertical: ヘッダ/フッタは独立行(Dock=Top/Bottom)で横幅競合が無い。
        // 横幅ルールは適用せず従来どおり (ヘッダ/フッタ AutoSize / 数値欄 Fill / 本体は外形幅) に保つ。
        if (!horizontalLayout)
        {
            applyLabelWidth(labelHeader, false, 0);
            applyLabelWidth(labelFooter, false, 0);
            if (textBox.Dock != DockStyle.Fill) textBox.Dock = DockStyle.Fill;
            if (AutoSize) AutoSize = false;
            return;
        }

        // ① HeaderWidth / ①' FooterWidth: -1=AutoSize / >=0=固定幅(ellipsis でクリップ + hover tooltip)
        applyLabelWidth(labelHeader, headerWidthFixed, headerWidth);
        // ②b 260726Cl: フッタ伸縮モードのときフッタ幅は Dock=Fill が決める (AutoSize/AutoEllipsis は上のブロックで設定済み) ので、
        // FooterWidth 指定は無視する。
        if (!stretch)
            applyLabelWidth(labelFooter, footerWidthFixed, footerWidth);

        // ② ValueBoxWidth: 固定幅 (Dock=Left + Width) か、Fill (横伸縮) か。
        // 260726Cl 変更: 固定するのは ValueBoxWidth>=0 のときすべて。本体が Dock で横引き伸ばしの場合 (=②b) も固定を維持し、
        // 余り幅はフッタ(Dock=Fill)が吸収する (変更前は Dock 引き伸ばし時に固定を解除して数値欄を Fill に戻していた)。
        if (valueBoxWidthFixed)
        {
            int bw = LogicalToDeviceUnits(valueBoxWidth);   // 高DPI対応
            if (textBox.Dock != DockStyle.Left) textBox.Dock = DockStyle.Left;
            if (textBox.Width != bw) textBox.Width = bw;
        }
        else
        {
            if (textBox.Dock != DockStyle.Fill) textBox.Dock = DockStyle.Fill;
        }

        // valueBoxFixed のとき本体を AutoSize にし、全体サイズを GetPreferredSize の合算へ自動決定する。
        // デザイナ上でもサイズ変更不可にするため DesignMode でも適用する (作者方針 260621Cl)。
        // 260621Cl: AutoSizeMode を GrowAndShrink に明示する。既定の GrowOnly だと preferred 幅が下限になり
        // 「広げられるが縮められない」=デザイナでサイズ変更不可にならない。GrowAndShrink で preferred 幅に固定する。
        // 260621Cl: bool wantAuto = valueBoxFixed; は valueBoxFixed の 1:1 エイリアスのため除去しインライン化 (260622Cl)
        if (valueBoxFixed && base.AutoSizeMode != System.Windows.Forms.AutoSizeMode.GrowAndShrink)
            base.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
        if (AutoSize != valueBoxFixed) AutoSize = valueBoxFixed;
        if (valueBoxFixed) PerformLayout();
    }

    // ラベル(header/footer)を固定幅(ellipsis でクリップ+hover tooltip)または AutoSize に設定する。HeaderWidth/FooterWidth 共通。
    // 同値なら代入しない (AutoEllipsis/AutoSize/Width の無駄な Invalidate・再レイアウトを抑止)。
    private void applyLabelWidth(Label label, bool fixedWidth, int logicalWidth)
    {
        if (label == null) return;
        if (fixedWidth)
        {
            if (label.AutoSize) label.AutoSize = false;
            if (!label.AutoEllipsis) label.AutoEllipsis = true;
            int w = LogicalToDeviceUnits(logicalWidth);   // 高DPI対応 (論理px→デバイスpx)
            if (label.Width != w) label.Width = w;
        }
        else
        {
            if (!label.AutoSize) label.AutoSize = true;
            if (label.AutoEllipsis) label.AutoEllipsis = false;
        }
    }

    // valueBoxFixed (本体 AutoSize) のとき親(または自身)が問い合わせる優先サイズ = ヘッダ + 数値欄 + フッタ + spin。
    // 260726Cl: ②b フッタ伸縮モード(footerStretches)でも同じ式を返す。本体 AutoSize は false だが、AutoSize な親
    // (TableLayoutPanel の AutoSize 列など) に問い合わせられたとき「何もクリップしない最小幅」を返せるようにするため。
    public override Size GetPreferredSize(Size proposedSize)
    {
        if (valueBoxWidthFixed && labelHeader != null && textBox != null)
        {
            int hw = labelHeader.Visible ? (headerWidthFixed ? LogicalToDeviceUnits(headerWidth) : labelHeader.PreferredWidth) : 0;
            int bw = LogicalToDeviceUnits(valueBoxWidth);
            // ②b では FooterWidth を無視して Dock=Fill にしているので、優先幅も文字幅 (PreferredWidth) の方を使う
            int fw = labelFooter is { Visible: true } ? (footerWidthFixed && !footerStretches ? LogicalToDeviceUnits(footerWidth) : labelFooter.PreferredWidth) : 0;
            int sw = spinButtonPanel is { Visible: true } ? spinButtonPanel.Width : 0;
            return new Size(hw + bw + fw + sw, Height);
        }
        return base.GetPreferredSize(proposedSize);
    }

    // 260621Cl 追加: valueBoxFixed のとき幅を preferred に強制し、デザイナのサイズ変更を実効的に無効化する。
    // 素の ControlDesigner は AutoResizeHandles=false でリサイズハンドルを消さず、AutoSizeMode=GrowAndShrink の
    // レイアウト・スナップバックだけではデザイナのドラッグを確実に弾けない。bounds 設定段で幅を上書きすれば、
    // デザイナがドラッグで与えた幅も即 preferred に戻る(=実効的にサイズ変更不可)。高さは content 追従で従来どおり可変。
    // 260622Cl: DesignMode 限定に変更。実行時は AutoSize=true+GrowAndShrink が既に preferred 幅へスナップするため
    // この上書きは不要で、毎 bounds 設定での GetPreferredSize (labelHeader/Footer.PreferredWidth のテキスト計測×2) が
    // レイアウトのホットパスに乗っていた。デザイナのドラッグ抑止という本来の目的は DesignMode のみで足りる。
    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (DesignMode && valueBoxFixed && labelHeader != null && textBox != null)
            width = GetPreferredSize(Size.Empty).Width;
        base.SetBoundsCore(x, y, width, height, specified);
    }

    // 260617Cl: Handle 作成時 / Per-Monitor DPI 変化時に固定幅(HeaderWidth/ValueBoxWidth)を再スケールする。
    // プロパティ設定/コンストラクタはハンドル生成前(DeviceDpi=96)に走るため、その時点では論理値=物理値のまま
    // stamp される。実際の DPI が確定する OnHandleCreated と、モニタ移動時の OnDpiChangedAfterParent で
    // 再計算しないと高DPIで固定幅がずれる (姉妹コントロール IndexControl.cs と同じ定石)。
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);   // UserControlBase の ToolTip relay を維持
        applyUpDownWidth();        // 260728Cl 追加: spin ボタン幅も確定した DeviceDpi へ再スケールする (幅モードより先に確定させる)
        applyWidthMode();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        applyUpDownWidth();        // 260728Cl 追加
        applyWidthMode();
    }
    #endregion




    private bool skipTextChangeEvent = false;//テキストチェンジイベント自体をキャンセルする　
    private void textBox_TextChanged(object sender, EventArgs e)
    {
        if (DesignMode)
            return;

        if (skipTextChangeEvent || SkipEventDuringInput)
            return;
        // try/catch は textBox.Lines / SelectionStart 周辺で稀に発生する境界例外への保険
        try
        {
            var d = EvaluateFormulaAtCursor(); // 260717Cl: Calculate と丸ごと重複していたカーソル行特定→式評価を集約
            if (!double.IsNaN(d) && d != this.numericalValue)
            {
                if (RestrictLimitValue)
                {
                    if (d > Maximum) { d = Maximum; this.numericalValue = Maximum; refreshText(); } // 260730Cl 変更: refreshText 経由へ統一 (旧: textBox.Text = GetString();)
                    if (d < minimum) { d = minimum; this.numericalValue = Minimum; refreshText(); } // 260730Cl 変更: 同上
                }

                this.numericalValue = d;
                ValueChanged?.Invoke(this, e);
            }
        }
        catch { }
    }

    private void textBox_KeyPress(object sender, KeyPressEventArgs e)
    {
        if ((e.KeyChar == 13 && ModifierKeys == Keys.Shift) || (e.KeyChar == 10 && ModifierKeys == Keys.Control))
            e.Handled = true;
    }

    //260801Cl 追加: SHIFT+ENTER (式の評価) が、AcceptButton を持つフォームでは効かなかった。
    //Form.ProcessDialogKey は ENTER を AcceptButton へ回すが、その除外条件は Alt|Control だけで Shift は含まれないため、
    //OK ボタンが先に PerformClick され textBox_KeyDown まで届かない (CommonDialog / FormSuperStructure /
    //FormResolution / FormAnotherSpaceGroup などで発生)。ProcessCmdKey は ProcessDialogKey より前に、かつ
    //フォーカス中のコントロールから親へ遡って呼ばれるので、ここで拾えばフォームの AcceptButton 有無によらず動く。
    //true を返すと textBox_KeyDown は走らないので二重評価にはならない。
    //★ Calculate を直接呼ばずに textBox_KeyDown へ委譲すること。あちらは Calculate の後に公開イベント KeyDown を
    //再送出しており、SearchCrystalControl がそれを購読して Enter (修飾キーを見ない) で検索を実行している
    //(SearchCrystalControl の textBoxSearchName_KeyDown、姉妹アプリ 4 本にも同じ配線がある)。直接呼ぶと Shift+Enter でその検索が走らなくなる。(261230Cl 訂正)
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if ((keyData == (Keys.Return | Keys.Shift) || keyData == (Keys.Return | Keys.Control)) && textBox.Focused)
        {
            textBox_KeyDown(textBox, new KeyEventArgs(keyData));
            return true;
        }

        //260801Cl 追加: 修飾キー無しの ENTER も同じ理由で AcceptButton に先取りされる。
        //SkipEventDuringInput (既定 true) の間は入力途中の文字列が numericalValue に反映されておらず、
        //確定は「ENTER を押す」か「フォーカスが外れる」かの 2 つしかない。AcceptButton 付きのフォームでは
        //PerformClick がフォーカスを移さないまま OK ハンドラが走るため、入力した数値が捨てられていた
        //(マウスで OK を押した場合は Leave が先に走るので確定される、という非対称もあった)。
        //ここで先に確定させてから、ENTER 自体は消費せず通常どおり AcceptButton へ流す。
        //二重確定にはならない (2 回目は値が変わらないので ValueChanged が上がらない)。
        if (keyData == Keys.Return && textBox.Focused && SkipEventDuringInput)
            textBox_Leave(textBox, EventArgs.Empty);

        //260801Cl 追加: ↑↓ による増減。単一行 TextBox は ↑↓ を入力キーとして要求しないため、放っておくと
        //ContainerControl.ProcessDialogKey がフォーカス移動に使ってしまい textBox_KeyDown までは届かない。
        //条件判定は tryStepByArrowKey 側に集約。修飾キー付き (Ctrl+↑ 等) は完全一致で除外する。
        if ((keyData == Keys.Up || keyData == Keys.Down) && tryStepByArrowKey(keyData))
            return true;

        return base.ProcessCmdKey(ref msg, keyData);
    }

    //260801Cl 追加: ↑↓ で値を増減する。スピンボタン (SpinButton) は SetStyle(ControlStyles.Selectable, false) で
    //フォーカスを取らない設計なので、これが無いとキーボードから値を変える手段が一つも無かった
    //(260413Cl に NumericUpDown を自前実装へ置き換えた際に失われた退行。姉妹アプリ 4 本も同様)。
    //有効にする条件は 3 つとも満たすときだけ (作者指定):
    //  ・この NumericBox の入力欄にフォーカスがある      … 他のコントロールの ↑↓ を横取りしない
    //  ・ShowUpDown が true                              … スピンボタンが出ていない個体では増減の意味が無い
    //  ・Multiline が false                              … 複数行ではキャレットの行移動に ↑↓ が必要
    //増減量はスピンボタンのクリックと同じ applySpinStep に委譲するので、マウスとキーボードで挙動が完全に一致する
    //(SmartIncrement が有効なら桁に応じた 1→2→5 刻みもそのまま効く)。
    private bool tryStepByArrowKey(Keys keyCode)
    {
        if (!ShowUpDown || Multiline || !textBox.Focused || ReadOnly)
            return false;
        if (keyCode == Keys.Up) { applySpinStep(1); return true; }
        if (keyCode == Keys.Down) { applySpinStep(-1); return true; }
        return false;
    }

    private void textBox_KeyDown(object sender, KeyEventArgs e)
    {
        //260801Cl 追加: 単一行 TextBox は ↑↓ を入力キーとして要求しないので、ここではなく ProcessCmdKey 側で拾う。
        //万一この経路に来た場合のために同じ処理へ委譲しておく (二重適用は起きない。ProcessCmdKey が先に消費するため)。
        if (e.Modifiers == Keys.None && tryStepByArrowKey(e.KeyCode))
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            return;
        }

        if ((e.Control || e.Shift) && e.KeyCode == Keys.Return)
            Calculate(sender, e);
        // 261230Cl 変更前
        //else if (e.KeyCode == Keys.Return && SkipEventDuringInput)
        //{
        //    SkipEventDuringInput = false;
        //    textBox_TextChanged(sender, e);
        //    SkipEventDuringInput = true;
        //}
        else if (e.KeyCode == Keys.Return)
            textBox_Leave(sender, e); // 261230Cl 変更: 入力の確定 (ProcessCmdKey と同じ。SkipEventDuringInput の判定も textBox_Leave の中)

        KeyDown?.Invoke(sender, e);
    }

    /// <summary>260717Cl 追加 (/simplify): 先頭行からカーソル行までを数式として評価する
    /// (textBox_TextChanged / Calculate に丸ごと重複していたカーソル行特定→式配列→評価の 12 行を集約)。</summary>
    private double EvaluateFormulaAtCursor()
    {
        if (textBox.Lines.Length == 0) return double.NaN; // 261231Cl 追加: 空の欄で Ctrl/Shift+Enter を押すと、下の Array.Copy が例外を投げていた
        int count = 0, selectionLine = 0;
        for (int i = 0; i < textBox.Lines.Length; i++)
        {
            count += textBox.Lines[i].Length + 2;
            if (count > textBox.SelectionStart)
            {
                selectionLine = i;
                break;
            }
        }
        var formula = new string[selectionLine + 1];
        Array.Copy(textBox.Lines, formula, selectionLine + 1);
        return NumericalFormula.GetNumetricValue(formula);
    }

    public void Calculate(object sender, EventArgs e)
    {
        var d = EvaluateFormulaAtCursor(); // 260717Cl: textBox_TextChanged と重複していた 12 行を集約
        if (!double.IsNaN(d))
        {
            skipTextChangeEvent = true;
            if (RestrictLimitValue) // 260704Cl 追加: 数式評価 (Ctrl/Shift+Enter) も Value setter と同じ Min/Max clamp を通す (従来は範囲外値が直接入った)
            {
                if (d > Maximum) d = Maximum;
                if (d < Minimum) d = Minimum;
            }
            this.numericalValue = d;
            if (textBox.Multiline)
            {
                // 261230Cl 変更前
                //if (textBox.Text.IndexOf("\r\n", textBox.SelectionStart, StringComparison.Ordinal) >= 0)
                //    textBox.Text = textBox.Text.Remove(textBox.Text.IndexOf("\r\n", textBox.SelectionStart, StringComparison.Ordinal));
                int lineEnd = textBox.Text.IndexOf("\r\n", textBox.SelectionStart, StringComparison.Ordinal); // 261230Cl 変更: カーソル行の終わり
                if (lineEnd >= 0)
                    textBox.Text = textBox.Text[..lineEnd];

                textBox.Text += "\r\n" + GetString();
            }
            else
            {
                textBox.Text = GetString();
            }

            this.numericalValue = d;
            ValueChanged?.Invoke(this, e);

            skipTextChangeEvent = false;
            textBox.SelectionStart = textBox.Text.Length;
        }
    }

    /// <summary>現在のnumericalValueからテキストボックスに表示する文字列を作って返す (261230Cl 訂正)</summary>
    internal string GetString()
    {
        var threshold = DecimalPlaces >= 0 ? Math.Pow(10, -decimalPlaces) : 0.0000000001;

        // 260426Cl 整理: Invoke の args 引数 (null) を省略
        if (InvokeRequired)
            //return (string)Invoke(new Func<string>(GetString)); // 261111Cl 変更前
            return Invoke(GetString); // 261111Cl 変更: 型付きの Invoke<T>(Func<T>) (意味は同じ)

        string text = "";
        if (double.IsNaN(numericalValue))
            //return double.NaN.ToString(); // 261025Cl 変更前
            return NaNText ?? double.NaN.ToString(); // 261025Cl 変更: NaNText を設定したときだけその文字列 (化学組成フォームの「価数未設定」を空欄や ? で見せるため)

        if (numericalValue != 0 && ShowFraction) //分数で表示するとき
        {
            int j = (int)Math.Ceiling(numericalValue - 1);
            foreach (var denom in new[] { 2, 3, 4, 5, 6, 8, 9, 10, 11, 12 })
                for (int i = 1; i < denom && text == ""; i++)
                    if ((i == 1 || denom % i != 0) && Math.Abs(numericalValue - j - i / (double)denom) < threshold)
                        text = $"{i + (denom * j)}/{denom}";
        }
        if (numericalValue > -1 && numericalValue < 1 && ShowTrigonomeric && !text.Contains('/'))//三角関数で表示 (既に分数表示されているときは除く)
        {
            //sin関数は -89 <= x <= 89の範囲で1刻み (度単位)
            //260317Cl 変更: Enumerable.Range → ValueEnumerable.Range
            // foreach (var a in ValueEnumerable.Range(-89, 179)) // 261111Cl 変更前
            foreach (var a in Enumerable.Range(-89, 179)) // 261111Cl 変更: ZLinq を外したので標準 LINQ
                if (a != 0 && Math.Abs(numericalValue - Math.Sin(a / 180.0 * Math.PI)) < threshold)
                {
                    text = $"sin({a})";
                    break;
                }
        }

        if (text.Length == 0)
        {
            // 260608Cl 変更: FormatSpecifier が有効ならそちらを優先し DecimalPlaces を無視する。
            //               無効/空文字の場合は従来どおり DecimalPlaces ベースの書式を使う。
            //text = numericalValue.ToString(DecimalPlaces >= 0 ? $"f{DecimalPlaces}" : "");
            var format = formatSpecifierValid ? formatSpecifier : (DecimalPlaces >= 0 ? $"f{DecimalPlaces}" : "");
            text = numericalValue.ToString(format);
            // 261118Cl 追加: .NET Core 3.0 以降は 0 に丸まる小さな負の値 (-0.0001 など) と負のゼロを "-0.000" と書く。
            //   主画面の Euler 角 Φ が "-0.000" と出ていた。数字が 0 だけなら符号を外す (指数表記の "-0.00E+000" も同じ)
            if (text.StartsWith('-') && !text.Any(c => c is >= '1' and <= '9'))
                text = text[1..];
            //if (TrimEndZero && text.Contains('.')) // 261124Cl 変更前: 指数表記の指数のゼロまで削り (1.2E-10 → 1.2E-1)、小数点がカンマのカルチャでは削らなかった (codex2 第 2 回 C2-21)
            //    text = text.TrimEnd('0').TrimEnd('.'); // 260717Cl: 配列生成不要の char オーバーロードへ
            var decimalSeparator = System.Globalization.NumberFormatInfo.CurrentInfo.NumberDecimalSeparator; // 261124Cl 変更: ToString(format) と同じ現在のカルチャの小数点。指数表記には触れない
            if (TrimEndZero && text.Contains(decimalSeparator) && text.IndexOfAny(['E', 'e']) < 0)
                text = text.TrimEnd('0').TrimEnd(decimalSeparator.ToCharArray());

            if (thousandsSeparator)                                                                                                                    // 260729Cl 追加: これまでフラグ未参照で常時区切っていた (既定 true なので表示は不変)
                text = separateThousands(text);
        }
        //if (!text.StartsWith('-') && ShowPositiveSign && text != "0") // 261230Cl 変更前
        // 261230Cl 変更: 書式の指定で既に「+」が付いた文字列には重ねない。0 は桁数・指数表記によらず (0.00、0.00E+000) 「0」と同じく「+」を付けない
        var isZero = text.Contains('0') && !text.Any(c => c is >= '1' and <= '9'); // 261230Cl 追加
        if (ShowPositiveSign && !isZero && !text.StartsWith('-') && !text.StartsWith('+'))
            text = "+" + text;

        return text;
    }

    private static string separateThousands(string valueString)
    {
        // 261124Cl 追加: 小数点がカンマのカルチャ (de, fr など) では、小数のカンマを区切りと取り違えて 1234,5 → 1,234,5 としていた。
        //  また N 書式で区切り済みの文字列 (1,234,567.50) を再び分けて、整数部の 1 しか残らなかった (codex2 第 3 回 C2-21)。
        //  小数点が '.' のカルチャで、整数部が数字 (と先頭の符号) だけのときに限って区切る。それ以外は触れない
        if (System.Globalization.NumberFormatInfo.CurrentInfo.NumberDecimalSeparator != ".")
            return valueString;
        int point = valueString.IndexOf('.');
        var integerPart = point >= 0 ? valueString[..point] : valueString;
        if (integerPart.Length == 0 || !integerPart.All(c => char.IsAsciiDigit(c) || c == '-' || c == '+'))
            return valueString;
        var decimalPoint = '.';
        if (valueString.Contains(','))
            decimalPoint = ',';

        var integer = valueString.Split(decimalPoint); // 260717Cl: 配列生成不要の char オーバーロードへ
        for (int i = integer[0].Length - 3; i > 0; i -= 3)
        {
            if (integer[0][i - 1] != '-')
                integer[0] = integer[0].Insert(i, ",");
        }
        valueString = integer[0];
        if (integer.Length == 2)
            valueString += decimalPoint + integer[1];
        return valueString;
    }

    // 260426Cl 整理: 古いMultiline自動高さ調整コード (コメントアウト済) は撤去。Designer.cs から購読されている本体だけ残す。
    private void textBox_FontChanged(object sender, EventArgs e) => ValueFont = textBox.Font;

    // 260428Cl 追加: textBox のテキストベースラインに合わせて labelHeader/labelFooter の Padding.Top を動的調整する。
    // フォントの ascent/lineSpacing 比率から各々の rendered baseline 位置を計算し、Padding.Top で揃える。
    // 垂直配置時はラベルが独立行のためベースライン整合不要 → Padding.Top をリセット。
    private void updateLabelBaselines()
    {
        if (textBox == null || labelHeader == null || labelFooter == null) return;
        if (textBox.Font == null || labelHeader.Font == null || labelFooter.Font == null) return;
        if (textBox.ClientSize.Height <= 0) return;

        if (labelOrientation == NumericBoxOrientation.Vertical)
        {
            resetPaddingTop(labelHeader);
            resetPaddingTop(labelFooter);
            return;
        }

        // textBox の text baseline Y (NumericBox 座標系)
        var tbFont = textBox.Font;
        var tbLineH = tbFont.GetHeight();
        var tbAscent = ascentPx(tbFont);
        var tbClientH = textBox.ClientSize.Height;
        var tbBorder = (textBox.Height - tbClientH) / 2f;
        var targetY = textBox.Top + tbBorder + (tbClientH - tbLineH) / 2f + tbAscent;

        setLabelPaddingForBaseline(labelHeader, targetY);
        setLabelPaddingForBaseline(labelFooter, targetY);

        static void setLabelPaddingForBaseline(Label label, float targetY)
        {
            // TopLeft 配置: text top = label.Top + Padding.Top, baseline = text top + ascent
            // → Padding.Top = targetY - label.Top - ascent
            var newTop = Math.Max(0, (int)Math.Round(targetY - label.Top - ascentPx(label.Font)));
            if (label.Padding.Top == newTop) return;
            // 261230Cl 変更前
            //var p = label.Padding;
            //p.Top = newTop;
            //label.Padding = p;
            label.Padding = label.Padding with { Top = newTop }; // 261230Cl 変更
        }

        static void resetPaddingTop(Label label)
        {
            if (label.Padding.Top == 0) return;
            // 261230Cl 変更前
            //var p = label.Padding;
            //p.Top = 0;
            //label.Padding = p;
            label.Padding = label.Padding with { Top = 0 }; // 261230Cl 変更
        }

        static float ascentPx(Font font)
        {
            var fam = font.FontFamily;
            return font.GetHeight() * fam.GetCellAscent(font.Style) / fam.GetLineSpacing(font.Style);
        }
    }

    // 260426Cl 整理: Multiline時の旧自動サイズ計算 (コメントアウト済) は撤去。Designer.cs から購読されているため空でも残す。
    private void numericBox_SizeChanged(object sender, EventArgs e) { }

    // 260413Cl 追加 SpinButton置き換えに伴い、Up/Downを分離したハンドラに書き換え
    private void spinButton_UpClick(object sender, EventArgs e) => applySpinStep(+1);
    private void spinButton_DownClick(object sender, EventArgs e) => applySpinStep(-1);

    // 260413Cl 追加 旧numericUpDown_ValueChangedの処理を direction 引数化して共通化
    private void applySpinStep(int direction)
    {
        if (SmartIncrement)
        {
            double value = Math.Abs(this.Value);

            // 261230Cl 変更前
            //int n = 0;
            int sign = this.Value > 0 ? 1 : -1;

            //if (value != 0)
            //    n = (int)(Math.Floor(Math.Log10(Math.Abs(value))));
            //else if (DecimalPlaces >= 0)
            //    n = -DecimalPlaces;
            //else
            //    n = -1;
            int n = value != 0 ? (int)Math.Floor(Math.Log10(value)) // 261230Cl 変更: 値の桁 (value は絶対値)
                : DecimalPlaces >= 0 ? -DecimalPlaces : -1;

            double step = 0;
            if ((direction == 1 && sign == 1) || (direction == -1 && sign == -1))
            {
                if (value < Math.Pow(10, n) * 2.0)
                    step = Math.Pow(10, n - 1);
                else if (value < Math.Pow(10, n) * 4.0)
                    step = Math.Pow(10, n - 1) * 2;
                else
                    step = Math.Pow(10, n - 1) * 5;
                if (DecimalPlaces >= 0)
                    step = Math.Max(step, Math.Pow(10, -DecimalPlaces));
                value += step;
            }
            else
            {
                if (value > Math.Pow(10, n) * 4.0)
                    step = Math.Pow(10, n - 1) * 5;
                else if (value > Math.Pow(10, n) * 2.0)
                    step = Math.Pow(10, n - 1) * 2;
                else if (value > Math.Pow(10, n) * 1.0)
                    step = Math.Pow(10, n - 1) * 1;
                else
                    step = Math.Pow(10, n - 1) * 0.5;
                if (DecimalPlaces >= 0)
                    step = Math.Max(step, Math.Pow(10, -DecimalPlaces));
                value -= step;
            }
            if (value != 0)
            {
                n = (int)(Math.Floor(Math.Log10(Math.Abs(value))));
                double a = Math.Round(value / Math.Pow(10, n - 1), MidpointRounding.ToEven);
                double b = Math.Pow(10, n - 1);
                this.Value = sign * a * b;
            }
            else
                this.Value = 0;
        }
        else
        {
            this.Value += direction * UpDown_Increment;
        }
    }


    private void textBox_Leave(object sender, EventArgs e)
    {
        if (SkipEventDuringInput)
        {
            SkipEventDuringInput = false;
            textBox_TextChanged(sender, e);
            SkipEventDuringInput = true;
        }
    }

    private void textBox_Enter(object sender, EventArgs e) => textBox.SelectAll();
}

// 261231Cl 追加: NumericBox のラベルと上下ボタンの台。親のハンドルより先に Visible を true にすると、WinForms は子のハンドルをその場で (見えない仮の親の上に) 作る。
//              ReciPro の起動では数値欄だけで 400 個を超え、仮の親への一斉の通知も重なって、起動の時間の大きな部分を占めていた。
//              親のハンドルができるときに子も作られるので、それまで待つ。(デザイナが開けるよう、NumericBox の内側の型にはしない)
[ToolboxItem(false)]
internal sealed class NumericLabel : Label
{
    /// <summary>まだハンドルの無い親の中で見えるようになったところか (NumericPanel と共用)</summary>
    internal static bool WaitsForParent(System.Windows.Forms.Control c) => !c.IsHandleCreated && c.Visible && c.Parent is { IsHandleCreated: false };
    protected override void OnVisibleChanged(EventArgs e) { if (!WaitsForParent(this)) base.OnVisibleChanged(e); }
}

/// <summary>261231Cl 追加: <see cref="NumericLabel"/> と同じ</summary>
[ToolboxItem(false)]
internal sealed class NumericPanel : Panel
{
    protected override void OnVisibleChanged(EventArgs e) { if (!NumericLabel.WaitsForParent(this)) base.OnVisibleChanged(e); }
}
