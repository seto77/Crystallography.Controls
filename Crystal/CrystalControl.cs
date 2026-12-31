using MathNet.Numerics.LinearAlgebra.Double;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Crystallography.Controls;

[TypeConverter(typeof(DefinitionOrderTypeConverter))]
[ToolboxItem(true)] // 260605Cl 追加: 基底 UserControlBase の [ToolboxItem(false)] 継承を打ち消しデザイナのツールボックスに表示
public partial class CrystalControl : UserControlBase
{
    #region プロパティ、フィールド、イベントハンドラ

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool SkipEvent { get; set; } = false;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool SymmetryInformationVisible { get => FormSymmetryInformation.Visible; set => FormSymmetryInformation.Visible = value; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(false)] // 260607Cl
    public bool BeamInteractionVisible { get => FormBeamInteraction.Visible; set => FormBeamInteraction.Visible = value; }

    public bool StrainControlVisible => formStrain.Visible;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)] // 260607Cl
    public bool ColorControlVisible { get => colorControl.Visible; set => colorControl.Visible = value; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(0)] // 260607Cl
    public int SymmetrySeriesNumber { get => symmetryControl.SymmetrySeriesNumber; set => symmetryControl.SymmetrySeriesNumber = value; }

    #region Tab ページの表示/非表示

    [DefaultValue(true)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleBasicInfoTab { get => visibleBasicInfoTab; set { visibleBasicInfoTab = value; setTabPages(); } }
    //private bool visibleBasicInfoTab = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleBasicInfoTab { get; set { field = value; setTabPages(); } } = true; // (261106Ch) field へ集約
    [DefaultValue(true)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleAtomTab { get => visibleAtomTab; set { visibleAtomTab = value; setTabPages(); } }
    //private bool visibleAtomTab = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleAtomTab { get; set { field = value; setTabPages(); } } = true; // (261106Ch) field へ集約
    [DefaultValue(true)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleElasticityTab { get => visibleElasticityTab; set { visibleElasticityTab = value; setTabPages(); } }
    //private bool visibleElasticityTab = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleElasticityTab { get; set { field = value; setTabPages(); } } = true; // (261106Ch) field へ集約
    [DefaultValue(true)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleBondsPolyhedraTab { get => visibleBondsPolyhedraTab; set { visibleBondsPolyhedraTab = value; setTabPages(); } }
    //private bool visibleBondsPolyhedraTab = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleBondsPolyhedraTab { get; set { field = value; setTabPages(); } } = true; // (261106Ch) field へ集約
    [DefaultValue(true)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleReferenceTab { get => visibleReferenceTab; set { visibleReferenceTab = value; setTabPages(); } }
    //private bool visibleReferenceTab = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleReferenceTab { get; set { field = value; setTabPages(); } } = true; // (261106Ch) field へ集約
    [DefaultValue(true)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleEOSTab { get => visibleEOSTab; set { visibleEOSTab = value; setTabPages(); } }
    //private bool visibleEOSTab = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleEOSTab { get; set { field = value; setTabPages(); } } = true; // (261106Ch) field へ集約
    [DefaultValue(false)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleStressStrainTab { get => visibleStressStrainTab; set { visibleStressStrainTab = value; setTabPages(); } }
    //private bool visibleStressStrainTab = false;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleStressStrainTab { get; set { field = value; setTabPages(); } } = false; // (261106Ch) field へ集約
    [DefaultValue(false)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisiblePolycrystallineTab { get => visiblePolycrystallineTab; set { visiblePolycrystallineTab = value; setTabPages(); } }
    //private bool visiblePolycrystallineTab = false;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisiblePolycrystallineTab { get; set { field = value; setTabPages(); } } = false; // (261106Ch) field へ集約
    [DefaultValue(false)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleBoundTab { get => visibleBoundTab; set { visibleBoundTab = value; setTabPages(); } }
    //private bool visibleBoundTab = false;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleBoundTab { get; set { field = value; setTabPages(); } } = false; // (261106Ch) field へ集約
    [DefaultValue(false)] // 260607Cl
    //[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleLatticePlaneTab { get => visibleLatticePlaneTab; set { visibleLatticePlaneTab = value; setTabPages(); } }
    //private bool visibleLatticePlaneTab = false;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public bool VisibleLatticePlaneTab { get; set { field = value; setTabPages(); } } = false; // (261106Ch) field へ集約

    private void setTabPages()
    {
        tabControl.TabPages.Clear();
        if (VisibleBasicInfoTab) tabControl.TabPages.Add(tabPageBasicInfo);
        if (VisibleAtomTab) tabControl.TabPages.Add(tabPageAtom);
        //if (visibleBondsPolyhedraTab) tabControl.TabPages.Add(tabPageBondsPolyhedra);
        if (VisibleBondsPolyhedraTab) tabControl.TabPages.Add(tabPageBondsPolyhedra); // (261106Ch) field を保持するプロパティから読む
        if (VisibleBoundTab) tabControl.TabPages.Add(tabPageBounds);
        if (VisibleLatticePlaneTab) tabControl.TabPages.Add(tabPageLatticePlane);
        if (VisibleReferenceTab) tabControl.TabPages.Add(tabPageReference);
        if (VisibleEOSTab) tabControl.TabPages.Add(tabPageEOS);
        if (VisibleElasticityTab) tabControl.TabPages.Add(tabPageElasticity);
        if (VisibleStressStrainTab) tabControl.TabPages.Add(tabPageStrainStress);
        if (VisiblePolycrystallineTab) tabControl.TabPages.Add(tabPagePolycrystalline);
    }

    #endregion

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Crystal Crystal
    {
        get => crystal;
        set
        {
            crystal = value;
            if (crystal == null) return;
            // 261105Cl 追加 (監査 A13): 読み込み時の格子定数を持たない結晶 (CIF・AMC・クリップボード・データベースから来たもの) は、初めて表示した時の値を
            // 「Revert cell constants」の戻り先にする (結晶リストの XML から読んだ結晶は ConvertToCrystalList が保存済み)
            if (crystal.InitialA == 0)
                crystal.SaveInitialCellConstants();

            Enabled = !crystal.FlexibleMode;
            SetToInterface();
            // 原子位置チェック (strain control で選択した後、原子位置がおかしくなる問題の修正 (2017/05/29))
            if (crystal.ChemicalFormulaZ == 1)
            {
                // var before = crystal.Atoms.Select(a => a.Atom.Select(p => (p.X, p.Y, p.Z)).ToArray()).ToArray(); // 261129Cl 追加 (コード 8) // 261130Cl 変更前 (codex2 第 15 回の中: 座標だけ・null で落ちる)
                // 261130Cl 変更 (コード 8、codex2 第 15 回の中): 等価位置の座標に加えて、それを作った対称操作の回転部分 (異方性の温度因子の変換に効く) も比べる。
                //  未構築 (Atom や要素・操作が null) は「変わった」とみなす (null の鍵は SequenceEqual で一致しない)
                static (double, double, double, (double, double, double), (double, double, double), (double, double, double))[] signature(Atoms a)
                    => a.Atom == null || a.Atom.Any(p => p?.Operation == null) ? null
                    : [.. a.Atom.Select(p => (p.X, p.Y, p.Z, p.Operation.ApplyMatrix(1, 0, 0), p.Operation.ApplyMatrix(0, 1, 0), p.Operation.ApplyMatrix(0, 0, 1)))];
                var before = crystal.Atoms.Select(signature).ToArray();
                foreach (var a in crystal.Atoms)
                    a.ResetSymmetry(SymmetrySeriesNumber);
                // if (crystal.Atoms.Where((a, k) => !a.Atom.Select(p => (p.X, p.Y, p.Z)).SequenceEqual(before[k])).Any()) // 261130Cl 変更前 (2 行)
                //     crystal.NotifyStructureChanged();
                crystal.GetFormulaAndDensity();
                // 261130Cl 追加 (コード 8、codex2 第 13 回の B): 同じ結晶の等価位置を作り直して実際に変わったときだけ、密度も整えた後に、この結晶を使う解のキャッシュを捨てる
                // (同じ結晶を設定し直すたびに捨てると、有効なキャッシュまで失う)
                if (crystal.Atoms.Where((a, k) => before[k] == null || signature(a) is not { } now || !now.SequenceEqual(before[k])).Any())
                    crystal.NotifyStructureChanged();
                SetToInterface();
            }
            CrystalChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    private Crystal crystal;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public (double A, double B, double C, double Alpha, double Beta, double Gamma) CellConstants
    {
        get => symmetryControl.CellConstants;
        set => symmetryControl.CellConstants = value;
    }

    [DefaultValue(0.0)] // 260607Cl
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public double A { get => symmetryControl.A; set => symmetryControl.A = value; }
    [DefaultValue(0.0)] // 260607Cl
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public double B { get => symmetryControl.B; set => symmetryControl.B = value; }
    [DefaultValue(0.0)] // 260607Cl
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public double C { get => symmetryControl.C; set => symmetryControl.C = value; }
    [DefaultValue(0.0)] // 260607Cl
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public double Alpha { get => symmetryControl.Alpha; set => symmetryControl.Alpha = value; }
    [DefaultValue(0.0)] // 260607Cl
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public double Beta { get => symmetryControl.Beta; set => symmetryControl.Beta = value; }
    [DefaultValue(0.0)] // 260607Cl
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)] public double Gamma { get => symmetryControl.Gamma; set => symmetryControl.Gamma = value; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(0)] // 260607Cl
    public int DefaultTabNumber { get => tabControl.SelectedIndex; set => tabControl.SelectedIndex = value; }

    public event EventHandler CrystalChanged;

    public FormBeamInteraction FormBeamInteraction;
    public FormSymmetryInformation FormSymmetryInformation;
    public FormStrain formStrain;
    //public FormChemicalComposition FormChemicalComposition; // 261024Cl 追加: 右クリック「Details of the chemical composition」で開く // 261026Cl 変更前
    /// <summary>右クリック「Details of the chemical composition」で開くフォーム。261024Cl 追加。
    /// 261026Cl 変更: 初めて使う時に作る (CrystalControl は 4 アプリで多数作られ、このフォームは開かれないことが多いので、コンストラクタで毎回作らない)</summary>
    //public FormChemicalComposition FormChemicalComposition => formChemicalComposition ??= new FormChemicalComposition { CrystalControl = this, Visible = false }; // 261026Cl 変更前
    // 261026Cl 変更: デザイナーのプロパティグリッドがこの getter を読んでフォームを作らないよう隠す。破棄済みなら作り直す (FormSymmetryInformation と同じ)
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public FormChemicalComposition FormChemicalComposition
        => formChemicalComposition is { IsDisposed: false } ? formChemicalComposition
        : formChemicalComposition = new FormChemicalComposition { CrystalControl = this, Visible = false };
    private FormChemicalComposition formChemicalComposition; // 261026Cl 追加

    #endregion

    public CrystalControl()
    {
        InitializeComponent();

        FormBeamInteraction = new FormBeamInteraction { CrystalControl = this, Visible = false };
        FormSymmetryInformation = new FormSymmetryInformation { CrystalControl = this, Visible = false };
        formStrain = new FormStrain { CrystalControl = this, Visible = false };
        //FormChemicalComposition = new FormChemicalComposition { CrystalControl = this, Visible = false }; // 261024Cl 追加 // 261026Cl 変更前 (初めて使う時に作る。上のプロパティ参照)
        // 261026Cl 追加: 化学組成フォームは閉じても隠すだけなので Application.OpenForms に残り、この CrystalControl と結晶を参照し続ける。
        // 一時ダイアログ (FormCrystalSelection など) の CrystalControl が破棄された時に一緒に破棄する (Dispose は FormClosing のキャンセルを通らない)
        Disposed += (_, _) => formChemicalComposition?.Dispose();

        FormBeamInteraction.VisibleChanged += formBeamInteraction_VisibleChanged;
        FormSymmetryInformation.VisibleChanged += formSymmetryInformation_VisibleChanged;

        symmetryControl_LengthUnitChanged(this, EventArgs.Empty); // 260729Cl 追加: 体積・数密度の単位表示を初期化 (Designer/resx の Å 前提とコード側を一致させる)
    }

    private void CrystalForm_Load(object sender, EventArgs e)
    {
        textBoxTitle.Size = new Size(tabPageReference.Width - textBoxTitle.Location.X - 2, tabPageReference.Height - textBoxTitle.Location.Y - 2);
        ControlHelper.EnableDoubleBuffering(this); // 260717Cl: 6 ファイル重複のリフレクション 1 行を ControlHelper へ集約
    }

    public event EventHandler BeamInteraction_VisibleChanged;
    public event EventHandler SymmetryInformation_VisibleChanged;

    #region Crystal クラスを画面下部から生成 / にセット

    /// <summary>画面下部に入力された内容から Crystal を生成する</summary>
    // public void GenerateFromInterface() // 261130Cl 変更前
    /// <summary>261130Cl 追加 (引数): <paramref name="editClonedAtom"/> は、新しい結晶に渡す原子の複製 (と原子表の行番号) を、結晶を作る前に書き換える
    /// (動的圧縮の B の変形など。公開済みの結晶・原子表の原子は書き換えない)。既定 null は従来どおり</summary>
    public void GenerateFromInterface(Action<Atoms, int> editClonedAtom = null)
    {
        if (SkipEvent) return;
        SkipEvent = true;

        var (A, B, C, Alpha, Beta, Gamma) = symmetryControl.CellConstants;
        if (A < 0 || B < 0 || C < 0 || Alpha > Math.PI || Beta > Math.PI || Gamma > Math.PI)
        {
            SkipEvent = false;
            //MessageBox.Show("Input valid cell constants"); // 261105Cl 変更前
            // 261105Cl 変更 (監査 A25): 英語だけの固定文だったので 11 言語に。何が正しくないかも書く
            MessageBox.Show(Crystallography.Localization.Loc(
                en: "Invalid cell constants: the lengths must not be negative and the angles must not exceed 180°.",
                ja: "格子定数が正しくありません。長さは負にできず、角度は 180° 以下です。",
                de: "Ungültige Gitterkonstanten: Längen dürfen nicht negativ sein und Winkel 180° nicht überschreiten.",
                fr: "Paramètres de maille non valides : les longueurs ne peuvent pas être négatives et les angles ne peuvent pas dépasser 180°.",
                es: "Constantes de celda no válidas: las longitudes no pueden ser negativas y los ángulos no pueden superar 180°.",
                pt: "Constantes de célula inválidas: os comprimentos não podem ser negativos e os ângulos não podem exceder 180°.",
                it: "Costanti di cella non valide: le lunghezze non possono essere negative e gli angoli non possono superare 180°.",
                ru: "Недопустимые параметры ячейки: длины не могут быть отрицательными, а углы не могут превышать 180°.",
                zhHans: "晶胞常数无效：长度不能为负，角度不能超过 180°。",
                zhHant: "晶胞常數無效：長度不能為負，角度不能超過 180°。",
                ko: "격자 상수가 올바르지 않습니다. 길이는 음수일 수 없고 각도는 180°를 넘을 수 없습니다."),
                Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try // 261130Cl 追加 (codex2 第 17 回の中): 途中で例外が出ても (editClonedAtom など) SkipEvent を必ず戻す。残ると以後の編集が全部早期 return する
        { // 261130Cl 追加
        // 対称性が変更された可能性があるので原子も改めて設定し直す
        atomControl.ResetSymmetry(SymmetrySeriesNumber);

        var rot = crystal != null ? crystal.RotationMatrix : new Matrix3D();
        var valences = crystal?.ElementValences ?? []; // 261025Cl 追加: 化学組成フォームで手入力した価数は UI に無いので、作り直しても消えないよう旧 crystal から引き継ぐ
        var previous = crystal; // 261105Cl 追加 (監査 A13・A19): UI に無い値 (読み込み時の格子定数・応力) を、作り直す前の結晶から引き継ぐ

        crystal = new Crystal(
            symmetryControl.CellConstants, symmetryControl.CellConstantsErr,
            //SymmetrySeriesNumber, textBoxName.Text, colorControl.Color, rot, atomControl.GetAll(), // 261105Cl 変更前
            // 261105Cl 変更: 原子表の原子 (= 結晶リストの元の結晶の原子のことがある) を複製して渡す。新しい結晶のコンストラクタが原子の
            // 温度因子に新しい格子を設定する (Crystal.SyncDsfCell) ので、共有したままだと Replace 前でも元の結晶の係数が変わる
            // SymmetrySeriesNumber, textBoxName.Text, colorControl.Color, rot, [.. atomControl.GetAll().Select(a => (Atoms)a.Clone())], // 261130Cl 変更前
            SymmetrySeriesNumber, textBoxName.Text, colorControl.Color, rot, [.. atomControl.GetAll().Select((a, k) => { var copy = (Atoms)a.Clone(); editClonedAtom?.Invoke(copy, k); return copy; })], // 261130Cl 変更
            (textBoxMemo.Text, textBoxAuthor.Text, textBoxJournal.Text, textBoxTitle.Text),
            bondControl.GetAll(), boundControl.GetAll(), latticePlaneControl.GetAll(), eosControl.EOScondition);

        //crystal.ElasticStiffness = elasticityControl1.Stiffness.ToArray(); // 261105Cl 変更前
        // 261105Cl 変更: コンプライアンスで入力中に逆行列が無い (独立な定数が欠けている) と Stiffness が null で例外になっていた。そのときは 0 (未設定) にする
        crystal.ElasticStiffness = (elasticityControl1.Stiffness ?? new DenseMatrix(6, 6)).ToArray();
        // 261106Cl 追加 (作者の決定 C8-3): コンプライアンスで入力・表示しているときは、その値も結晶に持たせる (全部 0 なら持たない)。
        // 逆行列が無いと剛性は全部 0 になり、以前は入力した値が失われていた。持たせた値は計算にも使い (PolyCrystal)、次の SetToInterface で欄に戻す
        crystal.ElasticCompliance = elasticityControl1.Mode == Elasticity.Mode.Compliance && elasticityControl1.Compliance is { } compliance && compliance.Enumerate().Any(v => v != 0)
            ? compliance.ToArray() : null;
        crystal.ElementValences = [.. valences]; // 261025Cl 追加 (上の valences を複製して持たせる)

        crystal.AngleResolution = (double)numericUpDownAngleResolution.Value;
        crystal.SubDivision = (int)numericUpDownAngleSubDivision.Value;
        crystal.GrainSize = (double)numericUpDownCrystallineSize.Value;
        if (poleFigureControl.Crystal != null)
            crystal.Crystallites = poleFigureControl.Crystal.Crystallites;

        crystal.Strain = new Matrix3D(
            numericBoxStrain11.Value, numericBoxStrain12.Value, numericBoxStrain13.Value,
            numericBoxStrain12.Value, numericBoxStrain22.Value, numericBoxStrain23.Value,
            numericBoxStrain13.Value, numericBoxStrain23.Value, numericBoxStrain33.Value);
        crystal.HillCoefficient = numericBoxHill.Value;
        // 261105Cl 追加 (監査 A19、作者の決定「弾性定数の修正と一緒に配線する」): 応力の欄を読む (2020 年以前から読まれず、入れても無視されていた)。
        // 欄は SetToInterface が結晶の値にしておくので、欄が隠れている画面 (主画面・PDIndexer など) でも結晶の応力はそのまま引き継がれる。
        // 単位は弾性定数と同じ (GPa)。座標は歪みと同じ試料 (多結晶) の座標で、多結晶回折の計算 (Crystallite.SetDiffractedPixels) が結晶子ごとに回して使う
        crystal.Stress = new Matrix3D(
            numericBoxStress11.Value, numericBoxStress12.Value, numericBoxStress13.Value,
            numericBoxStress12.Value, numericBoxStress22.Value, numericBoxStress23.Value,
            numericBoxStress13.Value, numericBoxStress23.Value, numericBoxStress33.Value);

        if (previous != null)
        {
            // 261105Cl 追加 (監査 A13): 「Revert cell constants」の戻り先を引き継ぐ。以前は格子定数を一度でも編集すると (結晶を作り直すので) 失われ、Revert が何もしなかった
            (crystal.InitialA, crystal.InitialB, crystal.InitialC, crystal.InitialAlpha, crystal.InitialBeta, crystal.InitialGamma) = (previous.InitialA, previous.InitialB, previous.InitialC, previous.InitialAlpha, previous.InitialBeta, previous.InitialGamma);
            (crystal.InitialA_err, crystal.InitialB_err, crystal.InitialC_err, crystal.InitialAlpha_err, crystal.InitialBeta_err, crystal.InitialGamma_err) = (previous.InitialA_err, previous.InitialB_err, previous.InitialC_err, previous.InitialAlpha_err, previous.InitialBeta_err, previous.InitialGamma_err);
            // 261105Cl 追加 (監査 A19): 応力は画面の欄から読んでいない (欄は配線されていない) ので、結晶の値を消さないよう引き継ぐ
            //crystal.Stress = new Matrix3D(previous.Stress ?? new Matrix3D(0, 0, 0, 0, 0, 0, 0, 0, 0)); // 261105Cl 変更前 (上で応力の欄を読むようにしたので不要)
        }

        // SkipEvent = false; // 261130Cl 変更前
        } // 261130Cl 追加
        finally { SkipEvent = false; } // 261130Cl 変更
        SetToInterface(false);
        CrystalChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>現在の Crystal によって画面下部のテキストボックスなどを設定する</summary>
    /// <param name="ChangeCellParameter">CellParameter コントロールも更新する場合 true</param>
    public void SetToInterface(bool ChangeCellParameter = true)
    {
        if (SkipEvent) return;
        SkipEvent = true;
        SuspendLayout();
        try // 261111Cl 追加: 例外時も SkipEvent と SuspendLayout を必ず戻す
        { // 261111Cl 追加

        colorControl.Color = Color.FromArgb(Crystal.Argb);
        textBoxName.Text = Crystal.Name;
        textBoxMemo.Text = Crystal.Note;

        textBoxAuthor.Text = Crystal.PublAuthorName;
        textBoxJournal.Text = Crystal.Journal;
        textBoxFormula.Text = Crystal.ChemicalFormulaSum;
        textBoxTitle.Text = Crystal.PublSectionTitle;

        numericBoxDensity.Value = Crystal.Density;
        numericBoxVolume.Value = Crystal.Volume * volumeScale; // 260729Cl 変更: symmetryControl の Å/nm ラジオに追従する
        //numericBoxVolumeAng.Value = Crystal.Volume * 1000;
        //numericBoxCellVolumeNm.Value = Crystal.Volume;
        numericBoxMolarVolume.Value = Crystal.Volume * UniversalConstants.A / Crystal.ChemicalFormulaZ * 1E-21;
        numericBoxZnumber.Value = Crystal.ChemicalFormulaZ;
        numericBoxMolarMass.Value = numericBoxDensity.Value * numericBoxMolarVolume.Value;
        numericBoxCellMass.Value = numericBoxDensity.Value * Crystal.Volume * Ang3PerNm3; // 260729Cl 変更: 表示単位に依らず Å³ 基準で計算する (旧: numericBoxVolumeAng.Value)
        //numericBoxCellMass.Value = numericBoxDensity.Value * numericBoxVolumeAng.Value;

        // 260606Cl 追加: 平均原子番号(個数/質量加重)・平均原子量・原子数密度・電子数密度。
        // ElementNum は Multiplicity*Occ (占有率込み) なので、これらの量も占有率を反映する。
        double sumN = 0, sumNZ = 0, sumNA = 0, sumNAZ = 0;
        if (Crystal.ElementName != null)
            for (int i = 0; i < Crystal.ElementName.Length; i++)
            {
                int z = AtomStatic.AtomicNumber(Crystal.ElementName[i]);
                double n = Crystal.ElementNum[i], aw = AtomStatic.AtomicWeight(z);
                sumN += n; sumNZ += n * z; sumNA += n * aw; sumNAZ += n * aw * z;
            }
        numericBoxMeanZnumber.Value = sumN > 0 ? sumNZ / sumN : 0;        // 平均原子番号 (個数平均)
        numericBoxMeanZmass.Value = sumNA > 0 ? sumNAZ / sumNA : 0;       // 平均原子番号 (質量平均)
        numericBoxMeanAtomicWeight.Value = sumN > 0 ? sumNA / sumN : 0;   // 平均原子量 (原子あたり, g/mol。Molar Mass=式単位あたり とは別物)
        numericBoxAtomicNumberDensity.Value = Crystal.Volume > 0 ? sumN / (Crystal.Volume * volumeScale) : 0;   // 260729Cl 変更: atoms/Å³ または atoms/nm³
        numericBoxElectronDensity.Value = Crystal.Volume > 0 ? sumNZ / (Crystal.Volume * volumeScale) : 0;     // 260729Cl 変更: electrons/Å³ または electrons/nm³
        //numericBoxAtomicNumberDensity.Value = Crystal.Volume > 0 ? sumN / Crystal.Volume : 0;   // atoms/nm³
        //numericBoxElectronDensity.Value = Crystal.Volume > 0 ? sumNZ / Crystal.Volume : 0;      // electrons/nm³

        SymmetrySeriesNumber = Crystal.SymmetrySeriesNumber; // setter 内でコンボボックスをセットする (20170526)

        if (ChangeCellParameter)
        {
            symmetryControl.CellConstants = (Crystal.A, Crystal.B, Crystal.C, Crystal.Alpha, Crystal.Beta, Crystal.Gamma);
            symmetryControl.CellConstantsErr = (Crystal.A_err, Crystal.B_err, Crystal.C_err, Crystal.Alpha_err, Crystal.Beta_err, Crystal.Gamma_err);
        }

        atomControl.Crystal = crystal;
        bondControl.Crystal = crystal;
        boundControl.Crystal = crystal;
        latticePlaneControl.Crystal = crystal;
        eosControl.Crystal = crystal;

        // 261105Cl 追加 (監査 B1): 弾性定数の欄に結晶系を渡す (以前は渡しておらず、ずっと三斜晶扱いで拘束が働かなかった)。
        // 欄は値を変えずに入力の可否と注記だけを更新し、拘束は利用者が値を編集したときに掛ける (保存済みの値を黙って 0 にしない)
        elasticityControl1.SymmetrySeriesNumber = crystal.SymmetrySeriesNumber;
        //elasticityControl1.Stiffness = DenseMatrix.OfArray(crystal.ElasticStiffness); // 261106Cl 変更前: 毎回剛性の表示に戻していた
        // 261106Cl 変更 (作者の決定 C8-2・C8-3): 剛性/コンプライアンスの表示の選択を保つ (結晶を作り直すたび・結晶を選び直すたびに剛性の表示に戻っていた)。
        //  ・コンプライアンスの表示中: 結晶が持つコンプライアンス (入力した値) か、無ければ剛性の逆行列を出す。剛性が全部 0 なら 0 のコンプライアンス
        //  ・剛性の表示中でも、結晶が逆行列の無いコンプライアンスだけを持つ (剛性が全部 0) ときは、その値を見せるためコンプライアンスの表示にする
        //  ・剛性に逆行列が無く (0 でない) コンプライアンスで表せないときは、従来どおり剛性の表示にする
        var stiffness = DenseMatrix.OfArray(crystal.ElasticStiffness);
        var stiffnessInverse = stiffness.TryInverse();
        if (crystal.ElasticCompliance is { } storedCompliance && (elasticityControl1.Mode == Elasticity.Mode.Compliance || stiffnessInverse == null))
            elasticityControl1.Compliance = DenseMatrix.OfArray(storedCompliance);
        else if (elasticityControl1.Mode == Elasticity.Mode.Compliance && (stiffnessInverse != null || stiffness.Enumerate().All(v => v == 0)))
            elasticityControl1.Compliance = stiffnessInverse ?? new DenseMatrix(6, 6);
        else
            elasticityControl1.Stiffness = stiffness;

        numericUpDownAngleResolution.Value = Math.Min((decimal)crystal.AngleResolution, numericUpDownAngleResolution.Maximum);
        numericUpDownAngleSubDivision.Value = crystal.SubDivision;
        poleFigureControl.Crystal = crystal;

        // 261105Cl 追加 (監査 A19): 歪み・Hill 係数・結晶子サイズの欄も結晶の値にする。以前は更新せず、GenerateFromInterface (Replace・編集のたび) が
        // 前の結晶の値 (粉末シミュレータ) や欄の既定値 (主画面では欄が隠れていて、Hill = 1・歪み 0・サイズ 100 nm) を結晶に書き込んでいた
        var strain = crystal.Strain ?? new Matrix3D(0, 0, 0, 0, 0, 0, 0, 0, 0);
        (numericBoxStrain11.Value, numericBoxStrain12.Value, numericBoxStrain13.Value) = (strain.E11, strain.E12, strain.E13);
        (numericBoxStrain22.Value, numericBoxStrain23.Value, numericBoxStrain33.Value) = (strain.E22, strain.E23, strain.E33);
        numericBoxHill.Value = crystal.HillCoefficient;
        numericUpDownCrystallineSize.Value = Math.Clamp((decimal)crystal.GrainSize, numericUpDownCrystallineSize.Minimum, numericUpDownCrystallineSize.Maximum);
        // 261105Cl 追加 (監査 A19): 応力の欄も結晶の値にする (GenerateFromInterface が欄を読むので、これが無いと欄の値で結晶の応力を上書きする)
        var stress = crystal.Stress ?? new Matrix3D(0, 0, 0, 0, 0, 0, 0, 0, 0);
        (numericBoxStress11.Value, numericBoxStress12.Value, numericBoxStress13.Value) = (stress.E11, stress.E12, stress.E13);
        (numericBoxStress22.Value, numericBoxStress23.Value, numericBoxStress33.Value) = (stress.E22, stress.E23, stress.E33);

        //SkipEvent = false; // 261111Cl 変更前
        //ResumeLayout(); // 261111Cl 変更前
        } // 261111Cl 追加
        finally { SkipEvent = false; ResumeLayout(); } // 261111Cl 変更: finally へ (順序は同じ)
    }

    /// <summary>260731Cl 追加 (GitHub issue #65): 色ボックスの変更をその場で Crystal.Argb に書き戻し、CrystalChanged で各ビューへ通知する。
    /// 従来は GenerateFromInterface() 経由でしか読まれず、結晶を選び直すと SetToInterface() が色ボックスを初期色で上書きして変更が失われていた。</summary>
    private void colorControl_ColorChanged(object sender, EventArgs e)
    {
        if (SkipEvent || crystal == null) return;
        crystal.Argb = colorControl.Color.ToArgb();
        CrystalChanged?.Invoke(this, EventArgs.Empty);
    }
    #endregion

    #region 長さ単位 (Å / nm) の切り替え  260729Cl 追加
    // 旧実装では Å³ 用 (numericBoxVolumeAng) と nm³ 用 (numericBoxCellVolumeNm) の 2 つを並べていたが、
    // symmetryControl の Å/nm ラジオに追従する 1 つ (numericBoxVolume) に統合した。原子数密度・電子数密度も同様。

    /// <summary>1 nm³ = 1000 Å³。Crystal.Volume の単位は nm³ なので、体積表示・数密度・単位胞質量の換算はすべてこれ 1 つで決まる</summary>
    private const double Ang3PerNm3 = 1000.0;

    /// <summary>格子定数の欄の Å/nm ラジオ (symmetryControl.LengthUnit) の get/set。261105Cl 追加:
    /// 配置先のアプリが長さの表示単位をこの切り替えに揃えるため (ReciPro の回折シミュレータのスポットのラベルの d など)。
    /// Designer には書き出さない (symmetryControl 側が既定値 Å を持つ)</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] // 261105Cl 追加
    public LengthUnitEnum LengthUnit { get => symmetryControl.LengthUnit; set => symmetryControl.LengthUnit = value; } // 261105Cl 追加

    /// <summary>格子定数の欄の Å/nm が切り替わったときに発生する。261105Cl 追加 (配置先のアプリが単位付きの表示を描き直すため)</summary>
    public event EventHandler LengthUnitChanged; // 261105Cl 追加

    /// <summary>Crystal.Volume (nm³) を現在の表示単位へ換算する係数 (symmetryControl の Å/nm ラジオに従う)</summary>
    private double volumeScale => symmetryControl.LengthUnit == LengthUnitEnum.Angstrom ? Ang3PerNm3 : 1.0;
    //private bool angstromUnit => symmetryControl.LengthUnit == LengthUnitEnum.Angstrom;         // 260730Cl 削除: 参照 2 箇所のみだったので volumeScale へ畳んだ
    //private string volumeToolTipAng;                                                            // 260730Cl 削除: 表示中チップからの双方向トークン置換に変えてキャッシュ不要に

    /// <summary>symmetryControl の Å/nm ラジオに追従して、体積・数密度の表示単位を切り替える。
    /// 物理量は不変なので、表示値は Ang3PerNm3 倍 / その逆数倍に読み替えるだけでよい。
    /// コンストラクタからも一度呼び、Designer/resx の Å 前提と実行時の表示を必ず一致させる。
    /// 260730Cl: FooterText から「切替前の表示単位」を導出して冪等化 (同じ単位で二度呼ばれても値が千倍に壊れない)。
    /// ツールチップは表示中の文字列の単位トークンを双方向置換する (全 11 言語とも訳文が "Å³" を 1 回だけ含み "nm³" を含まないことを確認済。訳を変えるときは注意)。</summary>
    private void symmetryControl_LengthUnitChanged(object sender, EventArgs e)
    {
        var ang = symmetryControl.LengthUnit == LengthUnitEnum.Angstrom;
        var wasAng = numericBoxVolume.FooterText == "Å³"; // resx 既定も下の設定値も "Å³"/"nm³" の二択なので、これが切替前の単位を表す

        flowLayoutPanelCellProperties.SuspendLayout(); // 幅・フッタ・書式を続けて変えるので、フローの再配置は最後に 1 回だけ
        try
        {
            numericBoxVolume.FooterText = ang ? "Å³" : "nm³";
            numericBoxAtomicNumberDensity.FooterText = numericBoxElectronDensity.FooterText = ang ? "Å⁻³" : "nm⁻³";

            // Å 側は nm 側より 3 桁細かくして有効数字を保つ。体積の nm³ だけは旧 numericBoxCellVolumeNm の有効数字 9 桁を踏襲。
            numericBoxVolume.FormatSpecifier = ang ? "f4" : "g9";
            numericBoxAtomicNumberDensity.FormatSpecifier = ang ? "f7" : "f4";
            numericBoxElectronDensity.FormatSpecifier = ang ? "f6" : "f3";
            // 数値欄幅も単位ごとに変える。体積は旧 2 ボックスの幅をそれぞれ踏襲。数密度の Å⁻³ は
            // "0.0998860" が幅 60 (実測 58px > 内寸 56px) でクリップしたので Å 側だけ広げる。
            numericBoxVolume.ValueBoxWidth = ang ? 64 : 86;
            numericBoxAtomicNumberDensity.ValueBoxWidth = numericBoxElectronDensity.ValueBoxWidth = ang ? 68 : 60;

            var tip = toolTip.GetToolTip(numericBoxVolume); // 未設定時は "" が返るので null ガード不要
            numericBoxVolume.SetHostToolTip(toolTip, ang ? tip.Replace("nm³", "Å³") : tip.Replace("Å³", "nm³"));
            //numericBoxVolume.SetHostToolTip(toolTip, ang ? volumeToolTipAng : volumeToolTipAng?.Replace("Å³", "nm³"));                              // 260730Cl 変更前

            if (wasAng != ang) // 260730Cl 追加: 実際に単位が切り替わったときだけ表示値をリスケール
            {
                // 体積は Å 表示で ×Ang3PerNm3、数密度は体積の逆数なので割る
                var factor = ang ? Ang3PerNm3 : 1 / Ang3PerNm3;
                numericBoxVolume.Value *= factor;
                numericBoxAtomicNumberDensity.Value /= factor;
                numericBoxElectronDensity.Value /= factor;
            }
        }
        finally { flowLayoutPanelCellProperties.ResumeLayout(true); }
        LengthUnitChanged?.Invoke(this, EventArgs.Empty); // 261105Cl 追加: 配置先へ知らせる (コンストラクタからの初期化の呼び出しでは購読者がまだいない)
    }
    #endregion

    //public void ReadCrystal(string filename) // 261105Cl 変更前
    //{
    //    try { Crystal = ConvertCrystalData.ConvertToCrystal(filename); }
    //    catch (Exception ex) { if (AssemblyState.IsDebug) MessageBox.Show(ex.ToString()); }
    //}
    /// <summary>CIF・AMC のファイルから結晶を読む。261105Cl 変更 (監査 #28): 読めなければ今の結晶はそのまま (以前は黙って null を入れ、
    /// その後の回転などで例外になっていた)。showError なら、読めなかったことを画面に出す (マクロからの呼び出しでは出さない)。
    /// 261219Cl 追加: showError なら、読めたときも、元素を決められずに読まなかったサイトと、CIF に構造が複数あって最初の 1 つだけを読んだことを知らせる。
    /// 読めなかったときは、空間群を決められなかったことが原因ならそれも書く</summary>
    /// <returns>261105Cl 追加: 読めたら true</returns>
    public bool ReadCrystal(string filename, bool showError = false) => ReadCrystalFile(filename, showError, c => Crystal = c) != null; // 261231Cl 変更: 本体を ReadCrystalFile へ

    /// <summary>261231Cl 追加 (ReadCrystal の本体から): CIF・AMC のファイルから結晶を読んで返す。読めなければ null。showError なら、読めなかった理由と、読めたときの注意を画面に出す。
    /// 結晶を一覧やデータベースに足すだけのアプリ (PDIndexer・CSManager) からも使う</summary>
    /// <param name="onRead">読めた結晶を、注意を出す前に受け取る (画面を先に更新するため)</param>
    public static Crystal ReadCrystalFile(string filename, bool showError = false, Action<Crystal> onRead = null)
    {
        Crystal c = null;
        var report = new CifReadReport(); // 261219Cl 追加
        // try { c = ConvertCrystalData.ConvertToCrystal(filename); } // 261219Cl 変更前
        try { c = ConvertCrystalData.ConvertToCrystal(filename, report); } // 261219Cl 変更
        catch (Exception ex) { if (AssemblyState.IsDebug) MessageBox.Show(ex.ToString()); }
        var fileName = System.IO.Path.GetFileName(filename); // 261219Cl 追加
        if (c == null)
        {
            if (showError)
                // MessageBox.Show(System.Globalization.CultureInfo.CurrentUICulture.Name == "ja" // 261219Cl 変更前 (4 行。ja と en だけだった)
                //     ? $"{System.IO.Path.GetFileName(filename)} から結晶を読み込めませんでした。今の結晶はそのままです。"
                //     : $"Could not read a crystal from {System.IO.Path.GetFileName(filename)}. The current crystal is unchanged.",
                //     Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning); // 共有の部品なので題はアプリ名
                MessageBox.Show(Crystallography.Localization.Loc( // 261219Cl 変更: 11 言語に。空間群を決められなかったときはその旨も
                    en: $"Could not read a crystal from {fileName}. The current crystal is unchanged.",
                    ja: $"{fileName} から結晶を読み込めませんでした。今の結晶はそのままです。",
                    de: $"Aus {fileName} konnte kein Kristall gelesen werden. Der aktuelle Kristall bleibt unverändert.",
                    fr: $"Impossible de lire un cristal depuis {fileName}. Le cristal actuel est inchangé.",
                    es: $"No se pudo leer un cristal de {fileName}. El cristal actual no cambia.",
                    pt: $"Não foi possível ler um cristal de {fileName}. O cristal atual permanece inalterado.",
                    it: $"Impossibile leggere un cristallo da {fileName}. Il cristallo attuale resta invariato.",
                    ru: $"Не удалось прочитать кристалл из {fileName}. Текущий кристалл не изменён.",
                    zhHans: $"无法从 {fileName} 读取晶体。当前晶体保持不变。",
                    zhHant: $"無法從 {fileName} 讀取晶體。目前的晶體保持不變。",
                    ko: $"{fileName}에서 결정을 읽을 수 없습니다. 현재 결정은 그대로입니다.")
                    + (!report.SpaceGroupNotFound ? "" : "\n\n" + Crystallography.Localization.Loc(
                    en: "The space group could not be determined. Check that the space-group symbol (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) is correct and that the list of symmetry operations agrees with it. Without a symbol, the list must be complete and agree with the space-group number.",
                    ja: "空間群を決められませんでした。空間群の記号 (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) が正しいか、対称操作の並びがその記号と合っているかを確かめてください。記号が無い場合は、対称操作の並びが完全で、空間群の番号と合っている必要があります。",
                    de: "Die Raumgruppe konnte nicht bestimmt werden. Prüfen Sie, ob das Raumgruppensymbol (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) richtig ist und die Liste der Symmetrieoperationen dazu passt. Ohne Symbol muss die Liste vollständig sein und zur Raumgruppennummer passen.",
                    fr: "Le groupe d'espace n'a pas pu être déterminé. Vérifiez que le symbole du groupe d'espace (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) est correct et que la liste des opérations de symétrie concorde avec lui. Sans symbole, la liste doit être complète et concorder avec le numéro du groupe d'espace.",
                    es: "No se pudo determinar el grupo espacial. Compruebe que el símbolo del grupo espacial (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) sea correcto y que la lista de operaciones de simetría concuerde con él. Si no hay símbolo, la lista debe estar completa y concordar con el número del grupo espacial.",
                    pt: "Não foi possível determinar o grupo espacial. Verifique se o símbolo do grupo espacial (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) está correto e se a lista de operações de simetria concorda com ele. Se não houver símbolo, a lista deve estar completa e concordar com o número do grupo espacial.",
                    it: "Non è stato possibile determinare il gruppo spaziale. Controlla che il simbolo del gruppo spaziale (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) sia corretto e che l'elenco delle operazioni di simmetria concordi con esso. Se il simbolo manca, l'elenco deve essere completo e concordare con il numero del gruppo spaziale.",
                    ru: "Не удалось определить пространственную группу. Проверьте, что символ пространственной группы (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) верен и что список операций симметрии с ним согласуется. Если символа нет, список должен быть полным и согласовываться с номером пространственной группы.",
                    zhHans: "无法确定空间群。请检查空间群符号 (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) 是否正确，以及对称操作列表是否与该符号一致。如果没有符号，对称操作列表必须完整并与空间群编号一致。",
                    zhHant: "無法確定空間群。請檢查空間群符號 (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M) 是否正確，以及對稱操作清單是否與該符號一致。如果沒有符號，對稱操作清單必須完整並與空間群編號一致。",
                    ko: "공간군을 결정할 수 없습니다. 공간군 기호 (_space_group_name_H-M_alt / _symmetry_space_group_name_H-M)가 올바른지, 대칭 조작 목록이 그 기호와 일치하는지 확인하십시오. 기호가 없으면 목록이 완전하고 공간군 번호와 일치해야 합니다.")),
                    Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning); // 共有の部品なので題はアプリ名
            // return false; // 261231Cl 変更前
            return null; // 261231Cl
        }
        // Crystal = c; // 261231Cl 変更前
        onRead?.Invoke(c); // 261231Cl

        // 261219Cl 追加: 読めたが知らせることがあれば出す (対話的な読み込みのときだけ)。サイトが欠けたときは警告、構造が複数なだけなら情報
        // if (showError && (report.SkippedSites.Count > 0 || report.StructureBlocks > 1)) // 261231Cl 変更前
        // 261231Cl 変更 (作者の決定): 対称操作を確かめられない・原子の表を読めない・占有率が不明、も知らせる (以前はメモの欄に英語で書くだけだった)
        var (symmetryFound, symmetryTotal) = report.PartlyConfirmedSymmetry;
        var (occupancyUnknown, siteTotal) = report.UnknownOccupancy;
        var warn = report.SkippedSites.Count > 0 || report.AtomTableUnreadable || report.SymmetryMissing || symmetryTotal > 0 || occupancyUnknown > 0;
        if (showError && (warn || report.StructureBlocks > 1))
        {
            var notes = new List<string>();
            if (report.SkippedSites.Count > 0)
            {
                var n = report.SkippedSites.Count;
                var labels = string.Join(", ", report.SkippedSites.Take(10)) + (n > 10 ? ", …" : "");
                notes.Add(Crystallography.Localization.Loc(
                    en: $"Atom sites not read ({n}): {labels}\nTheir element could not be identified from _atom_site_type_symbol or the label, so the crystal lacks these atoms.",
                    ja: $"読まなかった原子のサイト ({n} 個): {labels}\n元素を _atom_site_type_symbol やラベルから決められなかったため、結晶にはこれらの原子が入っていません。",
                    de: $"Nicht gelesene Atomlagen ({n}): {labels}\nIhr Element ließ sich weder aus _atom_site_type_symbol noch aus der Bezeichnung bestimmen; diese Atome fehlen daher im Kristall.",
                    fr: $"Sites atomiques non lus ({n}) : {labels}\nLeur élément n'a pu être déterminé ni à partir de _atom_site_type_symbol ni à partir de l'étiquette ; ces atomes manquent donc dans le cristal.",
                    es: $"Sitios atómicos no leídos ({n}): {labels}\nSu elemento no pudo identificarse a partir de _atom_site_type_symbol ni de la etiqueta, por lo que estos átomos faltan en el cristal.",
                    pt: $"Sítios atômicos não lidos ({n}): {labels}\nO elemento não pôde ser identificado a partir de _atom_site_type_symbol nem do rótulo; por isso esses átomos estão ausentes no cristal.",
                    it: $"Siti atomici non letti ({n}): {labels}\nIl loro elemento non è stato identificato né da _atom_site_type_symbol né dall'etichetta, quindi questi atomi mancano nel cristallo.",
                    ru: $"Непрочитанные атомные позиции ({n}): {labels}\nЭлемент не удалось определить ни по _atom_site_type_symbol, ни по метке, поэтому этих атомов в кристалле нет.",
                    zhHans: $"未读取的原子位置 ({n} 个)：{labels}\n无法从 _atom_site_type_symbol 或标签确定其元素，因此晶体中缺少这些原子。",
                    zhHant: $"未讀取的原子位置 ({n} 個)：{labels}\n無法從 _atom_site_type_symbol 或標籤確定其元素，因此晶體中缺少這些原子。",
                    ko: $"읽지 않은 원자 자리 ({n}개): {labels}\n_atom_site_type_symbol이나 라벨에서 원소를 결정할 수 없어 결정에 이 원자들이 들어 있지 않습니다."));
            }
            if (report.StructureBlocks > 1)
            {
                var (n, block) = (report.StructureBlocks, report.BlockName);
                notes.Add(Crystallography.Localization.Loc(
                    en: $"{fileName} contains {n} crystal structures (data blocks). Only the first one, '{block}', was read. To read another one, save its data block as a separate CIF file.",
                    ja: $"{fileName} には {n} 個の結晶構造 (データブロック) があります。最初の '{block}' だけを読みました。ほかの構造を読むには、そのデータブロックを別の CIF ファイルに保存してください。",
                    de: $"{fileName} enthält {n} Kristallstrukturen (Datenblöcke). Nur die erste, '{block}', wurde gelesen. Um eine andere zu lesen, speichern Sie ihren Datenblock als eigene CIF-Datei.",
                    fr: $"{fileName} contient {n} structures cristallines (blocs de données). Seule la première, « {block} », a été lue. Pour en lire une autre, enregistrez son bloc de données dans un fichier CIF séparé.",
                    es: $"{fileName} contiene {n} estructuras cristalinas (bloques de datos). Solo se leyó la primera, '{block}'. Para leer otra, guarde su bloque de datos como un archivo CIF aparte.",
                    pt: $"{fileName} contém {n} estruturas cristalinas (blocos de dados). Apenas a primeira, '{block}', foi lida. Para ler outra, salve o bloco de dados dela como um arquivo CIF separado.",
                    it: $"{fileName} contiene {n} strutture cristalline (blocchi di dati). È stata letta solo la prima, '{block}'. Per leggerne un'altra, salva il suo blocco di dati come file CIF separato.",
                    ru: $"Кристаллических структур (блоков данных) в {fileName}: {n}. Прочитана только первая, «{block}». Чтобы прочитать другую, сохраните её блок данных в отдельный файл CIF.",
                    zhHans: $"{fileName} 包含 {n} 个晶体结构 (数据块)。只读取了第一个 '{block}'。要读取其他结构，请将其数据块另存为单独的 CIF 文件。",
                    zhHant: $"{fileName} 包含 {n} 個晶體結構 (資料區塊)。只讀取了第一個 '{block}'。要讀取其他結構，請將其資料區塊另存為單獨的 CIF 檔案。",
                    ko: $"{fileName}에는 결정 구조 (데이터 블록)가 {n}개 있습니다. 첫 번째 '{block}'만 읽었습니다. 다른 구조를 읽으려면 해당 데이터 블록을 별도의 CIF 파일로 저장하십시오."));
            }
            // 261231Cl 追加 (4 つ)
            if (report.AtomTableUnreadable)
                notes.Add(Crystallography.Localization.Loc(
                    en: "No atoms were read: the table of atoms is empty, or the number of its values does not fit the number of columns.",
                    ja: "原子を読み込めませんでした。原子の表が空か、値の数が列の数と合っていません。",
                    de: "Es wurden keine Atome gelesen: Die Atomtabelle ist leer, oder die Anzahl der Werte passt nicht zur Anzahl der Spalten.",
                    fr: "Aucun atome n'a été lu : le tableau des atomes est vide, ou le nombre de valeurs ne correspond pas au nombre de colonnes.",
                    es: "No se leyó ningún átomo: la tabla de átomos está vacía o el número de valores no concuerda con el número de columnas.",
                    pt: "Nenhum átomo foi lido: a tabela de átomos está vazia ou o número de valores não corresponde ao número de colunas.",
                    it: "Nessun atomo è stato letto: la tabella degli atomi è vuota oppure il numero dei valori non corrisponde al numero delle colonne.",
                    ru: "Атомы не прочитаны: таблица атомов пуста, или число значений не соответствует числу столбцов.",
                    zhHans: "未读取任何原子：原子表为空，或数值的个数与列数不符。",
                    zhHant: "未讀取任何原子：原子表為空，或數值的個數與欄數不符。",
                    ko: "원자를 읽지 못했습니다. 원자 표가 비어 있거나 값의 개수가 열의 개수와 맞지 않습니다."));
            if (report.SymmetryMissing)
                notes.Add(Crystallography.Localization.Loc(
                    en: "The file has no readable space-group symbol or symmetry operations. Only the listed atoms were placed.",
                    ja: "空間群の記号も対称操作も読み取れませんでした。CIF に書かれている原子だけを配置しています。",
                    de: "Die Datei enthält weder ein lesbares Raumgruppensymbol noch lesbare Symmetrieoperationen. Nur die aufgeführten Atome wurden platziert.",
                    fr: "Le fichier ne contient ni symbole de groupe d'espace ni opérations de symétrie lisibles. Seuls les atomes répertoriés ont été placés.",
                    es: "El archivo no contiene un símbolo de grupo espacial ni operaciones de simetría legibles. Solo se colocaron los átomos indicados.",
                    pt: "O arquivo não contém símbolo de grupo espacial nem operações de simetria legíveis. Apenas os átomos listados foram posicionados.",
                    it: "Il file non contiene né un simbolo del gruppo spaziale né operazioni di simmetria leggibili. Sono stati collocati solo gli atomi elencati.",
                    ru: "В файле нет читаемого символа пространственной группы или операций симметрии. Размещены только перечисленные атомы.",
                    zhHans: "文件中没有可读取的空间群符号或对称操作。只放置了文件中列出的原子。",
                    zhHant: "檔案中沒有可讀取的空間群符號或對稱操作。只放置了檔案中列出的原子。",
                    ko: "파일에서 공간군 기호와 대칭 조작을 읽을 수 없습니다. 기재된 원자만 배치했습니다."));
            if (symmetryTotal > 0)
                notes.Add(Crystallography.Localization.Loc(
                    en: $"Only {symmetryFound} of the {symmetryTotal} symmetry operations of the space group were found in the file; the rest were taken from the space-group symbol. Please check the number of atoms.",
                    ja: $"空間群の対称操作 {symmetryTotal} 個のうち、CIF で確認できたのは {symmetryFound} 個です。残りは空間群の記号から補いました。原子の数を確かめてください。",
                    de: $"In der Datei gefundene Symmetrieoperationen der Raumgruppe: {symmetryFound} von {symmetryTotal}. Der Rest wurde aus dem Raumgruppensymbol ergänzt. Bitte prüfen Sie die Anzahl der Atome.",
                    fr: $"Opérations de symétrie du groupe d'espace trouvées dans le fichier : {symmetryFound} sur {symmetryTotal}. Le reste a été déduit du symbole du groupe d'espace. Vérifiez le nombre d'atomes.",
                    es: $"Operaciones de simetría del grupo espacial halladas en el archivo: {symmetryFound} de {symmetryTotal}. El resto se tomó del símbolo del grupo espacial. Compruebe el número de átomos.",
                    pt: $"Operações de simetria do grupo espacial encontradas no arquivo: {symmetryFound} de {symmetryTotal}. O restante foi obtido do símbolo do grupo espacial. Verifique o número de átomos.",
                    it: $"Operazioni di simmetria del gruppo spaziale trovate nel file: {symmetryFound} su {symmetryTotal}. Il resto è stato ricavato dal simbolo del gruppo spaziale. Controlla il numero di atomi.",
                    ru: $"Операций симметрии пространственной группы найдено в файле: {symmetryFound} из {symmetryTotal}. Остальное взято из символа пространственной группы. Проверьте число атомов.",
                    zhHans: $"该空间群的 {symmetryTotal} 个对称操作中，文件里只找到 {symmetryFound} 个；其余根据空间群符号补全。请检查原子数。",
                    zhHant: $"該空間群的 {symmetryTotal} 個對稱操作中，檔案裡只找到 {symmetryFound} 個；其餘依空間群符號補全。請檢查原子數。",
                    ko: $"공간군의 대칭 조작 {symmetryTotal}개 중 파일에서 확인된 것은 {symmetryFound}개입니다. 나머지는 공간군 기호에서 보충했습니다. 원자 수를 확인하십시오."));
            if (occupancyUnknown > 0)
                notes.Add(Crystallography.Localization.Loc(
                    en: $"The occupancy is unknown ('?') for {occupancyUnknown} of the {siteTotal} atom sites; 1 was used.",
                    ja: $"原子サイト {siteTotal} 個のうち {occupancyUnknown} 個は、占有率が不明 ('?') なので 1 としました。",
                    de: $"Für {occupancyUnknown} der {siteTotal} Atomlagen ist die Besetzung unbekannt ('?'); es wurde 1 verwendet.",
                    fr: $"Sites atomiques dont l'occupation est inconnue ('?') : {occupancyUnknown} sur {siteTotal}. La valeur 1 a été utilisée.",
                    es: $"Sitios atómicos con ocupación desconocida ('?'): {occupancyUnknown} de {siteTotal}. Se usó el valor 1.",
                    pt: $"Sítios atômicos com ocupação desconhecida ('?'): {occupancyUnknown} de {siteTotal}. Foi usado o valor 1.",
                    it: $"Siti atomici con occupazione sconosciuta ('?'): {occupancyUnknown} su {siteTotal}. È stato usato il valore 1.",
                    ru: $"Атомных позиций с неизвестной заселённостью («?»): {occupancyUnknown} из {siteTotal}. Принято значение 1.",
                    zhHans: $"{siteTotal} 个原子位置中有 {occupancyUnknown} 个的占有率未知 ('?')，按 1 处理。",
                    zhHant: $"{siteTotal} 個原子位置中有 {occupancyUnknown} 個的佔有率未知 ('?')，以 1 處理。",
                    ko: $"원자 자리 {siteTotal}개 중 {occupancyUnknown}개는 점유율을 알 수 없어 ('?') 1로 처리했습니다."));
            MessageBox.Show(string.Join("\n\n", notes), Application.ProductName, MessageBoxButtons.OK,
                // report.SkippedSites.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information); // 261231Cl 変更前
                warn ? MessageBoxIcon.Warning : MessageBoxIcon.Information); // 261231Cl 変更
        }
        // return true; // 261231Cl 変更前
        return c; // 261231Cl
    }

    #region ドラッグドロップ
    public void FormCrystal_DragDrop(object sender, DragEventArgs e)
    {
        //var fileName = (string[])e.Data.GetData(DataFormats.FileDrop, false); // 261111Cl 変更前: 取れないと null で次行が NullReferenceException
        //if (fileName.Length == 1)
        if (e.Data.TryGetData<string[]>(DataFormats.FileDrop, autoConvert: false, out var fileName) && fileName.Length == 1) // 261111Cl 変更: 型付きの TryGetData (取れなければ何もしない)
            //ReadCrystal(fileName[0]); // 261105Cl 変更前
            ReadCrystal(fileName[0], showError: true); // 261105Cl 変更
    }

    private void FormCrystal_DragEnter(object sender, DragEventArgs e) =>
        //e.Effect = e.Data.GetData(DataFormats.FileDrop) != null ? DragDropEffects.Copy : DragDropEffects.None; // 261111Cl 変更前
        e.Effect = e.Data.TryGetData<string[]>(DataFormats.FileDrop, out _) ? DragDropEffects.Copy : DragDropEffects.None; // 261111Cl 変更: 型付きの TryGetData
    #endregion

    //260801Cl 削除: Ctrl+Shift+R (crystal.Reserved のトグル) を廃止 (作者判断)。
    //KeyPreview で KeyDown を上げるのは Form だけなので、UserControl 自身の KeyDown に配線されたこのハンドラは
    //構造的に一度も発火していなかった (CrystalControl は子コントロールを多数持つコンテナで、フォーカスは常に子側にある)。
    //ReciPro のマニュアル (0-main-window / 21-shortcuts) には全 11 言語で「アプリ全体で有効」と記載されていたので、文書側も要修正。
    //旧:
    //private void CrystalControl_KeyDown(object sender, KeyEventArgs e)
    //{
    //    if (e.Control && e.Shift && e.KeyCode == Keys.R)
    //        crystal.Reserved = !crystal.Reserved;
    //}

    /// <summary>外部から呼び出される EOS 計算</summary>
    public void CalculateEOS() => eosControl.CalculatePressure();

    #region Polycrystalline 関連

    private void buttonGenerateRandomOrientations_Click(object sender, EventArgs e)
    {
        if (Crystal.Crystallites == null)
            Crystal.SetCrystallites();
        poleFigureControl.Crystal = Crystal;
    }

    public void DrawPoleFigure() => poleFigureControl.Draw(true);

    private void numericUpDownAngleResolution_ValueChanged(object sender, EventArgs e)
    {
        if (SkipEvent) return;
        GenerateFromInterface();
    }
    #endregion

    #region poleFigure の右クリックメニュー

    // BinaryFormatter が使えなくなったので read/save は無効化 (2022/11/10)
    //260801Cl: 中身は 2022/11/10 の BinaryFormatter 廃止で空になったまま。メニューは表示・クリックできるのに無反応だったので、
    //Designer 側で Visible = false にして眠らせた (作者判断)。別形式で実装し直すときに Visible を戻すこと。
    //(261026Cl 追記: VS の再シリアライズで、この Visible = false は CrystalControl.resx の loadToolStripMenuItem.Visible / saveToolStripMenuItem.Visible へ移った)
    private void loadToolStripMenuItem_Click(object sender, EventArgs e) { }
    private void saveToolStripMenuItem_Click(object sender, EventArgs e) { }

    private void asCTFFilecomatibleToCHANNEL5FileToolStripMenuItem_Click(object sender, EventArgs e)
    {
        if (crystal.Crystallites == null) return;

        var dlg = new SaveFileDialog { Filter = "*.ctf|*.ctf" };
        if (dlg.ShowDialog() != DialogResult.OK) return;

        using var sw = new StreamWriter(dlg.FileName); // 260717Cl: 例外時にライタがリークする旧様式を using var へ (隣の txt 出力と同スタイル)
        crystal.Crystallites.WriteChannelTextFile(sw, crystal); // 261231Cl 変更: 書き出しの本体を Crystallite へ移し、格子定数・対称・方位・小数点を直した
        #region 261231Cl 変更前: 格子定数 0・ラウエ群 mmm・Forsterite の ID を固定で書き、方位に TiltMatrix を掛けていなかった (画面の極点図と 5° ずれる)。0° が 360° になり、小数点は地域の設定に依存
        //const int maxCrystallites = 499900;
        //sw.WriteLine("Channel Text File");
        //sw.WriteLine("Prj\t OutPut from Recipro");
        //sw.WriteLine("Author\t[Unknown]");
        //sw.WriteLine("JobMode\tInteractive");
        //sw.WriteLine($"NoMeas\t{maxCrystallites}");
        //sw.WriteLine("AcqE1\t0");
        //sw.WriteLine("AcqE2\t0");
        //sw.WriteLine("AcqE3\t0");
        //sw.WriteLine("Euler angles refer to Sample Coordinate system (CS0)!\tMag\t0\tCoverage\t0\tDevice\t0\tKV\t0\tTiltAngle\t0\tTiltAxis\t0");
        //sw.WriteLine("Phases\t1");
        //sw.WriteLine($"0.000;0.000;0.000\t90;90;90\t{Crystal.Name}\t3\t0\t3803863129_5.0.6.3\t1060505527\t[{crystal.Name}]");
        //sw.WriteLine("Phase\tX\tY\tBands\tError\tEuler1\tEuler2\tEuler3\tMAD\tBC\tBS");

        //double sum = 0;
        //for (int i = 0; i < Crystal.Crystallites.TotalCrystalline; i++)
        //    sum += crystal.Crystallites.Density[i] * crystal.Crystallites.SolidAngle[i];

        //double tempSum = 0;
        //int seed = 0;
        //for (int i = 0; i < maxCrystallites; i++)
        //{
        //    double partialSum = (i + 0.5) / maxCrystallites * sum;
        //    while (tempSum + Crystal.Crystallites.Density[seed] * Crystal.Crystallites.SolidAngle[seed] < partialSum && seed < Crystal.Crystallites.Density.Length)
        //    {
        //        tempSum += Crystal.Crystallites.Density[seed] * Crystal.Crystallites.SolidAngle[seed];
        //        seed++;
        //    }

        //    var (Phi, Theta, Psi) = Euler.FromMatrix(Crystal.Crystallites.Rotations[seed]);
        //    string str = "";
        //    foreach (double angle in (double[])[Phi, Theta, Psi])
        //    {
        //        double d = (angle > 0 ? angle : angle + 2 * Math.PI) / Math.PI * 180;
        //        str += d switch
        //        {
        //            >= 100 => $"{d:000.00}\t",
        //            >= 10 => $"{d:00.000}\t",
        //            _ => $"{d:0.0000}\t"
        //        };
        //    }
        //    sw.WriteLine($"1\t0\t0\t0\t0\t{str}0\t0\t0");
        //}
        #endregion
        //sw.Close(); // 260717Cl: using var 化に伴い不要
    }

    private void asTXTFileAllEulerAngleAndDensityToolStripMenuItem_Click(object sender, EventArgs e)
    {
        if (crystal.Crystallites == null) return;

        var dlg = new SaveFileDialog { Filter = "*.txt|*.txt" };
        if (dlg.ShowDialog() != DialogResult.OK) return;

        using var sw = new StreamWriter(dlg.FileName);
        sw.WriteLine($"Sample Name:\t{Crystal.Name}");
        sw.WriteLine($"Cell constants:\t{Crystal.A}\t{Crystal.B}\t{Crystal.C}\t{crystal.Alpha / Math.PI * 180}\t{crystal.Beta / Math.PI * 180}\t{crystal.Gamma / Math.PI * 180}");
        sw.WriteLine($"Space group:\t{Crystal.Symmetry.SpaceGroupHMfullStr}");
        sw.WriteLine();
        sw.WriteLine("Euler angles refer to Sample Coordinate system");
        sw.WriteLine("No.\tEuler1\tEuler2\tEuler3\tDensity");

        double sum = 0;
        var density = new double[Crystal.Crystallites.TotalCrystalline];
        var index = new int[Crystal.Crystallites.TotalCrystalline];
        for (int i = 0; i < Crystal.Crystallites.TotalCrystalline; i++)
        {
            density[i] = crystal.Crystallites.Density[i] * crystal.Crystallites.SolidAngle[i];
            index[i] = i;
            sum += density[i];
        }
        if (sender == asTXTFileallEulerAngleAndDensitySortedToolStripMenuItem)
        {
            Array.Sort(density, index);
            density = [.. density.Reverse()];
            index = [.. index.Reverse()];
        }

        for (int i = 0; i < Crystal.Crystallites.TotalCrystalline; i++)
        {
            //var (Phi, Theta, Psi) = Euler.FromMatrix(Crystal.Crystallites.Rotations[index[i]]); // 261231Cl 変更前: 画面の極点図と 5° ずれていた
            var (Phi, Theta, Psi) = Euler.FromMatrix(Crystal.Crystallites.GetOrientation(index[i])); // 261231Cl 変更
            string str = $"{i}\t";
            foreach (double angle in (double[])[Phi, Theta, Psi])
            {
                double d = (angle > 0 ? angle : angle + 2 * Math.PI) / Math.PI * 180;
                str += d.ToString("000.0000") + "\t";
            }
            str += (density[i] / sum * crystal.Crystallites.TotalCrystalline).ToString();
            sw.WriteLine(str);
        }
    }
    #endregion

    #region 子コントロールの変化イベント
    private void atomControl_AtomsChanged(object sender, EventArgs e) => GenerateFromInterface();

    private void symmetryControl_ItemChanged(object sender, EventArgs e)
    {
        GenerateFromInterface();

        // 同じ空間群番号の候補が複数あって P1 / P-1 でない時のみボタン有効化
        var array = SymmetryStatic.NumArray;
        var sn = symmetryControl.SymmetrySeriesNumber;
        buttonChangeAxesOriginSetting.Enabled = convertToAnotherSpacegroupToolStripMenuItem.Enabled = array[sn][1] > 2 && array.Count(e => e[1] == array[sn][1]) > 1;
    }

    // 261230Cl 変更前 (4 行): Designer からも配線されておらず、使われていない
    //private void bondControl_ItemsChanged(object sender, EventArgs e)
    //{
    //    // bondControl の ItemChanged は StructureViewer などに直接登録されているのでここでは何もしない
    //}

    private void elasticityControl1_ValueChanged(object sender, EventArgs e)
    {
        if (SkipEvent) return;
        if (elasticityControl1.Mode == Elasticity.Mode.Compliance)
            formStrain.Compliance = elasticityControl1.Compliance;
        else
            formStrain.Stiffness = elasticityControl1.Stiffness;
        formStrain.ElasticityMode = elasticityControl1.Mode;
    }
    #endregion

    #region SymmetryInformation / BeamInteraction の表示
    private void buttonSymmetryInfo_Click(object sender, EventArgs e) => FormSymmetryInformation.Visible = !FormSymmetryInformation.Visible;
    private void formSymmetryInformation_VisibleChanged(object sender, EventArgs e) => SymmetryInformation_VisibleChanged?.Invoke(sender, e);

    private void buttonBeamInteraction_Click(object sender, EventArgs e) => FormBeamInteraction.Visible = !FormBeamInteraction.Visible;
    private void formBeamInteraction_VisibleChanged(object sender, EventArgs e) => BeamInteraction_VisibleChanged?.Invoke(sender, e);
    #endregion

    #region リサイズ中は描画停止
    private bool registResizeEvent = false;
    private void CrystalControl_Resize_1(object sender, EventArgs e)
    {
        // 261230Cl 変更前 (5 行)
        //if (DesignMode || registResizeEvent) return;
        //var parent = Parent;
        //while (parent is not Form && parent != null)
        //    parent = parent.Parent;
        //if (parent is not Form form) return;
        if (DesignMode || registResizeEvent || FindForm() is not { } form) return; // 261230Cl 変更: 親の走査は Control.FindForm() (CrystalDatabaseControl・SearchCrystalControl と同じ)
        form.ResizeBegin += (s, ea) => SuspendLayout();
        form.ResizeEnd += (s, ea) => ResumeLayout();
        registResizeEvent = true;
    }
    #endregion

    #region 右クリックメニュー
    private void importCrystalFromCIFAMCToolStripMenuItem_Click(object sender, EventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = " *.cif; *.amc | *.cif;*.amc" };
        if (dlg.ShowDialog() == DialogResult.OK)
            //ReadCrystal(dlg.FileName); // 261105Cl 変更前
            ReadCrystal(dlg.FileName, showError: true); // 261105Cl 変更
    }

    public void exportThisCrystalAsCIFToolStripMenuItem_Click(object sender, EventArgs e)
    {
        if (Crystal == null) return;
        var dlg = new SaveFileDialog { Filter = " *.cif| *.cif", FileName = $"{Crystal.Name}.cif" };
        if (dlg.ShowDialog() == DialogResult.OK)
            Crystal.ExportCIF(dlg.FileName);
    }

    // 260717Cl: ボタン側 (buttonBeamInteraction_Click / buttonSymmetryInfo_Click) と同一トグルの二重定義だったため削除し、
    // Designer の配線をボタン側ハンドラへ付け替え。
    //private void beamInteractionToolStripMenuItem_Click(object sender, EventArgs e) => FormBeamInteraction.Visible = !FormBeamInteraction.Visible;
    //private void symmetryInformationToolStripMenuItem_Click(object sender, EventArgs e) => FormSymmetryInformation.Visible = !FormSymmetryInformation.Visible;

    private void sendThisCrystalToOtherSoftwareToolStripMenuItem_Click(object sender, EventArgs e)
    {
        GenerateFromInterface();
        if (crystal != null)
            // 260723Cl 変更: 生の Crystal2 オブジェクトを SetDataObject すると .NET 9+ の BinaryFormatter 廃止で
            // クロスプロセス転送がサイレント失敗する。受信側 (ReciPro/PDIndexer の WndProc) は
            // 「先頭1バイト=Crystal2.ID + Brotli圧縮MemoryPack」の byte[] を期待しているため、
            // CSManager の送信側 (FormMain.cs) と同じ形式へ統一。
            //Clipboard.SetDataObject(Crystal2.FromCrystal(crystal), true, 3, 10);
        //Clipboard.SetDataObject(MemoryPackEx.Serialize(Crystal2.ID, Crystal2.FromCrystal(crystal)), true, 3, 10); // 261105Cl 変更前
        {
            // 261105Cl 変更 (監査 #23): 送った内容を覚えておき、受け側 (ReciPro の WndProc) が自分の送信を受け取って編集中の結晶を
            // 送信用の Crystal2 (表示・EOS などを持たない) から作り直したものに置き換えないようにする。クリップボードの形式は変えない
            var bytes = MemoryPackEx.Serialize(Crystal2.ID, Crystal2.FromCrystal(crystal));
            LastSentToClipboard = bytes;
            Clipboard.SetDataObject(bytes, true, 3, 10);
        }
    }

    /// <summary>261105Cl 追加 (監査 #23): このプロセスが「他のソフトへ送る」で最後にクリップボードに置いた内容</summary>
    public static byte[] LastSentToClipboard { get; private set; }

    private void resetToolStripMenuItem_Click(object sender, EventArgs e)
    {
        // 261130Cl 追加 (codex2 第 15 回の低): 全部の原子がすでにリセット後と同じ (B 型・等方・0) なら何もしない (下の再設定は原子表の作り直し・各画面の EBSD マスターの破棄まで起こす)
        //  (codex2 第 16 回: 異方性の 6 成分と誤差も 0 のときだけ。等方を選んでいても画面はそれらの値を持つ)
        if (crystal.Atoms.All(a => a.Dsf is { OriginalType: DiffuseScatteringFactor.Type.B, UseIso: true, Iso: 0, Iso_err: 0,
            Aniso11: 0, Aniso22: 0, Aniso33: 0, Aniso12: 0, Aniso23: 0, Aniso31: 0,
            Aniso11_err: 0, Aniso22_err: 0, Aniso33_err: 0, Aniso12_err: 0, Aniso23_err: 0, Aniso31_err: 0 }))
            return;
        for (int i = 0; i < crystal.Atoms.Length; i++)
            // crystal.Atoms[i].Dsf = new DiffuseScatteringFactor(DiffuseScatteringFactor.Type.B, true, 0, 0, null, null, Crystal.CellValue); // 261130Cl 変更前 (codex2 第 16 回の高: コンストラクタが aniso[0] を読むので null で例外になっていた)
            crystal.Atoms[i].Dsf = new DiffuseScatteringFactor(DiffuseScatteringFactor.Type.B, true, 0, 0, new double[6], new double[6], Crystal.CellValue); // 261130Cl 変更: 6 成分の 0
        // 261129Cl 追加 (コード 8、codex2 第 13 回の B): 同じ結晶の B を直接書き換えたので、この結晶を使う解のキャッシュを捨て、表と各画面へ反映する
        // (261130Cl 訂正: 以前は下の null の配列で必ず例外になり、動いていなかった。Revert cell constants と同じく Crystal を設定し直す)
        crystal.NotifyStructureChanged();
        Crystal = crystal;
    }

    private void revertCellConstantsToolStripMenuItem_Click(object sender, EventArgs e)
    {
        crystal.RevertInitialCellConstants();
        Crystal = crystal;
    }

    private void strainControlToolStripMenuItem_Click(object sender, EventArgs e)
    {
        formStrain.crystal ??= Crystal;
        formStrain.Visible = !formStrain.Visible;
    }

    /// <summary>化学組成の詳細フォームを開く。ShowDialog ではなく Visible=true で開き、閉じるとフォーム側で非表示に戻る。
    /// 既に開いている場合は前面に出し、最小化されていれば元に戻す。261024Cl 追加 (Designer が生成した空ハンドラを、この region へ移して実装)</summary>
    private void detailsOfTheChemicalCompositionToolStripMenuItem_Click(object sender, EventArgs e)
    {
        FormChemicalComposition.Visible = true;
        // 最小化中 (または最小化のまま閉じて隠れた後) は Activate だけでは戻らない。表示した「後」に Normal へ戻すこと
        if (FormChemicalComposition.WindowState == FormWindowState.Minimized)
            FormChemicalComposition.WindowState = FormWindowState.Normal;
        FormChemicalComposition.Activate();
    }

    private void convertToP1ToolStripMenuItem_Click(object sender, EventArgs e) => toSuperStructure(1, 1, 1);

    private void convertToSuperstructureToolStripMenuItem_Click(object sender, EventArgs e)
    {
        var dlg = new FormSuperStructure();
        if (dlg.ShowDialog() == DialogResult.OK)
            toSuperStructure(dlg.A, dlg.B, dlg.C);
    }

    private void convertToAnotherSpacegroupToolStripMenuItem_Click(object sender, EventArgs e) => ChangeAxesOriginSetting();
    private void buttonChangeAxesOriginSetting_Click(object sender, EventArgs e) => ChangeAxesOriginSetting();
    #endregion

    #region 空間群を変換する関数群

    private void toSuperStructure(int _u, int _v, int _w)
    {
        GenerateFromInterface();
        // 261130Cl 追加 (コード 8、codex2 第 15 回の中): 上で公開した結晶は書き換えず、複製を作業用にする (下の SetToInterface・GenerateFromInterface で新しい結晶に作り直す)。
        //  以前は公開した結晶の空間群・格子・原子をその場で書き換え、その結晶の対称・逆格子・体積は古いままだった
        crystal = (Crystal)crystal.Clone();
        crystal.SymmetrySeriesNumber = 1;

        // 261105Cl 追加: 温度因子の異方性テンソルを、各等価位置を作った対称操作と超構造の倍率で変換する (β' = M β Mᵀ、M = diag(1/u, 1/v, 1/w)·R)。
        // 以前は代表原子の Dsf をそのまま (同じオブジェクトを共有して) 全等価位置に配っていたため、P1 展開・超構造で異方性の DW が誤っていた
        var oldCell = crystal.CellValue;
        var newCell = (crystal.A * _u, crystal.B * _v, crystal.C * _w, crystal.Alpha, crystal.Beta, crystal.Gamma);
        var temp_atoms = new List<Atoms>();
        foreach (var atoms in Crystal.Atoms)
        {
            int n = 0;
            foreach (var atom in atoms.Atom)
            {
                // 対称操作の線形部 R (列 = R e_i)。位置は R x + t で作られている (構造因子の計算と同じ規約。tools/AdpCheck transform で確認)
                var m = new double[3, 3];
                (double X, double Y, double Z)[] cols = [atom.Operation.ApplyMatrix(1, 0, 0), atom.Operation.ApplyMatrix(0, 1, 0), atom.Operation.ApplyMatrix(0, 0, 1)];
                for (int j = 0; j < 3; j++)
                    (m[0, j], m[1, j], m[2, j]) = (cols[j].X / _u, cols[j].Y / _v, cols[j].Z / _w);

                for (double u = 0; u < _u; u++)
                    for (double v = 0; v < _v; v++)
                        for (double w = 0; w < _w; w++)
                        {
                            temp_atoms.Add(new Atoms(
                                $"{atoms.Label.TrimEnd()}_{n}",
                                atoms.AtomicNumber, atoms.SubNumberXray, atoms.SubNumberElectron, atoms.Isotope,
                                1,
                                new Vector3DBase((atom.X + u) / _u, (atom.Y + v) / _v, (atom.Z + w) / _w),
                                new Vector3DBase(atoms.X_err / _u, atoms.Y_err / _v, atoms.Z_err / _w),
                                //atoms.Occ, atoms.Occ_err, atoms.Dsf, atoms.Material, // 261105Cl 変更前
                                atoms.Occ, atoms.Occ_err, atoms.Dsf?.Transform(m, oldCell, newCell), atoms.Material, // 261105Cl 変更: 変換した温度因子 (原子ごとに別のオブジェクト)
                                atoms.Radius, atoms.GLEnabled, atoms.ShowLabel));
                            n++;
                        }
            }
        }
        crystal.A *= _u;
        crystal.B *= _v;
        crystal.C *= _w;
        crystal.Atoms = [.. temp_atoms];
        // crystal.NotifyStructureChanged(); // 261130Cl 変更前 (公開済みの結晶を書き換えていたので通知した。上で複製を作業用にしたので不要)

        SetToInterface(true);
        GenerateFromInterface();
    }

    public void ChangeAxesOriginSetting()
    {
        var seriesNum = symmetryControl.SymmetrySeriesNumber;
        var spNum = SymmetryStatic.NumArray[seriesNum][1];

        // 自分自身を除く、同じ空間群番号のものを候補に挙げる
        var list = new List<(int SeriesNum, string Notation)>();
        foreach (var n in SymmetryStatic.NumArray)
            if (spNum == n[1] && seriesNum != n[0])
                list.Add((n[0], SymmetryStatic.StrArray[n[0]][3]));

        var dlg = new FormAnotherSpaceGroup { Candidates = [.. list] };
        if (dlg.ShowDialog() == DialogResult.OK)
            toAnotherSpaceGroup(dlg.SeriesNum);
    }

    /// <summary>別の空間群に変換 (格子定数のエラーと、単斜晶・三方晶の原子位置のエラーの変換は未対応。温度因子の異方性テンソルは変換する) (261230Cl 訂正)</summary>
    public void toAnotherSpaceGroup(int destNum)
    {
        var srcNum = symmetryControl.SymmetrySeriesNumber;
        var crystalSystem = SymmetryStatic.NumArray[srcNum][5];
        var sgNum = SymmetryStatic.NumArray[srcNum][1];
        var srcExtra = SymmetryStatic.StrArray[srcNum][0];
        var dstExtra = SymmetryStatic.StrArray[destNum][0];

        if (crystalSystem == 2) // monoclinic: 軸変換のみ
        {
            if (srcExtra.Length == 1) srcExtra += "1";
            if (dstExtra.Length == 1) dstExtra += "1";

            var cry = Deep.Copy(Crystal);
            cry.SymmetrySeriesNumber = destNum;
            cry.SetAxis();
            foreach (var a in cry.Atoms)
            {
                (a.X, a.Y, a.Z) = exchangeAtomPositionMonoclinic(a.X, a.Y, a.Z, srcExtra, false);
                (a.X, a.Y, a.Z) = exchangeAtomPositionMonoclinic(a.X, a.Y, a.Z, dstExtra, true);
            }
            var (A, B, C) = convertAxisMonoclinic(cry.A_Axis, cry.B_Axis, cry.C_Axis, srcExtra, false);
            (A, B, C) = convertAxisMonoclinic(A, B, C, dstExtra, true);
            cry.A = A.Length; cry.B = B.Length; cry.C = C.Length;
            cry.Alpha = Vector3D.AngleBetVectors(B, C);
            cry.Beta = Vector3D.AngleBetVectors(C, A);
            cry.Gamma = Vector3D.AngleBetVectors(A, B);
            // 261105Cl 追加: 温度因子の異方性テンソルも、原子座標と同じ軸の取り替えで変換する
            transformDsf(cry, linearPartOf(p =>
            {
                var q = exchangeAtomPositionMonoclinic(p.X, p.Y, p.Z, srcExtra, false);
                return exchangeAtomPositionMonoclinic(q.X, q.Y, q.Z, dstExtra, true);
            }), Crystal.CellValue);
            crystal = cry;
        }

        if (crystalSystem == 3) // Orthorhombic: 軸変換 + Origin Choice 変換
        {
            var src = convOrtho(srcExtra);
            var dst = convOrtho(dstExtra);

            var cry = Deep.Copy(Crystal);
            cry.SymmetrySeriesNumber = destNum;
            foreach (var a in cry.Atoms)
            {
                (a.X, a.Y, a.Z) = exchangeOrtho(a.X, a.Y, a.Z, src.Setting);
                (a.X_err, a.Y_err, a.Z_err) = exchangeOrtho(a.X_err, a.Y_err, a.Z_err, src.Setting);
                if (src.Origin != dst.Origin)
                    (a.X, a.Y, a.Z) = shift(a.X, a.Y, a.Z, sgNum, src.Origin == 1);
                (a.X, a.Y, a.Z) = exchangeOrtho(a.X, a.Y, a.Z, dst.Setting, true);
                (a.X_err, a.Y_err, a.Z_err) = exchangeOrtho(a.X_err, a.Y_err, a.Z_err, dst.Setting, true);
                (a.X_err, a.Y_err, a.Z_err) = (Math.Abs(a.X_err), Math.Abs(a.Y_err), Math.Abs(a.Z_err)); // 261231Cl 追加: 負号を含む設定 (ba-c など) でも、誤差は正のまま
            }
            (cry.A, cry.B, cry.C) = exchangeOrtho(cry.A, cry.B, cry.C, src.Setting, false, true);
            (cry.A, cry.B, cry.C) = exchangeOrtho(cry.A, cry.B, cry.C, dst.Setting, true, true);
            // 261105Cl 追加: 温度因子の異方性テンソルも、原子座標と同じ軸の入れ替えで変換する (原点の移動は並進なので影響しない)
            transformDsf(cry, linearPartOf(p =>
            {
                var q = exchangeOrtho(p.X, p.Y, p.Z, src.Setting);
                return exchangeOrtho(q.X, q.Y, q.Z, dst.Setting, true);
            }), Crystal.CellValue);
            crystal = cry;
        }

        if (crystalSystem is 4 or 7) // Tetragonal / Cubic: Origin Choice 変換のみ
        {
            var src = convOrtho(srcExtra);
            var cry = Deep.Copy(Crystal);
            cry.SymmetrySeriesNumber = destNum;
            foreach (var a in cry.Atoms)
                (a.X, a.Y, a.Z) = shift(a.X, a.Y, a.Z, sgNum, src.Origin == 1);
            crystal = cry;
        }

        if (crystalSystem == 5) // trigonal: Rhombo / Hexa の変換
        {
            var cry = Deep.Copy(Crystal);
            cry.SymmetrySeriesNumber = destNum;
            cry.SetAxis();

            Vector3DBase srcA = cry.A_Axis, srcB = cry.B_Axis, srcC = cry.C_Axis, dstA, dstB, dstC;
            // 261105Cl 変更: 座標の変換を関数にして、温度因子のテンソルの変換 (線形部) にも使う
            Func<(double X, double Y, double Z), (double X, double Y, double Z)> f;
            if (srcExtra == "H")
            {
                //foreach (var a in cry.Atoms) // 261105Cl 変更前 (3 行)
                //    (a.X, a.Y, a.Z) = (a.X + a.Z, -a.X + a.Y + a.Z, a.Y + a.Z);
                //(dstA, dstB, dstC) = ((2 * srcA + srcB + srcC) / 3, (-srcA + srcB + srcC) / 3, (-srcA - srcB + srcC) / 3);
                // 261105Cl 変更: 六方軸 → 菱面体軸 (obverse) の式の誤りを直す。逆変換 a_H = a_R − b_R, b_H = b_R − c_R, c_H = a_R + b_R + c_R から
                // z_R = −y_H + z_H、c_R = (−a_H − 2b_H + c_H)/3 (以前は z_R = y_H + z_H、c_R = (−a_H − b_H + c_H)/3 で、y≠0 の原子と c・α・β が誤っていた)。
                // 下の R → H の式 (逆向き) とこれで互いに逆になる
                f = p => (p.X + p.Z, -p.X + p.Y + p.Z, -p.Y + p.Z);
                (dstA, dstB, dstC) = ((2 * srcA + srcB + srcC) / 3, (-srcA + srcB + srcC) / 3, (-srcA - 2 * srcB + srcC) / 3);
            }
            else
            {
                //foreach (var a in cry.Atoms) // 261105Cl 変更前 (2 行)
                //    (a.X, a.Y, a.Z) = ((2 * a.X - a.Y - a.Z) / 3, (a.X + a.Y - 2 * a.Z) / 3, (a.X + a.Y + a.Z) / 3);
                f = p => ((2 * p.X - p.Y - p.Z) / 3, (p.X + p.Y - 2 * p.Z) / 3, (p.X + p.Y + p.Z) / 3);
                (dstA, dstB, dstC) = (srcA - srcB, srcB - srcC, srcA + srcB + srcC);
            }
            foreach (var a in cry.Atoms) // 261105Cl 追加
                (a.X, a.Y, a.Z) = f((a.X, a.Y, a.Z));
            cry.A = dstA.Length; cry.B = dstB.Length; cry.C = dstC.Length;
            cry.Alpha = Vector3DBase.AngleBetVectors(dstB, dstC);
            cry.Beta = Vector3DBase.AngleBetVectors(dstC, dstA);
            cry.Gamma = Vector3DBase.AngleBetVectors(dstA, dstB);
            transformDsf(cry, linearPartOf(f), Crystal.CellValue); // 261105Cl 追加: 温度因子の異方性テンソルも同じ軸の取り替えで変換する
            crystal = cry;
        }

        SetToInterface(true);
        GenerateFromInterface();
    }

    /// <summary>261105Cl 追加: 分率座標の変換 f (アフィン) の線形部 M を返す (列 j = f(e_j) − f(0))。原点の移動 (並進) は打ち消される</summary>
    private static double[,] linearPartOf(Func<(double X, double Y, double Z), (double X, double Y, double Z)> f)
    {
        var o = f((0, 0, 0));
        (double X, double Y, double Z)[] cols = [f((1, 0, 0)), f((0, 1, 0)), f((0, 0, 1))];
        var m = new double[3, 3];
        for (int j = 0; j < 3; j++)
            (m[0, j], m[1, j], m[2, j]) = (cols[j].X - o.X, cols[j].Y - o.Y, cols[j].Z - o.Z);
        return m;
    }

    /// <summary>261105Cl 追加: 軸の取り替えに合わせて、全原子の温度因子の異方性テンソルを変換する (β' = M β Mᵀ)。
    /// cry の格子は変換後の値に設定済みであること。oldCell は変換前の格子 (Deep.Copy 後の Dsf は格子を持たないので明示する)</summary>
    private static void transformDsf(Crystal cry, double[,] m, (double A, double B, double C, double Alpha, double Beta, double Gamma) oldCell)
    {
        foreach (var a in cry.Atoms)
            if (a.Dsf != null)
                a.Dsf = a.Dsf.Transform(m, oldCell, cry.CellValue);
    }

    private const double one4th = 1.0 / 4.0, one8th = 1.0 / 8.0, three8th = 3.0 / 8.0;

    private static (double X, double Y, double Z) shift(double x, double y, double z, int sgNum, bool to2nd)
        => sgNum switch
        {
            48 or 86 or 126 or 201 or 222 or 224 => to2nd ? (x + one4th, y + one4th, z + one4th) : (x - one4th, y - one4th, z - one4th),
            50 or 59 or 125 => to2nd ? (x + one4th, y + one4th, z) : (x - one4th, y - one4th, z),
            68 => to2nd ? (x, y + one4th, z + one4th) : (x, y - one4th, z - one4th),
            70 => to2nd ? (x + one8th, y + one8th, z + one8th) : (x - one8th, y - one8th, z - one8th),
            85 => to2nd ? (x + one4th, y - one4th, z) : (x - one4th, y + one4th, z),
            88 => to2nd ? (x, y + one4th, z + one8th) : (x, y - one4th, z - one8th),
            129 or 130 => to2nd ? (x - one4th, y + one4th, z) : (x + one4th, y - one4th, z),
            133 or 137 or 138 => to2nd ? (x - one4th, y + one4th, z - one4th) : (x + one4th, y - one4th, z + one4th),
            134 => to2nd ? (x + one4th, y - one4th, z + one4th) : (x - one4th, y + one4th, z - one4th),
            141 => to2nd ? (x, y - one4th, z + one8th) : (x, y + one4th, z - one8th),
            142 => to2nd ? (x, y + one4th, z + three8th) : (x, y - one4th, z - three8th),
            203 or 227 or 228 => to2nd ? (x + one8th, y + one8th, z + one8th) : (x - one8th, y - one8th, z - one8th),
            _ => (x, y, z)
        };

    private static (double X, double Y, double Z) exchangeAtomPositionMonoclinic(double x, double y, double z, string setting, bool forward = true)
        => setting switch
        {
            "b2" => forward ? (-z, y, x - z) : (z - x, y, -x),
            "b3" => forward ? (z - x, y, -x) : (-z, y, x - z),
            "-b1" => forward ? (-z, y, x) : (z, y, -x),
            "-b2" => forward ? (x + z, y, z) : (x - z, y, z),
            "-b3" => forward ? (-x, y, -z - x) : (-x, y, x - z),

            "c1" => forward ? (z, x, y) : (y, z, x),
            "c2" => forward ? (x - z, -z, y) : (x - y, z, -y),
            "c3" => forward ? (-x, z - x, y) : (-x, z, y - x),
            "-c1" => forward ? (x, -z, y) : (x, z, -y),
            "-c2" => forward ? (z, x + z, y) : (y - x, z, x),
            "-c3" => forward ? (-z - x, -x, y) : (-y, z, y - x),

            "a1" => forward ? (y, z, x) : (z, x, y),
            "a2" => forward ? (y, x - z, -z) : (y - z, x, -z),
            "a3" => forward ? (y, -x, z - x) : (-y, x, z - y),
            "-a1" => forward ? (y, x, -z) : (y, x, -z),
            "-a2" => forward ? (y, z, x + z) : (z - y, x, y),
            "-a3" => forward ? (y, -z - x, -x) : (-z, x, z - y),
            _ => (x, y, z),
        };

    private static (Vector3DBase A, Vector3DBase B, Vector3DBase C) convertAxisMonoclinic(Vector3DBase a, Vector3DBase b, Vector3DBase c, string setting, bool forward = true)
        => setting switch
        {
            "b2" => forward ? (-c - a, b, a) : (c, b, -c - a),
            "b3" => forward ? (c, b, -c - a) : (-c - a, b, a),
            "-b1" => forward ? (-c, b, a) : (c, b, -a),
            "-b2" => forward ? (a, b, c - a) : (a, b, c + a),
            "-b3" => forward ? (c - a, b, -c) : (-c - a, b, -c),

            "c1" => forward ? (c, a, b) : (b, c, a),
            "c2" => forward ? (a, -c - a, b) : (a, c, -a - b),
            "c3" => forward ? (-c - a, c, b) : (-a - b, c, b),
            "-c1" => forward ? (a, -c, b) : (a, c, -b),
            "-c2" => forward ? (c - a, a, b) : (b, c, a + b),
            "-c3" => forward ? (-c, c - a, b) : (-a - b, c, -a),

            "a1" => forward ? (b, c, a) : (c, a, b),
            "a2" => forward ? (b, a, -c - a) : (b, a, -b - c),
            "a3" => forward ? (b, -c - a, c) : (-b - c, a, c),
            "-a1" => forward ? (b, a, -c) : (b, a, -c),
            "-a2" => forward ? (b, c - a, a) : (c, a, b + c),
            "-a3" => forward ? (b, -c, c - a) : (-b - c, a, -b),
            _ => (a, b, c),
        };

    private static (double X, double Y, double Z) exchangeOrtho(double x, double y, double z, int[] setting, bool inverse = false, bool abs = false)
    {
        double[] src = [x, y, z], dst = new double[3];
        for (int i = 0; i < 3; i++)
        {
            if (!inverse)
                dst[Math.Abs(setting[i]) - 1] = setting[i] > 0 ? src[i] : -src[i];
            else
                dst[i] = setting[i] > 0 ? src[Math.Abs(setting[i]) - 1] : -src[Math.Abs(setting[i]) - 1];
        }
        return abs ? (Math.Abs(dst[0]), Math.Abs(dst[1]), Math.Abs(dst[2])) : (dst[0], dst[1], dst[2]);
    }

    /// <summary>extra 文字列を解析 (例: "2ba-c" → (2, {2, 1, -3}))</summary>
    private static (int Origin, int[] Setting) convOrtho(string s)
    {
        if (s.Length == 0) return (1, [1, 2, 3]);
        int origin = 1;
        if (s[0] is '1' or '2') // OriginChoice 変換があるのは 48, 50, 59, 68, 70 など
        {
            origin = s[0] == '1' ? 1 : 2;
            s = s[1..];
        }
        if (s.Length == 0) return (origin, [1, 2, 3]);

        var setting = new int[3];
        for (int i = 0; i < 3; i++)
        {
            setting[i] = s[0] != '-' ? 1 : -1;
            if (s[0] == '-') s = s[1..];
            setting[i] *= s[0] switch { 'a' => 1, 'b' => 2, _ => 3 };
            s = s[1..];
        }
        return (origin, setting);
    }
    #endregion

    //private void buttonStressSet_Click(object sender, EventArgs e) => GenerateFromInterface(); // 261105Cl 変更前
    /// <summary>261105Cl 変更: 歪み・応力・Hill 係数を結晶に入れたあと、応力が歪みに効かない場合 (弾性定数が未設定で剛性行列の逆行列が無い・Hill 係数が 0) に知らせる。
    /// 計算は止めない (弾性定数が無いとき応力からの歪みは 0。<see cref="Elasticity.GetStrainTriclinic"/>)。
    /// 261106Cl 変更 (作者の決定 C6: Hill 係数の既定を 0.5 に): 使われる歪みは h × (応力から計算した歪み) + (1 − h) × (入力した歪み)。
    /// 入力した応力・歪みの一方が使われない (h = 0 の応力、h = 1 の歪み) か、一方だけを入れて h 倍・(1 − h) 倍に縮む (0 &lt; h &lt; 1。既定の 0.5 で半分) ときにも知らせる。
    /// 両方を入れて 0 &lt; h &lt; 1 なら意図した Hill の混合なので知らせない</summary>
    private void buttonStressSet_Click(object sender, EventArgs e)
    {
        GenerateFromInterface();
        //if (crystal?.Stress == null || crystal.Stress.IsZero()) return; // 261106Cl 変更前
        //if (DenseMatrix.OfArray(crystal.ElasticStiffness).TryInverse() == null)
        // 261106Cl 変更: 歪みだけを入れた場合も見る。弾性定数はコンプライアンスで入れた値 (Crystal.ElasticCompliance) があれば設定済みとみなす
        if (crystal == null) return;
        bool hasStress = crystal.Stress != null && !crystal.Stress.IsZero(), hasStrain = crystal.Strain != null && !crystal.Strain.IsZero();
        double h = crystal.HillCoefficient;
        string hText = h.ToString("0.###"), restText = (1 - h).ToString("0.###"); // 261106Cl 追加: メッセージに出す h と 1 − h
        if (hasStress && h != 0 && crystal.ElasticCompliance == null && DenseMatrix.OfArray(crystal.ElasticStiffness).TryInverse() == null)
            MessageBox.Show(Crystallography.Localization.Loc(
                en: "The elastic constants are not set (the stiffness matrix cannot be inverted), so the stress is not converted to strain: the strain from the stress is 0 until they are entered.",
                ja: "弾性定数が未設定 (剛性行列の逆行列がない) のため、応力を歪みに換算できません。弾性定数を入れるまで、応力による歪みは 0 です。",
                de: "Die elastischen Konstanten sind nicht gesetzt (die Steifigkeitsmatrix ist nicht invertierbar), daher wird die Spannung nicht in Dehnung umgerechnet: Die Dehnung aus der Spannung ist 0, bis sie eingegeben werden.",
                fr: "Les constantes élastiques ne sont pas définies (la matrice de rigidité n'est pas inversible) ; la contrainte n'est donc pas convertie en déformation : la déformation due à la contrainte reste 0 jusqu'à leur saisie.",
                es: "Las constantes elásticas no están definidas (la matriz de rigidez no es invertible), por lo que la tensión no se convierte en deformación: la deformación debida a la tensión es 0 hasta que se introduzcan.",
                pt: "As constantes elásticas não estão definidas (a matriz de rigidez não é invertível), por isso a tensão não é convertida em deformação: a deformação devida à tensão é 0 até que sejam introduzidas.",
                it: "Le costanti elastiche non sono impostate (la matrice di rigidezza non è invertibile), quindi lo sforzo non viene convertito in deformazione: la deformazione dovuta allo sforzo è 0 finché non vengono inserite.",
                ru: "Упругие константы не заданы (матрица жёсткости необратима), поэтому напряжение не пересчитывается в деформацию: деформация от напряжения равна 0, пока они не введены.",
                zhHans: "弹性常数未设置 (刚度矩阵不可逆)，因此无法将应力换算为应变：在输入弹性常数之前，由应力产生的应变为 0。",
                zhHant: "彈性常數未設定 (勁度矩陣不可逆)，因此無法將應力換算為應變：在輸入彈性常數之前，由應力產生的應變為 0。",
                ko: "탄성 상수가 설정되지 않아 (강성 행렬의 역행렬이 없음) 응력을 변형으로 환산할 수 없습니다. 탄성 상수를 입력할 때까지 응력에 의한 변형은 0입니다."),
                Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        //else if (crystal.HillCoefficient == 0) // 261106Cl 変更前
        else if (hasStress && h == 0) // 261106Cl 変更
            MessageBox.Show(Crystallography.Localization.Loc(
                en: "The Hill coefficient is 0, so the stress is not used (only the imposed strain is). Set it to 1 to use the strain from the stress.",
                ja: "Hill 係数が 0 のため、応力は使われません (入力した歪みだけが使われます)。応力からの歪みを使うには 1 にしてください。",
                de: "Der Hill-Koeffizient ist 0, daher wird die Spannung nicht verwendet (nur die vorgegebene Dehnung). Setzen Sie ihn auf 1, um die Dehnung aus der Spannung zu verwenden.",
                fr: "Le coefficient de Hill vaut 0 ; la contrainte n'est donc pas utilisée (seule la déformation imposée l'est). Mettez-le à 1 pour utiliser la déformation issue de la contrainte.",
                es: "El coeficiente de Hill es 0, por lo que la tensión no se usa (solo la deformación impuesta). Póngalo en 1 para usar la deformación obtenida de la tensión.",
                pt: "O coeficiente de Hill é 0, por isso a tensão não é usada (apenas a deformação imposta). Defina-o como 1 para usar a deformação obtida da tensão.",
                it: "Il coefficiente di Hill è 0, quindi lo sforzo non viene usato (solo la deformazione imposta). Impostalo a 1 per usare la deformazione ricavata dallo sforzo.",
                ru: "Коэффициент Хилла равен 0, поэтому напряжение не используется (только заданная деформация). Установите 1, чтобы использовать деформацию от напряжения.",
                zhHans: "Hill 系数为 0，因此不使用应力 (只使用输入的应变)。要使用由应力得到的应变，请设为 1。",
                zhHant: "Hill 係數為 0，因此不使用應力 (只使用輸入的應變)。要使用由應力得到的應變，請設為 1。",
                ko: "Hill 계수가 0이므로 응력은 사용되지 않습니다 (입력한 변형만 사용됩니다). 응력으로부터의 변형을 사용하려면 1로 설정하십시오."),
                Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        // 261106Cl 追加: h = 1 では入力した歪みが使われない
        else if (hasStrain && h == 1)
            MessageBox.Show(Crystallography.Localization.Loc(
                en: "The Hill coefficient is 1, so the entered strain is not used (only the strain from the stress is). Set it to 0 to use the entered strain.",
                ja: "Hill 係数が 1 のため、入力した歪みは使われません (応力から計算した歪みだけが使われます)。入力した歪みを使うには 0 にしてください。",
                de: "Der Hill-Koeffizient ist 1, daher wird die vorgegebene Dehnung nicht verwendet (nur die Dehnung aus der Spannung). Setzen Sie ihn auf 0, um die vorgegebene Dehnung zu verwenden.",
                fr: "Le coefficient de Hill vaut 1 ; la déformation imposée n'est donc pas utilisée (seule la déformation issue de la contrainte l'est). Mettez-le à 0 pour utiliser la déformation imposée.",
                es: "El coeficiente de Hill es 1, por lo que la deformación impuesta no se usa (solo la deformación obtenida de la tensión). Póngalo en 0 para usar la deformación impuesta.",
                pt: "O coeficiente de Hill é 1, por isso a deformação imposta não é usada (apenas a deformação obtida da tensão). Defina-o como 0 para usar a deformação imposta.",
                it: "Il coefficiente di Hill è 1, quindi la deformazione imposta non viene usata (solo la deformazione ricavata dallo sforzo). Impostalo a 0 per usare la deformazione imposta.",
                ru: "Коэффициент Хилла равен 1, поэтому заданная деформация не используется (только деформация от напряжения). Установите 0, чтобы использовать заданную деформацию.",
                zhHans: "Hill 系数为 1，因此不使用输入的应变 (只使用由应力得到的应变)。要使用输入的应变，请设为 0。",
                zhHant: "Hill 係數為 1，因此不使用輸入的應變 (只使用由應力得到的應變)。要使用輸入的應變，請設為 0。",
                ko: "Hill 계수가 1이므로 입력한 변형은 사용되지 않습니다 (응력으로부터의 변형만 사용됩니다). 입력한 변형을 사용하려면 0으로 설정하십시오."),
                Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        // 261106Cl 追加: 応力だけを入れたとき、応力からの歪みは h 倍になる (既定の 0.5 で半分。入力した歪み 0 と混ぜるため)
        else if (hasStress && !hasStrain && h != 1)
            MessageBox.Show(Crystallography.Localization.Loc(
                en: $"Only the stress is entered, so the strain used is {hText} × the strain from the stress (Hill coefficient {hText}; the entered strain is 0). To use the stress alone (Reuss model), set the Hill coefficient to 1. For the Hill average, also enter the strain of the Voigt model.",
                ja: $"応力だけが入力されているため、使われる歪みは応力から計算した歪みの {hText} 倍です (Hill 係数 {hText}、入力した歪みは 0)。応力だけを使う (Reuss モデル) には Hill 係数を 1 に、Hill 平均にするには Voigt モデルの歪みも入力してください。",
                de: $"Es ist nur die Spannung eingegeben, daher ist die verwendete Dehnung {hText} × die Dehnung aus der Spannung (Hill-Koeffizient {hText}; die vorgegebene Dehnung ist 0). Um nur die Spannung zu verwenden (Reuss-Modell), setzen Sie den Hill-Koeffizienten auf 1. Für das Hill-Mittel geben Sie auch die Dehnung des Voigt-Modells ein.",
                fr: $"Seule la contrainte est saisie ; la déformation utilisée vaut donc {hText} × la déformation issue de la contrainte (coefficient de Hill {hText} ; la déformation imposée est 0). Pour utiliser la contrainte seule (modèle de Reuss), mettez le coefficient de Hill à 1. Pour la moyenne de Hill, saisissez aussi la déformation du modèle de Voigt.",
                es: $"Solo se ha introducido la tensión, por lo que la deformación usada es {hText} × la deformación obtenida de la tensión (coeficiente de Hill {hText}; la deformación impuesta es 0). Para usar solo la tensión (modelo de Reuss), ponga el coeficiente de Hill en 1. Para el promedio de Hill, introduzca también la deformación del modelo de Voigt.",
                pt: $"Apenas a tensão foi introduzida, por isso a deformação usada é {hText} × a deformação obtida da tensão (coeficiente de Hill {hText}; a deformação imposta é 0). Para usar apenas a tensão (modelo de Reuss), defina o coeficiente de Hill como 1. Para a média de Hill, introduza também a deformação do modelo de Voigt.",
                it: $"È inserito solo lo sforzo, quindi la deformazione usata è {hText} × la deformazione ricavata dallo sforzo (coefficiente di Hill {hText}; la deformazione imposta è 0). Per usare solo lo sforzo (modello di Reuss), imposta il coefficiente di Hill a 1. Per la media di Hill, inserisci anche la deformazione del modello di Voigt.",
                ru: $"Задано только напряжение, поэтому используемая деформация равна {hText} × деформация от напряжения (коэффициент Хилла {hText}; заданная деформация равна 0). Чтобы использовать только напряжение (модель Ройсса), установите коэффициент Хилла 1. Для среднего по Хиллу задайте также деформацию модели Фойгта.",
                zhHans: $"只输入了应力，因此使用的应变是由应力得到的应变的 {hText} 倍 (Hill 系数 {hText}，输入的应变为 0)。若只使用应力 (Reuss 模型)，请将 Hill 系数设为 1；若要 Hill 平均，请同时输入 Voigt 模型的应变。",
                zhHant: $"只輸入了應力，因此使用的應變是由應力得到的應變的 {hText} 倍 (Hill 係數 {hText}，輸入的應變為 0)。若只使用應力 (Reuss 模型)，請將 Hill 係數設為 1；若要 Hill 平均，請同時輸入 Voigt 模型的應變。",
                ko: $"응력만 입력되어 있으므로 사용되는 변형은 응력으로부터의 변형의 {hText}배입니다 (Hill 계수 {hText}, 입력한 변형은 0). 응력만 사용하려면 (Reuss 모델) Hill 계수를 1로, Hill 평균을 사용하려면 Voigt 모델의 변형도 입력하십시오."),
                Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        // 261106Cl 追加: 歪みだけを入れたとき、入力した歪みは (1 − h) 倍になる (既定の 0.5 で半分。応力からの歪み 0 と混ぜるため)
        else if (hasStrain && !hasStress && h != 0)
            MessageBox.Show(Crystallography.Localization.Loc(
                en: $"Only the strain is entered, so the strain used is {restText} × the entered strain (1 − Hill coefficient {hText}; the stress is 0). To use the entered strain alone (Voigt model), set the Hill coefficient to 0. For the Hill average, also enter the stress of the Reuss model.",
                ja: $"歪みだけが入力されているため、使われる歪みは入力した歪みの {restText} 倍です (1 − Hill 係数 {hText}、応力は 0)。入力した歪みだけを使う (Voigt モデル) には Hill 係数を 0 に、Hill 平均にするには Reuss モデルの応力も入力してください。",
                de: $"Es ist nur die Dehnung eingegeben, daher ist die verwendete Dehnung {restText} × die vorgegebene Dehnung (1 − Hill-Koeffizient {hText}; die Spannung ist 0). Um nur die vorgegebene Dehnung zu verwenden (Voigt-Modell), setzen Sie den Hill-Koeffizienten auf 0. Für das Hill-Mittel geben Sie auch die Spannung des Reuss-Modells ein.",
                fr: $"Seule la déformation est saisie ; la déformation utilisée vaut donc {restText} × la déformation imposée (1 − coefficient de Hill {hText} ; la contrainte est 0). Pour utiliser la déformation imposée seule (modèle de Voigt), mettez le coefficient de Hill à 0. Pour la moyenne de Hill, saisissez aussi la contrainte du modèle de Reuss.",
                es: $"Solo se ha introducido la deformación, por lo que la deformación usada es {restText} × la deformación impuesta (1 − coeficiente de Hill {hText}; la tensión es 0). Para usar solo la deformación impuesta (modelo de Voigt), ponga el coeficiente de Hill en 0. Para el promedio de Hill, introduzca también la tensión del modelo de Reuss.",
                pt: $"Apenas a deformação foi introduzida, por isso a deformação usada é {restText} × a deformação imposta (1 − coeficiente de Hill {hText}; a tensão é 0). Para usar apenas a deformação imposta (modelo de Voigt), defina o coeficiente de Hill como 0. Para a média de Hill, introduza também a tensão do modelo de Reuss.",
                it: $"È inserita solo la deformazione, quindi la deformazione usata è {restText} × la deformazione imposta (1 − coefficiente di Hill {hText}; lo sforzo è 0). Per usare solo la deformazione imposta (modello di Voigt), imposta il coefficiente di Hill a 0. Per la media di Hill, inserisci anche lo sforzo del modello di Reuss.",
                ru: $"Задана только деформация, поэтому используемая деформация равна {restText} × заданная деформация (1 − коэффициент Хилла {hText}; напряжение равно 0). Чтобы использовать только заданную деформацию (модель Фойгта), установите коэффициент Хилла 0. Для среднего по Хиллу задайте также напряжение модели Ройсса.",
                zhHans: $"只输入了应变，因此使用的应变是输入应变的 {restText} 倍 (1 − Hill 系数 {hText}，应力为 0)。若只使用输入的应变 (Voigt 模型)，请将 Hill 系数设为 0；若要 Hill 平均，请同时输入 Reuss 模型的应力。",
                zhHant: $"只輸入了應變，因此使用的應變是輸入應變的 {restText} 倍 (1 − Hill 係數 {hText}，應力為 0)。若只使用輸入的應變 (Voigt 模型)，請將 Hill 係數設為 0；若要 Hill 平均，請同時輸入 Reuss 模型的應力。",
                ko: $"변형만 입력되어 있으므로 사용되는 변형은 입력한 변형의 {restText}배입니다 (1 − Hill 계수 {hText}, 응력은 0). 입력한 변형만 사용하려면 (Voigt 모델) Hill 계수를 0으로, Hill 평균을 사용하려면 Reuss 모델의 응력도 입력하십시오."),
                Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>Miller-Bravais 指数を有効化</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool MillerBravais
    {
        set
        {
            var enabled = value && crystal != null && crystal.MillerBravaisCapable; // 260517Cl 共通式の一度きり評価、crystal null 防御
            FormSymmetryInformation.MillerBravais = FormBeamInteraction.MillerBravais = enabled;
            latticePlaneControl.MillerBravaisIndex = boundControl.MillerBravaisIndex = enabled;
        }
    }
}
