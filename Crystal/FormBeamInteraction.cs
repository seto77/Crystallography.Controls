using MathNet.Numerics;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace Crystallography.Controls;

public partial class FormBeamInteraction : FormBase
{
    #region フィールド・プロパティ
    public Crystal Crystal => CrystalControl.Crystal;
    public CrystalControl CrystalControl;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public LengthUnitEnum LengthUnit => waveLengthControl.LengthUnit;

    // 260425Cl WFO1000 対策: デザイナのシリアライゼーション対象から除外
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool MillerBravais { get => dataGridViewTextBoxColumnI.Visible; set => dataGridViewTextBoxColumnI.Visible = value; }
    #endregion

    #region 起動・終了
    public FormBeamInteraction()
    {
        InitializeComponent();
    }
    private void FormBeamInteraction_Load(object sender, EventArgs e)
    {
        // (260426Ch) 古い EventHandler 明示生成とコメント typo を整理
        // CrystalControl は外部から代入される参照 (このフォームの子コントロールでない) ためデザイナ登録不可 → コードで配線。260607Cl
        CrystalControl.CrystalChanged += crystalControl_CrystalChanged;
        dataGridView.CsvExporting += dataGridView_CsvExporting; // 261219Cl 追加: 右クリックの「表を CSV で保存」に計算の条件を書く
        ControlHelper.EnableDoubleBuffering(dataGridView); // 260717Cl: 6 ファイル重複のリフレクション 1 行を ControlHelper へ集約
        InitializeReflectionsTab();       // 260607Cl
        InitializeScatteringFactorsTab(); // 260606Cl
        InitializeAttenuationTab();       // 260606Cl
        InitializeFluorescenceTab();      // 260606Cl
        ApplyBeamDependentVisibility();   // 260607Ch 追加: 初期表示でも中性子/X線専用表示を反映
    }

    private void FormBeamInteraction_FormClosing(object sender, FormClosingEventArgs e)
    {
        e.Cancel = true;
        Visible = false;
    }

    #endregion

    #region --capture 用 (GuiCaptureHarness の線種別モード撮影) 260608Cl 追加
    /// <summary>--capture 用: 線源を設定して全タブを再計算する (GuiCaptureHarness.CaptureBeamInteractionModeShots から呼ぶ)。
    /// 線源切替で ApplyBeamDependentVisibility が走り、蛍光タブの増減 (X線のみ) も反映される。
    /// 既定の Cu Kα (8 keV) は電子線では MonteCarlo の低エネルギー端で退化し輸送グラフが NaN になるため、
    /// マニュアル用に線種ごとの代表値へ設定する (電子線=20 keV / X線=Cu Kα / 中性子=熱中性子 ~1.8 Å)。260608Cl 追加。</summary>
    // public void SetCaptureBeam(WaveSource source) // 260820Cl 旧: ReciPro の GuiCapture から呼ぶため public だった
    internal void SetCaptureBeam(WaveSource source) // 260820Cl: 呼び出し元 (GuiCaptureHarness) が同一アセンブリになったので internal 化
    {
        waveLengthControl.WaveSource = source;
        if (source == WaveSource.Electron)
            waveLengthControl.Energy = 20.0;            // 代表的な電子線エネルギー (MC の 1–30 keV 範囲内・輸送量が健全)
        else if (source == WaveSource.Xray)
            waveLengthControl.Energy = 8.04114721;      // Cu Kα 相当 (既定)
        else // Neutron: グラフ無し。σ_abs(1/v) 用に熱中性子の波長 (nm) を据える (電子線の短波長を引き継がせない)
            waveLengthControl.WaveLength = 0.18;
        SetSortedPlanes();
        UpdateAllTabs();
    }

    /// <summary>--capture 用: 線種×タブのクロップを撮るために TabControl をハーネスへ見せる。260608Cl 追加、260820Cl internal 化 (旧 public)。</summary>
    internal TabControl CaptureTabControl => tabControl;
    #endregion

    #region 共通: Crystal / 波長変更の追従 (両タブを更新)
    /// <summary>Scattering / Attenuation / Fluorescence の各タブを更新 (各メソッドが選択タブ以外を自己 return)。260606Cl 追加。</summary>
    private void UpdateAllTabs() { ApplyBeamDependentVisibility(); UpdateScatteringFactors(); UpdateAttenuation(); UpdateFluorescence(); }//260607Ch 変更: ビーム種依存の表示切替を先に適用 (旧: UpdateScatteringFactors(); UpdateAttenuation(); UpdateFluorescence();)

    /// <summary>ビーム種に応じて、グラフ領域や X線専用タブの表示を切り替える。260607Ch 追加。</summary>
    private void ApplyBeamDependentVisibility()
    {
        var neutron = waveLengthControl.WaveSource == WaveSource.Neutron;
        //260607Ch 中性子ではエネルギー依存グラフを出さず、元素別表だけを見せる。
        graphControlAtten.Visible = !neutron;
        graphControlScatteringFactor.Visible = !neutron;
        flowLayoutPanelAttenuationModel.Visible = !neutron;
        flowLayoutPanelScatteringFactorModel.Visible = !neutron;

        //260607Ch Fluorescence は X線専用。TabPage.Visible ではなく TabPages から外してタブヘッダ自体を消す。
        var xray = waveLengthControl.WaveSource == WaveSource.Xray;
        if (xray)
        {
            //260608Cl タブ順崩れ修正: Fluorescence は canonical 順(Reflections/Attenuations/ScatteringFactors/Fluorescence)の末尾。 (261230Cl 訂正)
            //          TabControl.TabPages.Insert はタブ順を壊す既知不具合があるため使わず、末尾 Add で復帰させる
            //          (他3タブは削除しないので Add=正位置)。
            if (!tabControl.TabPages.Contains(tabPageFluorescence))
                tabControl.TabPages.Add(tabPageFluorescence);
            //{ // 260607Ch 旧: Insert は再表示時にタブ順が崩れる
            //    var index = tabControl.TabPages.IndexOf(tabPageAttenuations);
            //    tabControl.TabPages.Insert(index >= 0 ? index + 1 : tabControl.TabPages.Count, tabPageFluorescence);
            //}
        }
        else if (tabControl.TabPages.Contains(tabPageFluorescence))
        {
            if (tabControl.SelectedTab == tabPageFluorescence)
                tabControl.SelectedTab = tabPageReflections;
            tabControl.TabPages.Remove(tabPageFluorescence);
        }
    }

    /// <summary>UI の言語に応じて、グラフの見出し・軸ラベル・凡例・単位と表の行名の訳を返す。260607Cl 追加。(261230Cl 訂正)</summary>
    //private static string Loc(string en, string ja) => System.Globalization.CultureInfo.CurrentUICulture.Name == "ja" ? ja : en; // 261105Cl 変更前
    // 261105Cl 変更 (監査 J11): ja 以外の 9 言語も訳す (以前はグラフの見出し・表の行名が 9 言語で英語のままだった)。
    //  呼び出し側はそのまま (en, ja) を渡し、他の言語の訳は下の locTable を英語の文字列で引いて Localization.Loc で選ぶ。表に無い文字列 (IMFP など、ラジオの訳も英語のもの) は英語
    private static string Loc(string en, string ja)
        => locTable.TryGetValue(en, out var t)
            ? Localization.Loc(en: en, ja: ja, de: t.de, fr: t.fr, es: t.es, pt: t.pt, it: t.it, ru: t.ru, zhHans: t.zhHans, zhHant: t.zhHant, ko: t.ko)
            : Localization.Loc(en: en, ja: ja);

    // 261105Cl 追加 (監査 J11): Loc(en, ja) の 9 言語の訳 (英語の文字列で引く)。用語はこのフォームの resx (ラジオ・タブ・ツールチップ) の訳に合わせた
    private static readonly Dictionary<string, (string de, string fr, string es, string pt, string it, string ru, string zhHans, string zhHant, string ko)> locTable = new()
    {
        // --- 軸ラベル・凡例ラベル・単位 ---
        ["Elastic MFP (nm)"] = ("Elastische MFP (nm)", "MFP élastique (nm)", "MFP elástico (nm)", "MFP elástico (nm)", "MFP elastico (nm)", "Упругий MFP (nm)", "弹性 MFP (nm)", "彈性 MFP (nm)", "탄성 MFP (nm)"),
        ["F(q), S(q) (electrons)"] = ("F(q), S(q) (Elektronen)", "F(q), S(q) (électrons)", "F(q), S(q) (electrones)", "F(q), S(q) (elétrons)", "F(q), S(q) (elettroni)", "F(q), S(q) (электроны)", "F(q), S(q) (电子数)", "F(q), S(q) (電子數)", "F(q), S(q) (전자 수)"),
        ["Normalized"] = ("Normiert", "Normalisé", "Normalizado", "Normalizado", "Normalizzato", "Нормированное", "归一化", "正規化", "정규화"),
        ["Range CSDA (µm)"] = ("Reichweite CSDA (µm)", "Portée CSDA (µm)", "Alcance CSDA (µm)", "Alcance CSDA (µm)", "Percorso CSDA (µm)", "Пробег CSDA (µm)", "射程 CSDA (µm)", "射程 CSDA (µm)", "비정 CSDA (µm)"),
        ["Relative intensity"] = ("Relative Intensität", "Intensité relative", "Intensidad relativa", "Intensidade relativa", "Intensità relativa", "Относительная интенсивность", "相对强度", "相對強度", "상대 강도"),
        ["σ elastic (nm²)"] = ("σ elastisch (nm²)", "σ élastique (nm²)", "σ elástica (nm²)", "σ elástica (nm²)", "σ elastica (nm²)", "σ упругое (nm²)", "σ 弹性 (nm²)", "σ 彈性 (nm²)", "σ 탄성 (nm²)"),
        ["Transmission (%)"] = ("Transmission (%)", "Transmission (%)", "Transmisión (%)", "Transmissão (%)", "Trasmissione (%)", "Пропускание (%)", "透射率 (%)", "透射率 (%)", "투과율 (%)"),
        ["f (electrons)"] = ("f (Elektronen)", "f (électrons)", "f (electrones)", "f (elétrons)", "f (elettroni)", "f (электроны)", "f (电子数)", "f (電子數)", "f (전자 수)"),
        ["norm:"] = ("norm.:", "norm.:", "norm.:", "norm.:", "norm.:", "норм.:", "归一化:", "正規化:", "정규화:"),
        ["Range:"] = ("Reichweite:", "Portée:", "Alcance:", "Alcance:", "Percorso:", "Пробег:", "射程:", "射程:", "비정:"),
        [" electrons"] = (" Elektronen", " électrons", " electrones", " elétrons", " elettroni", " электронов", " 个电子", " 個電子", " 전자"),
        // --- グラフのタイトル ---
        ["EDX requires xraylib"] = ("EDX erfordert xraylib", "EDX nécessite xraylib", "EDX requiere xraylib", "EDX requer xraylib", "EDX richiede xraylib", "Для EDX требуется xraylib", "EDX 需要 xraylib", "EDX 需要 xraylib", "EDX에는 xraylib가 필요합니다"),
        //["EDX emission lines"] = ("EDX-Emissionslinien", "Raies d'émission EDX", "Líneas de emisión EDX", "Linhas de emissão EDX", "Righe di emissione EDX", "Линии излучения EDX", "EDX 发射谱线", "EDX 發射譜線", "EDX 방출선"), // 261105Cl 変更前 (監査 J6 で題に注記を足した。新しい訳は表の末尾)
        ["Electron transport"] = ("Elektronentransport", "Transport des électrons", "Transporte de electrones", "Transporte de elétrons", "Trasporto degli elettroni", "Перенос электронов", "电子输运", "電子輸運", "전자 수송"),
        ["F(q) coherent and S(q) incoherent scattering"] = ("F(q) kohärente und S(q) inkohärente Streuung", "Diffusion cohérente F(q) et incohérente S(q)", "Dispersión coherente F(q) e incoherente S(q)", "Espalhamento coerente F(q) e incoerente S(q)", "Diffusione coerente F(q) e incoerente S(q)", "Когерентное F(q) и некогерентное S(q) рассеяние", "F(q) 相干与 S(q) 非相干散射", "F(q) 同調與 S(q) 非同調散射", "F(q) 가간섭성 및 S(q) 비간섭성 산란"),
        ["F(q)+S(q) requires xraylib"] = ("F(q)+S(q) erfordert xraylib", "F(q)+S(q) nécessite xraylib", "F(q)+S(q) requiere xraylib", "F(q)+S(q) requer xraylib", "F(q)+S(q) richiede xraylib", "Для F(q)+S(q) требуется xraylib", "F(q)+S(q) 需要 xraylib", "F(q)+S(q) 需要 xraylib", "F(q)+S(q)에는 xraylib가 필요합니다"),
        ["Linear attenuation coefficient µ (photoabsorption only)"] = ("Linearer Schwächungskoeffizient µ (nur Photoabsorption)", "Coefficient d'atténuation linéaire µ (photoabsorption seule)", "Coeficiente de atenuación lineal µ (solo fotoabsorción)", "Coeficiente de atenuação linear µ (apenas fotoabsorção)", "Coefficiente di attenuazione lineare µ (solo fotoassorbimento)", "Линейный коэффициент ослабления µ (только фотопоглощение)", "线性衰减系数 µ（仅光电吸收）", "線性衰減係數 µ（僅光電吸收）", "선형 감쇠 계수 µ (광전 흡수만)"),
        ["Mass attenuation coefficient µ/ρ (photoabsorption only)"] = ("Massenschwächungskoeffizient µ/ρ (nur Photoabsorption)", "Coefficient d'atténuation massique µ/ρ (photoabsorption seule)", "Coeficiente de atenuación másico µ/ρ (solo fotoabsorción)", "Coeficiente de atenuação de massa µ/ρ (apenas fotoabsorção)", "Coefficiente di attenuazione di massa µ/ρ (solo fotoassorbimento)", "Массовый коэффициент ослабления µ/ρ (только фотопоглощение)", "质量衰减系数 µ/ρ（仅光电吸收）", "質量衰減係數 µ/ρ（僅光電吸收）", "질량 감쇠 계수 µ/ρ (광전 흡수만)"),
        ["Mass attenuation coefficient µ/ρ"] = ("Massenschwächungskoeffizient µ/ρ", "Coefficient d'atténuation massique µ/ρ", "Coeficiente de atenuación másico µ/ρ", "Coeficiente de atenuação de massa µ/ρ", "Coefficiente di attenuazione di massa µ/ρ", "Массовый коэффициент ослабления µ/ρ", "质量衰减系数 µ/ρ", "質量衰減係數 µ/ρ", "질량 감쇠 계수 µ/ρ"),
        ["Linear attenuation coefficient µ"] = ("Linearer Schwächungskoeffizient µ", "Coefficient d'atténuation linéaire µ", "Coeficiente de atenuación lineal µ", "Coeficiente de atenuação linear µ", "Coefficiente di attenuazione lineare µ", "Линейный коэффициент ослабления µ", "线性衰减系数 µ", "線性衰減係數 µ", "선형 감쇠 계수 µ"),
        ["Neutron cross sections are listed in the table (no energy graph)"] = ("Neutronen-Wirkungsquerschnitte stehen in der Tabelle (keine Energiekurve)", "Les sections efficaces neutroniques figurent dans le tableau (pas de courbe en énergie)", "Las secciones eficaces de neutrones se muestran en la tabla (sin gráfica de energía)", "As seções de choque de nêutrons estão na tabela (sem gráfico de energia)", "Le sezioni d'urto neutroniche sono elencate nella tabella (nessun grafico in energia)", "Нейтронные сечения приведены в таблице (график по энергии не строится)", "中子截面列于表中（无能量曲线）", "中子截面列於表中（無能量曲線）", "중성자 단면적은 표에 나와 있습니다 (에너지 그래프 없음)"),
        ["Neutron scattering length b does not depend on s (no curve)"] = ("Die Neutronen-Streulänge b hängt nicht von s ab (keine Kurve)", "La longueur de diffusion neutronique b ne dépend pas de s (pas de courbe)", "La longitud de dispersión de neutrones b no depende de s (sin curva)", "O comprimento de espalhamento de nêutrons b não depende de s (sem curva)", "La lunghezza di diffusione neutronica b non dipende da s (nessuna curva)", "Длина рассеяния нейтронов b не зависит от s (кривая не строится)", "中子散射长度 b 与 s 无关（无曲线）", "中子散射長度 b 與 s 無關（無曲線）", "중성자 산란 길이 b는 s에 의존하지 않습니다 (곡선 없음)"),
        ["{0} vs electron energy"] = ("{0} über der Elektronenenergie", "{0} en fonction de l'énergie des électrons", "{0} frente a la energía del electrón", "{0} em função da energia do elétron", "{0} in funzione dell'energia dell'elettrone", "{0} в зависимости от энергии электронов", "{0} 随电子能量的变化", "{0} 隨電子能量的變化", "{0} 대 전자 에너지"),
        ["Electron scattering factor fe(s)"] = ("Elektronen-Streufaktor fe(s)", "Facteur de diffusion des électrons fe(s)", "Factor de dispersión de electrones fe(s)", "Fator de espalhamento de elétrons fe(s)", "Fattore di diffusione per elettroni fe(s)", "Электронный фактор рассеяния fe(s)", "电子散射因子 fe(s)", "電子散射因子 fe(s)", "전자 산란 인자 fe(s)"),
        ["X-ray atomic scattering factor f(s)"] = ("Atomarer Röntgen-Streufaktor f(s)", "Facteur de diffusion atomique des rayons X f(s)", "Factor de dispersión atómica de rayos X f(s)", "Fator de espalhamento atômico de raios X f(s)", "Fattore di diffusione atomica per raggi X f(s)", "Рентгеновский атомный фактор рассеяния f(s)", "X射线原子散射因子 f(s)", "X 射線原子散射因子 f(s)", "X선 원자 산란 인자 f(s)"),
        ["Transmission for thickness t = {0}"] = ("Transmission bei Dicke t = {0}", "Transmission pour une épaisseur t = {0}", "Transmisión para un espesor t = {0}", "Transmissão para espessura t = {0}", "Trasmissione per spessore t = {0}", "Пропускание при толщине t = {0}", "厚度 t = {0} 时的透射率", "厚度 t = {0} 時的透射率", "두께 t = {0}에서의 투과율"),
        // --- スカラ表の行名 ---
        ["µ/ρ (total)"] = ("µ/ρ (gesamt)", "µ/ρ (total)", "µ/ρ (total)", "µ/ρ (total)", "µ/ρ (totale)", "µ/ρ (полный)", "µ/ρ (总)", "µ/ρ (總)", "µ/ρ (전체)"),
        ["µ (linear)"] = ("µ (linear)", "µ (linéaire)", "µ (lineal)", "µ (linear)", "µ (lineare)", "µ (линейный)", "µ (线性)", "µ (線性)", "µ (선형)"),
        ["Attenuation length"] = ("Schwächungslänge", "Longueur d'atténuation", "Longitud de atenuación", "Comprimento de atenuação", "Lunghezza di attenuazione", "Длина ослабления", "衰减长度", "衰減長度", "감쇠 길이"),
        ["Transmission"] = ("Transmission", "Transmission", "Transmisión", "Transmissão", "Trasmissione", "Пропускание", "透射率", "透射率", "투과율"),
        ["θc (critical)"] = ("θc (kritisch)", "θc (critique)", "θc (crítico)", "θc (crítico)", "θc (critico)", "θc (критический)", "θc (临界角)", "θc (臨界角)", "θc (임계각)"),
        ["X-ray SLD (Re)"] = ("Röntgen-SLD (Re)", "SLD rayons X (Re)", "SLD de rayos X (Re)", "SLD de raios X (Re)", "SLD raggi X (Re)", "Рентгеновская SLD (Re)", "X射线 SLD (实部)", "X 射線 SLD (實部)", "X선 SLD (실수부)"),
        ["source"] = ("Quelle", "source", "fuente", "fonte", "fonte", "источник", "来源", "來源", "출처"),
        ["λ (electron)"] = ("λ (Elektron)", "λ (électron)", "λ (electrón)", "λ (elétron)", "λ (elettrone)", "λ (электрон)", "λ (电子)", "λ (電子)", "λ (전자)"),
        ["σ elastic"] = ("σ elastisch", "σ élastique", "σ elástica", "σ elástica", "σ elastica", "σ упругое", "σ 弹性", "σ 彈性", "σ 탄성"),
        ["Elastic MFP"] = ("Elastische MFP", "MFP élastique", "MFP elástico", "MFP elástico", "MFP elastico", "Упругий MFP", "弹性 MFP", "彈性 MFP", "탄성 MFP"),
        ["|dE/ds| (loss)"] = ("|dE/ds| (Verlust)", "|dE/ds| (perte)", "|dE/ds| (pérdida)", "|dE/ds| (perda)", "|dE/ds| (perdita)", "|dE/ds| (потери)", "|dE/ds| (损失)", "|dE/ds| (損失)", "|dE/ds| (손실)"),
        ["Plasma E"] = ("Plasma-E", "E plasma", "E de plasma", "E de plasma", "E di plasma", "Плазменная E", "等离子体 E", "電漿 E", "플라스마 E"),
        ["J (mean exc.)"] = ("J (mittl. Anregung)", "J (excit. moyenne)", "J (excit. media)", "J (excit. média)", "J (eccit. media)", "J (сред. возбужд.)", "J (平均激发)", "J (平均激發)", "J (평균 여기)"),
        ["Range (Kanaya-Okayama)"] = ("Reichweite (Kanaya-Okayama)", "Portée (Kanaya-Okayama)", "Alcance (Kanaya-Okayama)", "Alcance (Kanaya-Okayama)", "Percorso (Kanaya-Okayama)", "Пробег (Kanaya-Okayama)", "射程 (Kanaya-Okayama)", "射程 (Kanaya-Okayama)", "비정 (Kanaya-Okayama)"),
        ["Range (CSDA path)"] = ("Reichweite (CSDA-Weg)", "Portée (parcours CSDA)", "Alcance (trayectoria CSDA)", "Alcance (trajetória CSDA)", "Percorso (cammino CSDA)", "Пробег (путь CSDA)", "射程 (CSDA 路径)", "射程 (CSDA 路徑)", "비정 (CSDA 경로)"),
        ["mean Z, A"] = ("mittl. Z, A", "Z, A moyens", "Z, A medios", "Z, A médios", "Z, A medi", "сред. Z, A", "平均 Z, A", "平均 Z, A", "평균 Z, A"),
        ["b̄ (coherent)"] = ("b̄ (kohärent)", "b̄ (cohérent)", "b̄ (coherente)", "b̄ (coerente)", "b̄ (coerente)", "b̄ (когерентная)", "b̄ (相干)", "b̄ (同調)", "b̄ (가간섭성)"),
        ["Coherent SLD"] = ("Kohärente SLD", "SLD cohérente", "SLD coherente", "SLD coerente", "SLD coerente", "Когерентная SLD", "相干 SLD", "同調 SLD", "가간섭성 SLD"),
        ["Σ_total (macro)"] = ("Σ_total (makroskopisch)", "Σ_total (macro)", "Σ_total (macro)", "Σ_total (macro)", "Σ_total (macro)", "Σ_total (макро)", "Σ_total (宏观)", "Σ_total (巨觀)", "Σ_total (거시)"),
        ["Atten. length (1/Σ)"] = ("Schwächungslänge (1/Σ)", "Long. d'atténuation (1/Σ)", "Long. de atenuación (1/Σ)", "Compr. de atenuação (1/Σ)", "Lungh. di attenuazione (1/Σ)", "Длина ослабления (1/Σ)", "衰减长度 (1/Σ)", "衰減長度 (1/Σ)", "감쇠 길이 (1/Σ)"),
        //["strongest line"] = ("stärkste Linie", "raie la plus intense", "línea más intensa", "linha mais intensa", "riga più intensa", "самая сильная линия", "最强谱线", "最強譜線", "최강선"), // 261105Cl 変更前 (監査 J6 で注記を足した。新しい訳は下)
        // 261105Cl 追加 (監査 J6・J5)
        // 行名は表の Quantity 列 (200 px) に収まる長さにした (ru は「сильнейшая」だと収まらないので「главная」)。グラフの題は略さない
        // 261220Ch: 訳文を更新。
        ["strongest line (all lines)"] = ( /* 261220Cl 変更: 英語の見出し (呼び出し側のキー) に合わせた。旧キー "strongest line (excitation ignored)" のままで、9 言語の訳が出ていなかった */ "stärkste Linie (Anregung ignoriert)", "raie la plus intense (excit. ignorée)", "línea más intensa (excit. ignorada)", "linha mais intensa (excit. ignorada)", "riga più intensa (eccit. ignorata)", "главная линия (без учёта возб.)", "最强谱线（不考虑激发）", "最強譜線（不考慮激發）", "최강선 (전체 선 기준)"),
        ["EDX emission lines (reference list; excitation not considered)"] = ("EDX-Emissionslinien (Referenzliste; Anregung nicht berücksichtigt)", "Raies d'émission EDX (liste de référence ; excitation non prise en compte)", "Líneas de emisión EDX (lista de referencia; sin considerar la excitación)", "Linhas de emissão EDX (lista de referência; excitação não considerada)", "Righe di emissione EDX (elenco di riferimento; eccitazione non considerata)", "Линии излучения EDX (справочный список; возбуждение не учитывается)", "EDX 发射谱线（参考列表，不考虑激发）", "EDX 發射譜線（參考清單，不考慮激發）", "EDX 방출선 (참고용, 여기 조건 미반영)"),
        // 題の末尾に足すので短く (電子線の単一量の題 + これがグラフの幅 557 px に収まる長さ)
        [" (current {0} keV is out of range)"] = (" (aktuelle {0} keV außerhalb des Bereichs)", " ({0} keV actuels hors plage)", " ({0} keV actuales fuera de rango)", " ({0} keV atuais fora do intervalo)", " ({0} keV attuali fuori intervallo)", " ({0} keV вне диапазона)", "（当前 {0} keV 超出范围）", "（目前 {0} keV 超出範圍）", " (현재 {0} keV는 범위 밖)"),
    };
    // 260608Cl 変更: グラフ見出し文字列を resx から「コード内テーブル」へ移行。
    // 理由: これらは FormBeamInteraction.resx に手書きで追加していたが、VS デザイナでフォームを
    //       編集すると resx 再シリアライズ時に巻き込まれて消える事故が起きたため (260607Ch の resx 化を撤回)。
    //       日本語訳は既存の Loc(en, ja) で出し分ける。EN のみのキーはリテラルを返す。
    private string R(string name) => name switch
    {
        // --- 軸ラベル(AxisLabel*) ---
        "Graph.Axis.D.Angstrom" => "d (Å)",
        "Graph.Axis.D.Nm" => "d (nm)",
        "Graph.Axis.DedsKevNm" => "|dE/ds| (keV/nm)", // (260611Ch) 損失の大きさを描くため絶対値表記に統一
        "Graph.Axis.EKeV" => "E (keV)",
        "Graph.Axis.ElasticMfpNm" => Loc("Elastic MFP (nm)", "弾性MFP (nm)"),
        "Graph.Axis.ElectronFeNm" => "fe (nm)",
        "Graph.Axis.FqSqElectrons" => Loc("F(q), S(q) (electrons)", "F(q), S(q) (電子数)"),
        "Graph.Axis.ImfpNm" => Loc("IMFP (nm)", "非弾性MFP (nm)"),
        "Graph.Axis.MuCmInv" => "µ (cm⁻¹)",
        "Graph.Axis.MuRhoCm2G" => "µ/ρ (cm²/g)",
        //"Graph.Axis.Normalized" => Loc("Normalized", "正規化"), // 261105Cl 変更前
        "Graph.Axis.Normalized" => Loc("Normalized", "規格化"), // 261105Cl 変更 (作者決定 K1-A9: normalize = 規格化)
        "Graph.Axis.Q.AngstromInv" => "Q = 4π·sinθ/λ (Å⁻¹)",
        "Graph.Axis.Q.NmInv" => "Q = 4π·sinθ/λ (nm⁻¹)",
        "Graph.Axis.RangeCsdaMicron" => Loc("Range CSDA (µm)", "CSDA 飛程 (µm)"),
        "Graph.Axis.RelativeIntensity" => Loc("Relative intensity", "相対強度"),
        "Graph.Axis.S.AngstromInv" => "s = sinθ/λ (Å⁻¹)",
        "Graph.Axis.SigmaElasticNm2" => Loc("σ elastic (nm²)", "弾性散乱断面積 σ (nm²)"),
        "Graph.Axis.TransmissionPercent" => Loc("Transmission (%)", "透過率 (%)"),
        "Graph.Axis.TwoTheta" => "2θ (°)",
        "Graph.Axis.XrayFElectrons" => Loc("f (electrons)", "f (電子数)"),
        // --- 凡例ラベル(Label*) ---
        "Graph.Label.D" => "d:",
        "Graph.Label.Deds" => "|dE/ds|:", // (260611Ch)
        "Graph.Label.E" => "E:",
        "Graph.Label.F" => "f:",
        "Graph.Label.Fe" => "fe:",
        "Graph.Label.FqSq" => "F,S:",
        "Graph.Label.I" => "I:",
        "Graph.Label.Imfp" => "IMFP:",
        "Graph.Label.Intensity" => "I:",
        "Graph.Label.Mfp" => "MFP:",
        "Graph.Label.Mu" => "µ:",
        "Graph.Label.MuRho" => "µ/ρ:",
        //"Graph.Label.Normalized" => Loc("norm:", "正規化:"), // 261105Cl 変更前
        "Graph.Label.Normalized" => Loc("norm:", "規格化:"), // 261105Cl 変更 (作者決定 K1-A9)
        "Graph.Label.Q" => "Q:",
        "Graph.Label.Range" => Loc("Range:", "飛程:"),
        "Graph.Label.S" => "s:",
        "Graph.Label.Sigma" => "σ:",
        "Graph.Label.Transmission" => "T:",
        "Graph.Label.TwoTheta" => "2θ:",
        // --- グラフタイトル(GraphTitle) ---
        "Graph.Title.EdxRequiresXraylib" => Loc("EDX requires xraylib", "EDX には xraylib が必要です"),
        //"Graph.Title.EdxSticks" => Loc("EDX emission lines", "EDX 発光線"), // 261105Cl 変更前
        // 261105Cl 変更 (監査 J6): 蛍光のタブは入射エネルギーを見ず、励起できない線も描くので、参考の一覧だと明記する
        "Graph.Title.EdxSticks" => Loc("EDX emission lines (reference list; excitation not considered)", "EDX 発光線 (励起は考えない参考の一覧)"), // 261105Cl
        //"Graph.Title.ElectronTransportNormalized" => Loc("Electron transport (normalized: σ, elastic MFP, dE/ds)", "電子輸送 (正規化: σ・弾性MFP・dE/ds)"),//260611Cl 旧: 括弧内の曲線列挙は色付き凡例ラベルへ統合 (正規化は Y 軸ラベルが示す)
        "Graph.Title.ElectronTransportNormalized" => Loc("Electron transport", "電子輸送"),
        "Graph.Title.FqSq" => Loc("F(q) coherent and S(q) incoherent scattering", "F(q) 干渉性・S(q) 非干渉性散乱"),
        "Graph.Title.FqSqXraylibUnavailable" => Loc("F(q)+S(q) requires xraylib", "F(q)+S(q) には xraylib が必要です"),
        "Graph.Title.MuPhotoInternal" => Loc("Linear attenuation coefficient µ (photoabsorption only)", "線吸収係数 µ (光電吸収のみ)"),
        "Graph.Title.MuRhoPhotoInternal" => Loc("Mass attenuation coefficient µ/ρ (photoabsorption only)", "質量吸収係数 µ/ρ (光電吸収のみ)"),
        //"Graph.Title.MuRhoTotal" => Loc("Mass attenuation coefficient µ/ρ (total)", "質量吸収係数 µ/ρ (全)"),//260611Cl 旧: "(total)"/"(全)" は凡例 total と重複し余計なので削除 (キー名は xraylib 有効=全成分込みの識別子として据置)
        //"Graph.Title.MuTotal" => Loc("Linear attenuation coefficient µ (total)", "線吸収係数 µ (全)"),//260611Cl 旧: 同上
        "Graph.Title.MuRhoTotal" => Loc("Mass attenuation coefficient µ/ρ", "質量吸収係数 µ/ρ"),
        "Graph.Title.MuTotal" => Loc("Linear attenuation coefficient µ", "線吸収係数 µ"),
        "Graph.Title.NeutronNoEnergyGraph" => Loc("Neutron cross sections are listed in the table (no energy graph)", "中性子断面積は表に表示します (エネルギーグラフなし)"),
        "Graph.Title.NeutronScatteringNoGraph" => Loc("Neutron scattering length b does not depend on s (no curve)", "中性子散乱長 b は s に依存しません (曲線なし)"),
        "Graph.Title.QuantityVsE" => Loc("{0} vs electron energy", "{0} 対 電子エネルギー"),
        "Graph.Title.ScatteringFactorElectron" => Loc("Electron scattering factor fe(s)", "電子散乱因子 fe(s)"),//260608Cl 追加
        "Graph.Title.ScatteringFactorXray" => Loc("X-ray atomic scattering factor f(s)", "X線原子散乱因子 f(s)"),//260608Cl 追加
        "Graph.Title.TransmissionThroughThickness" => Loc("Transmission for thickness t = {0}", "厚さ t = {0} の透過率"),
        // --- 単位(Unit*) ---
        "Graph.Unit.Angstrom" => " Å",
        "Graph.Unit.AngstromInv" => " Å⁻¹",
        "Graph.Unit.Cm2G" => " cm²/g",
        "Graph.Unit.CmInv" => " cm⁻¹",
        "Graph.Unit.Degree" => " °",
        "Graph.Unit.Electrons" => Loc(" electrons", " 電子数"),
        "Graph.Unit.KeV" => " keV",
        "Graph.Unit.KeVPerNm" => " keV/nm",
        "Graph.Unit.Micron" => " µm",
        "Graph.Unit.Nm" => " nm",
        "Graph.Unit.Nm2" => " nm²",
        "Graph.Unit.NmInv" => " nm⁻¹",
        "Graph.Unit.Percent" => " %",
        _ => "",
    };

    private void crystalControl_CrystalChanged(object sender, EventArgs e)
    {
        //numericBoxCutoffD.Minimum = (Crystal.A + Crystal.B + Crystal.C) / 20; // 261105Cl 変更前
        // 261105Cl 変更 (監査 J8): 欄の表示単位に合わせる (Crystal.A などは nm)。以前は Å 表示 (既定) のとき下限が 1/10 になっていた
        numericBoxCutoffD.Minimum = (Crystal.A + Crystal.B + Crystal.C) / 20 * (LengthUnit == LengthUnitEnum.Angstrom ? 10 : 1); // 261105Cl
        attenMc = null;//260606Cl 結晶変更で電子輸送 MonteCarlo を無効化(組成変化で ElasticComponents が古くなるため)
        if (Visible)
        {
            SetSortedPlanes();
            UpdateAllTabs(); // 260606Cl
        }
    }
    private void FormBeamInteraction_VisibleChanged(object sender, EventArgs e)
    {
        if (Visible)
        {
            SetSortedPlanes();
            UpdateAllTabs(); // 260606Cl
        }
    }
    private void waveLengthControl1_WavelengthChanged(object sender, EventArgs e)
    {
        SetSortedPlanes();
        UpdateAllTabs(); // 260606Cl
    }
    #endregion

    #region Reflections タブ (反射・構造因子テーブル)
    private void numericBoxCutoffD_ValueChanged(object sender, EventArgs e) => SetSortedPlanes();

    private void buttonCopyClipboard_Click(object sender, EventArgs e)
    {
        var sb = new StringBuilder();
        var columns = dataGridView.Columns.Cast<DataGridViewColumn>().Where(static c => c.Visible).ToArray(); // (260426Ch)

        foreach (var column in columns)
            sb.Append(column.HeaderText).Append('\t');
        sb.AppendLine();

        foreach (DataGridViewRow row in dataGridView.Rows)
        {
            foreach (var column in columns)
                //sb.Append(row.Cells[column.Index].Value).Append('\t'); // 261105Cl 変更前
                // 261105Cl 変更 (監査 J9): 六方晶の i 列は CellFormatting で −(h+k) を出すだけの列 (Value は空) なので、表示している値を写す。他の列は従来どおり生の値
                sb.Append(column == dataGridViewTextBoxColumnI ? row.Cells[column.Index].FormattedValue : row.Cells[column.Index].Value).Append('\t'); // 261105Cl
            sb.AppendLine();
        }
        Clipboard.SetText(sb.ToString());
    }

    // 261219Cl 追加: 反射表を CSV で保存するとき (右クリックの「表を CSV で保存」)、計算の条件を先頭の注記 (# の行) に書く
    private void dataGridView_CsvExporting(object sender, TableCsvExportEventArgs e)
    {
        var c = Crystal;
        static string G(double v) => v.ToString("G10", System.Globalization.CultureInfo.InvariantCulture);
        var src = waveLengthControl.WaveSource;
        e.FileName = $"{c.Name} reflections";
        e.Comments.Add($"Reflections of {c.Name}, space group {c.Symmetry.SpaceGroupHMStr.Replace("sub", "_")} (No. {c.Symmetry.SpaceGroupNumber})");
        e.Comments.Add($"Cell: a={G(c.A * 10)} A, b={G(c.B * 10)} A, c={G(c.C * 10)} A, alpha={G(c.Alpha * 180 / Math.PI)} deg, beta={G(c.Beta * 180 / Math.PI)} deg, gamma={G(c.Gamma * 180 / Math.PI)} deg");
        e.Comments.Add($"Beam: {src}, wavelength={G(waveLengthControl.WaveLength * 10)} A, energy={G(waveLengthControl.Energy)} {(src == WaveSource.Neutron ? "meV" : "keV")}");
        e.Comments.Add($"d cutoff: {G(numericBoxCutoffD.Value)} {(LengthUnit == LengthUnitEnum.Angstrom ? "A" : "nm")}");
        e.Comments.Add($"Hide equivalent planes: {checkBoxHideEquivalentPlane.Checked}, hide prohibited planes: {checkBoxHideProhibitedPlanes.Checked}, Bragg-Brentano: {checkBoxBragBrentano.Checked}");
    }

    private void checkBoxBragBrentano_CheckedChanged(object sender, EventArgs e)
    {
        if (checkBoxBragBrentano.Checked) // (260426Ch) 分岐の重複を削減
        {
            checkBoxHideEquivalentPlane.Checked = true;
            checkBoxHideProhibitedPlanes.Checked = true;
        }
        checkBoxHideEquivalentPlane.Enabled = !checkBoxBragBrentano.Checked;
        checkBoxHideProhibitedPlanes.Enabled = !checkBoxBragBrentano.Checked;

        SetSortedPlanes();
    }

    private void SetSortedPlanes()
    {
        if (checkBoxTest.Checked)
        {
            numericBoxH_min_ValueChanged(this, EventArgs.Empty); // (260426Ch) 不要な object/EventArgs 生成を避ける
            return;
        }

        var c = (Crystal)Crystal.Clone();
        var waveLength = waveLengthControl.WaveLength;
        var waveSource = waveLengthControl.WaveSource;
        var cutoffD = LengthUnit == LengthUnitEnum.NanoMeter ? numericBoxCutoffD.Value : numericBoxCutoffD.Value / 10; // (260426Ch) 1 回だけの CutoffD helper をローカル化

        c.SetVectorOfG(cutoffD, waveSource, xrayEnergyKeV: waveLengthControl.Energy);//260606Cl X線異常分散(f'/f'')を反射表へ反映 (X線時のみ有効, 他ビームでは無視)

        Array.Sort(c.VectorOfG, (g1, g2) => g2.d.CompareTo(g1.d));

        var dataMember = DetachScatteringGrid(); // 260717Cl: 2 箇所に重複していた解除手順 5 行を集約
        dataGridViewTextBoxColumnMulti.Visible = checkBoxHideEquivalentPlane.Checked;
        dataGridViewTextBoxColumnIntCondition.Visible = !checkBoxHideProhibitedPlanes.Checked;
        dataGridView.DefaultCellStyle.Format = "";
        dataGridView.VirtualMode = true;

        if (c.VectorOfG.Length == 0)
        {
            bindingSourceScatteringFactor.DataMember = dataMember;
            DrawReflectionsGraph([]);//260607Cl 反射なし → グラフも空に
            return;
        }

        var max = c.VectorOfG.Max(g => g.RawIntensity);
        for (int i = 0; i < c.VectorOfG.Length; i++)
            c.VectorOfG[i].RelativeIntensity = c.VectorOfG[i].RawIntensity / max;

        if (checkBoxBragBrentano.Checked)
        {
            max = double.NegativeInfinity;
            // 261231Cl 追加: 粉末では h と −h が重なる。対称心の無い結晶でも 1 本にまとめる (旧: 半分の高さの 2 本に分かれた)。異常分散で |F| が違うときは 2 つの平均
            var f2 = c.VectorOfG.ToDictionary(g => g.Index, g => g.F.MagnitudeSquared());
            for (int i = 0; i < c.VectorOfG.Length; i++)
            {
                var g = c.VectorOfG[i];
                var twoTheta = 2 * Math.Asin(g.Length * waveLength / 2);
                // if (SymmetryStatic.IsRootPlane(g.Index, c.Symmetry, out var indices) && !double.IsNaN(twoTheta)) // 261231Cl 変更前
                if (SymmetryStatic.IsRootPlane(g.Index, c.Symmetry, out var indices, addInversion: true) && !double.IsNaN(twoTheta)) // 261231Cl 変更
                {
                    // var magnitude2 = g.F.MagnitudeSquared(); // (260426Ch) // 261231Cl 変更前
                    var magnitude2 = (f2[g.Index] + f2.GetValueOrDefault((-g.Index.h, -g.Index.k, -g.Index.l), f2[g.Index])) / 2; // 261231Cl 変更
                    if (waveSource == WaveSource.Xray)
                        c.VectorOfG[i].RawIntensity = magnitude2 * indices.Length / c.CellVolumeSquare * (1 + Math.Cos(twoTheta) * Math.Cos(twoTheta)) / Math.Sin(twoTheta) / Math.Sin(twoTheta / 2);
                    else
                        c.VectorOfG[i].RawIntensity = magnitude2 * indices.Length / c.CellVolumeSquare / Math.Sin(twoTheta) / Math.Sin(twoTheta / 2);

                    max = Math.Max(max, c.VectorOfG[i].RawIntensity);
                }
                else // 261105Cl 追加 (監査 J25): 届かない反射 (d < λ/2) と代表でない等価面は粉末の強度 0。以前は |F|² のまま残り、BB の強度の最大で割った意味のない相対強度が表に出ていた
                    c.VectorOfG[i].RawIntensity = 0; // 261105Cl
            }

            for (int i = 0; i < c.VectorOfG.Length; i++)
                c.VectorOfG[i].RelativeIntensity = c.VectorOfG[i].RawIntensity / max;
        }

        var peaks = new List<(double twoTheta, double inten, int h, int k, int l)>();//260607Cl 回折ピークグラフ用 (反射表と同じフィルタ後データ)
        foreach (var g in c.VectorOfG)
        {
            // var root = SymmetryStatic.IsRootPlane(g.Index, c.Symmetry, out var indices); // 261231Cl 変更前
            var root = SymmetryStatic.IsRootPlane(g.Index, c.Symmetry, out var indices, addInversion: checkBoxBragBrentano.Checked); // 261231Cl 変更: 粉末の表示では h と −h をまとめる
            if (checkBoxHideEquivalentPlane.Checked && !root)
                continue;

            var condition = c.Symmetry.CheckExtinctionRule(g.Index);
            if (checkBoxHideProhibitedPlanes.Checked && condition.Length != 0)
                continue;

            var d = LengthUnit == LengthUnitEnum.NanoMeter ? 1 / g.Length : 1 / g.Length * 10;
            var twoTheta = 2 * Math.Asin(g.Length * waveLength / 2) / Math.PI * 180;
            dataSet.DataTableScatteringFactor.Add(g.Index.h, g.Index.k, g.Index.l, indices.Length, d, double.IsNaN(twoTheta) ? double.PositiveInfinity : twoTheta, g.F, g.RelativeIntensity, g.Extinction);
            peaks.Add((twoTheta, g.RelativeIntensity, g.Index.h, g.Index.k, g.Index.l));//260607Cl
        }
        bindingSourceScatteringFactor.DataMember = dataMember;
        DrawReflectionsGraph(peaks);//260607Cl 反射表と同じデータで graphControlReflections に回折ピーク(2θスティック+hkl)を描画
    }

    //260607Cl X軸/対数トグル変更時に再計算せず再描画するため、直近の反射リストを保持
    private List<(double twoTheta, double inten, int h, int k, int l)> lastReflPeaks;
    private bool lastReflShowLabels = true;

    /// <summary>反射リスト (2θ, 相対強度, hkl) から graphControlReflections に回折ピーク(スティック)と強度上位の hkl ラベルを描く。
    /// X軸は comboBoxReflXAxis (2θ / d / Q)、強度軸は checkBoxReflLog で線形/対数を切替。
    /// showLabels=false でラベルを付けない (テスト掃引は分数指数があり得るため)。260607Cl 追加。</summary>
    private void DrawReflectionsGraph(List<(double twoTheta, double inten, int h, int k, int l)> peaks, bool showLabels = true)
    {
        lastReflPeaks = peaks; lastReflShowLabels = showLabels;//260607Cl 軸/対数トグル時の再描画用に保持

        int axisMode = comboBoxReflXAxis?.SelectedIndex ?? 0;// 0:2θ 1:d 2:Q  260607Cl
        bool logI = checkBoxReflLog?.Checked ?? false;       //260607Cl 強度を対数表示
        bool ang = LengthUnit == LengthUnitEnum.Angstrom;
        double lambda = waveLengthControl.WaveLength;       // nm

        graphControlReflections.GraphTitle = "";
        switch (axisMode)//260607Cl X軸ラベル/単位をモードで切替
        {
            case 1:
                //260607Ch resx 化 (旧: graphControlReflections.AxisLabelX = ang ? "d (Å)" : "d (nm)")
                graphControlReflections.AxisLabelX = R(ang ? "Graph.Axis.D.Angstrom" : "Graph.Axis.D.Nm");
                graphControlReflections.LabelX = R("Graph.Label.D"); graphControlReflections.UnitX = R(ang ? "Graph.Unit.Angstrom" : "Graph.Unit.Nm"); break;
            case 2:
                //260607Ch resx 化 (旧: graphControlReflections.AxisLabelX = ang ? "Q = 4π·sinθ/λ (Å⁻¹)" : "Q = 4π·sinθ/λ (nm⁻¹)")
                graphControlReflections.AxisLabelX = R(ang ? "Graph.Axis.Q.AngstromInv" : "Graph.Axis.Q.NmInv");
                graphControlReflections.LabelX = R("Graph.Label.Q"); graphControlReflections.UnitX = R(ang ? "Graph.Unit.AngstromInv" : "Graph.Unit.NmInv"); break;
            default:
                //260607Ch resx 化 (旧: graphControlReflections.AxisLabelX = "2θ (°)")
                graphControlReflections.AxisLabelX = R("Graph.Axis.TwoTheta");
                graphControlReflections.LabelX = R("Graph.Label.TwoTheta"); graphControlReflections.UnitX = R("Graph.Unit.Degree"); break;
        }
        graphControlReflections.AxisLabelY = R("Graph.Axis.RelativeIntensity");//260607Ch resx 化
        graphControlReflections.LabelY = R("Graph.Label.I");
        graphControlReflections.UnitY = "";
        graphControlReflections.YLog = logI;//260607Cl 対数強度
        graphControlReflections.FixLowerXToZero = axisMode != 1;//260607Cl 2θ/Q は0始点、d は実データ範囲

        // 回折する反射のみ (2θ が有限。d < λ/2 は NaN→PositiveInfinity で除外)
        //var valid = peaks.Where(p => !double.IsNaN(p.twoTheta) && !double.IsInfinity(p.twoTheta) && p.inten > 0).ToList(); // 261230Cl 変更前
        //var valid = peaks.Where(p => double.IsFinite(p.twoTheta) && p.inten > 0).ToList(); // 261230Cl 変更 // 261231Cl 変更前
        var valid = peaks.Where(p => double.IsFinite(p.twoTheta) && p.twoTheta > 0 && p.inten > 0).ToList(); // 261231Cl 変更: 000 (2θ = 0) は d が無限大になり、横軸の範囲が決まらないので除く
        if (valid.Count == 0)
        {
            graphControlReflections.Annotations = [];
            graphControlReflections.ClearProfile();
            return;
        }
        double maxI = valid.Max(p => p.inten);
        if (!(maxI > 0)) maxI = 1;
        double baseY = logI ? 1e-4 : 0;//260607Cl 対数では0始点(=log−∞)が使えないので微小フロアから立てる(正規化強度0..1に対し1e-4)

        // 2θ[deg] → 選択中X軸の値 (260607Cl)
        double X(double twoTheta)
        {
            if (axisMode == 0) return twoTheta;
            double sinT = Math.Sin(twoTheta / 2 * Math.PI / 180);
            if (axisMode == 1) { double dNm = lambda / (2 * sinT); return ang ? dNm * 10 : dNm; }   // d [nm]→[Å]
            double qNm = 4 * Math.PI * sinT / lambda; return ang ? qNm / 10 : qNm;                   // Q [nm⁻¹]→[Å⁻¹]
        }

        // hkl ラベルは強度上位のみ (スティックが密でも読めるように)。AddProfiles 前に設定し内部 Draw() で一括描画。
        graphControlReflections.Annotations = showLabels
            ? [.. valid.OrderByDescending(p => p.inten).Take(scatMaxPeakLabels)
                .Select(p => new GraphControl.GraphAnnotation(X(p.twoTheta), double.NaN, HklLabel(p.h, p.k, p.l), Color.FromArgb(0x55, 0x55, 0x55), Vertical: true, GuideLine: false))]
            : [];

        // 各反射を (X,baseY)-(X,I) の縦スティックで描く (相対強度に正規化。対数時は下端をフロアに)
        graphControlReflections.AddProfiles([.. valid.Select(p =>
            new Profile(new List<PointD> { new(X(p.twoTheta), baseY), new(X(p.twoTheta), Math.Max(p.inten / maxI, baseY)) }) { Color = Color.FromArgb(0x1f, 0x77, 0xb4), LineWidth = 1f })]);
    }

    /// <summary>Reflections タブの X軸/対数トグル変更時に直近データで再描画する (再計算なし)。260607Cl 追加。</summary>
    private void reflectionsView_OptionChanged(object sender, EventArgs e)
    {
        if (lastReflPeaks != null) DrawReflectionsGraph(lastReflPeaks, lastReflShowLabels);
    }

    /// <summary>Reflections タブの X軸切替コンボの初期化 (Load から。イベントは Designer で登録)。260607Cl 追加。(261230Cl 訂正)</summary>
    private void InitializeReflectionsTab()
    {
        comboBoxReflXAxis.Items.Clear();
        comboBoxReflXAxis.Items.AddRange(["2θ", "d", "Q"]);
        comboBoxReflXAxis.SelectedIndex = 0;// 既定 2θ (旧来の表示)。260607Cl イベントはデザイナ登録 (Load 時発火も lastReflPeaks==null で無害)
        // 260608Ch 固定 tooltip は Designer の resources.GetString(...) と FormBeamInteraction*.resx に集約。
    }

    #region テストコード (手動 h,k,l 掃引)
    private void numericBoxH_min_ValueChanged(object sender, EventArgs e)
    {
        var c = (Crystal)Crystal.Clone();
        var waveLength = waveLengthControl.WaveLength;
        var waveSource = waveLengthControl.WaveSource;

        var dataMember = DetachScatteringGrid(); // 260717Cl: 2 箇所に重複していた解除手順 5 行を集約

        var peaks = new List<(double twoTheta, double inten, int h, int k, int l)>();//260607Cl 回折ピークグラフ用 (掃引は分数指数があり得るため hkl ラベルは付けない)
        for (double h = numericBoxH_min.Value; h <= numericBoxH_max.Value + 1e-10; h += numericBoxH_step.Value)
            for (double k = numericBoxK_min.Value; k <= numericBoxK_max.Value + 1e-10; k += numericBoxK_step.Value)
                for (double l = numericBoxL_min.Value; l <= numericBoxL_max.Value + 1e-10; l += numericBoxL_step.Value)
                {
                    var gLength = (h * c.A_Star + k * c.B_Star + l * c.C_Star).Length;
                    var d = 1 / gLength;
                    var twoTheta = 2 * Math.Asin(gLength * waveLength / 2) / Math.PI * 180;
                    var f = Crystal.GetStructureFactor(waveSource, c.Atoms, (h, k, l), 1 / d / d / 4.0, xrayEnergyKeV: waveLengthControl.Energy);//260606Cl 異常分散を本表(SetSortedPlanes)と整合させる(X線時のみ有効, 既定ON)

                    //dataSet.DataTableScatteringFactor.Add(h, k, l, 1, d, twoTheta, f, f.MagnitudeSquared(), []); // 261105Cl 変更前
                    // 261105Cl 変更 (監査 J10): 表の d は列の見出し (d (Å) / d (nm)) の単位で入れる (SetSortedPlanes と同じ)。以前は見出しが Å でも nm の値だった
                    dataSet.DataTableScatteringFactor.Add(h, k, l, 1, LengthUnit == LengthUnitEnum.NanoMeter ? d : d * 10, twoTheta, f, f.MagnitudeSquared(), []); // 261105Cl
                    peaks.Add((twoTheta, f.MagnitudeSquared(), 0, 0, 0));//260607Cl 強度=|F|² (指数は未使用)
                }
        dataGridView.DefaultCellStyle.Format = "g8";
        dataGridView.VirtualMode = true;
        bindingSourceScatteringFactor.DataMember = dataMember;
        DrawReflectionsGraph(peaks, showLabels: false);//260607Cl テスト掃引もグラフ更新 (ラベルなし)
    }

    private void checkBoxTest_CheckedChanged(object sender, EventArgs e)
    {
        panel1.Visible = checkBoxTest.Checked;
        if (panel1.Visible)
            numericBoxH_min_ValueChanged(sender, e);
        else
            SetSortedPlanes();
    }
    #endregion

    private void radioButtonNanoMeter_CheckedChanged(object sender, EventArgs e)
    {
        dataGridViewTextBoxColumnD.HeaderText = LengthUnit == LengthUnitEnum.Angstrom ? "d (Å)" : "d (nm)";
        numericBoxCutoffD.FooterText = LengthUnit == LengthUnitEnum.Angstrom ? "Å" : "nm";
        //numericBoxCutoffD.Value = LengthUnit == LengthUnitEnum.Angstrom ? numericBoxCutoffD.Value * 10 : numericBoxCutoffD.Value / 10; // 261105Cl 変更前
        // 261105Cl 変更 (監査 J8): 下限も単位と一緒に換算する。値が下限で切られないよう、nm→Å は値を先に、Å→nm は下限を先に変える
        if (LengthUnit == LengthUnitEnum.Angstrom) // 261105Cl
        {
            numericBoxCutoffD.Maximum *= 10; // 261231Cl 追加: 上限も換算する (1 nm を超える値が 10 Å に切られていた)
            numericBoxCutoffD.Value *= 10; // 261105Cl
            numericBoxCutoffD.Minimum *= 10; // 261105Cl
        }
        else
        {
            numericBoxCutoffD.Minimum /= 10; // 261105Cl
            numericBoxCutoffD.Value /= 10; // 261105Cl
            numericBoxCutoffD.Maximum /= 10; // 261231Cl 追加
        }
    }

    private void dataGridView_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        // 260717Cl: BoundControl/LatticePlaneControl と 3 連コピペだった i=−(h+k) 表示を ControlHelper へ集約
        => ControlHelper.FormatMillerBravaisI(dataGridView, e, dataGridViewTextBoxColumnI, dataGridViewTextBoxColumnH, dataGridViewTextBoxColumnK);
    #endregion

    #region Scattering factors タブ (X線 / 電子線) 260606Cl 追加

    // 曲線描画の s 範囲 (s = sinθ/λ, 単位 Å⁻¹) と分割数
    //private const double scatSMaxAng = 2.0;//260611Cl 旧: X線/電子で別の上限に分割 (X線は WK が s=6Å⁻¹ まで有効なので 4 へ拡大)
    //private const int scatPoints = 200;//260611Cl 旧: 上限に応じた点密度 (100点/Å⁻¹) に変更
    private const double scatSMaxXray = 4.0, scatSMaxElectron = 2.0;//260611Cl X軸のパン・ズーム上限 [Å⁻¹]。初期表示はその半分 (0-2 / 0-1)
    private const int scatPointsPerAng = 100;//260611Cl 1Å⁻¹ あたりの分割数

    // 元素ごとの曲線色 (matplotlib tab10 相当)
    private static readonly Color[] scatPalette =
    [
        Color.FromArgb(0x1f, 0x77, 0xb4), Color.FromArgb(0xff, 0x7f, 0x0e), Color.FromArgb(0x2c, 0xa0, 0x2c),
        Color.FromArgb(0xd6, 0x27, 0x28), Color.FromArgb(0x94, 0x67, 0xbd), Color.FromArgb(0x8c, 0x56, 0x4b),
        Color.FromArgb(0xe3, 0x77, 0xc2), Color.FromArgb(0x7f, 0x7f, 0x7f), Color.FromArgb(0xbc, 0xbd, 0x22),
        Color.FromArgb(0x17, 0xbe, 0xcf),
    ];

    //private enum ElectronModel { Peng, Kirkland, EightGaussian }//260818Cl 旧
    private enum ElectronModel { Peng, Kirkland, EightGaussian, Temari }//260818Cl 変更: Temari (第一原理・中性原子 Z=1-86) を追加

    // MiniTable のカーソル再計算用に現在の構成元素を保持
    private readonly record struct ScatElement(string Name, int Z, int Sub, double Biso, Color Color);
    private ScatElement[] scatElements = [];
    //260606Cl X線異常分散 f'/f''((Z,energy)依存=カーソル s 非依存)を scatElements と同順で事前計算したキャッシュ。電子線時は空。カーソルドラッグ毎の native 呼びを避ける。
    private (double fp, double fpp)[] scatXrayDisp = [];
    //260818Cl 追加: 原子散乱因子 Factor(s²) は s 非依存の選択 (Z/sub/線種/モデル/出典) だけで決まるのに、
    //  UpdateScatteringTable がカーソルドラッグの度に元素数ぶん作り直していた。scatXrayDisp と同じ方針で
    //  UpdateScatteringFactors が 1 回だけ構築し、描画と表の両方がこれを引く。scatElements と同順・同長。
    private Func<double, double>[] scatFactors = [];
    private double scatCursorS = 0.5; // カーソル縦線位置 (s, Å⁻¹)。ドラッグで更新 (0 だと Y 軸に重なり掴みにくいので 0.5 始点)
    private const int scatMaxPeakLabels = 30; // 260607Cl 回折ピークオーバーレイで hkl ラベルを付ける本数 (強度上位)

    /// <summary>Scattering factors タブの初期化 (Load から)。イベントは Designer で登録している。(261230Cl 訂正)</summary>
    private void InitializeScatteringFactorsTab()
    {
        //260607Cl ラジオ/チェック/LinePositionChanged のイベントはデザイナ登録へ移動 (Form 全体でデザイナ登録に統一)
        if (!radioButtonXrayFs.Checked && !radioButtonXrayFqSq.Checked) radioButtonXrayFs.Checked = true;                  // 既定: f(s)
        //260818Cl 追加: X線 f(s) の「出典」はモード軸 (f(s) / F(q)+S(q)) とは別の軸。既定は Waasmaier-Kirfel (現行挙動を変えない)
        if (!radioButtonXraySrcWK.Checked && !radioButtonXraySrcTemari.Checked) radioButtonXraySrcWK.Checked = true;
        //if (!radioButtonElectronPeng.Checked && !radioButtonElectronKirkland.Checked && !radioButtonElectronEightGaussian.Checked) radioButtonElectronPeng.Checked = true; // 260818Cl 旧
        if (!radioButtonElectronPeng.Checked && !radioButtonElectronKirkland.Checked && !radioButtonElectronEightGaussian.Checked && !radioButtonElectronTemari.Checked) radioButtonElectronPeng.Checked = true; // 既定: Peng

        graphControlScatteringFactor.VerticalLineMarkerVisible = true; // 各曲線にカーソル交点マーカー

        //260607Cl 線種別 3 表の列はデザイナ定義 (ヘッダ翻訳は resx/.ja.resx)。ここでは整列/書式/AutoSize/非ソートだけコードで設定する。
        //          元素/モデル列は内容フィット (AllCells)、数値列は Fill で伸縮 (相対幅はデザイナの FillWeight で微調整可)。
        var R = DataGridViewContentAlignment.MiddleRight;
        //260819Cl colSfxModel 追加: 電子線表の model 列と対称に、X線 f(s) の出典 (Waasmaier-Kirfel / Temari) を出す。
        //  出典名は内容フィット (AllCells) にする — "Waasmaier-Kirfel" は Fill だと確実に切れる。
        ConfigCol(colSfxElem, default); ConfigCol(colSfxZ, R, "0", true); ConfigCol(colSfxFs, R, "g4", true); ConfigCol(colSfxFp, R, "g3", true); ConfigCol(colSfxFpp, R, "g3", true); ConfigCol(colSfxModel, default);
        ConfigCol(colSfeElem, default); ConfigCol(colSfeZ, R, "0", true); ConfigCol(colSfeFe, R, "g4", true); ConfigCol(colSfeModel, default);
        ConfigCol(colSfnElem, default); ConfigCol(colSfnBcoh, R, "g4", true); ConfigCol(colSfnScoh, R, "g4", true); ConfigCol(colSfnSinc, R, "g4", true);

        // 元素数×行で増減する表は縦スクロール許可 → 多元素結晶でクリップしない
        foreach (var t in new[] { miniTableScatteringFactorsXray, miniTableScatteringFactorsElectron, miniTableScatteringFactorsNeutron })
            t.AllowVerticalScroll = true;
    }

    //private ElectronModel CurrentElectronModel()
    //    => radioButtonElectronKirkland.Checked ? ElectronModel.Kirkland : radioButtonElectronEightGaussian.Checked ? ElectronModel.EightGaussian : ElectronModel.Peng;//260818Cl 旧
    private ElectronModel CurrentElectronModel()//260818Cl 変更: Temari を追加
        => radioButtonElectronKirkland.Checked ? ElectronModel.Kirkland
         : radioButtonElectronEightGaussian.Checked ? ElectronModel.EightGaussian
         : radioButtonElectronTemari.Checked ? ElectronModel.Temari
         : ElectronModel.Peng;

    /// <summary>X線 f(s) の出典に Temari を選んでいるか。260818Cl 追加。
    /// <para>⚠ **f(s) モードであることも条件に含める**。F(q)+S(q) は xraylib 固有で出典軸を持たないため。
    /// 260818Cl 修正: ここが出典ラジオだけを見ていたので、F(q)+S(q) へ切り替えても
    /// <b>表の f(s) 列だけ Temari のまま</b>という漏れがあった (曲線は DrawFqSqCurves へ逃げるが、
    /// UpdateScatteringTable は fqsq で分岐しない)。出典ラジオは Disabled・注記も非表示なので、
    /// イオンや Z=87-98 のセルが理由の見えないまま空欄になっていた。</para></summary>
    private bool CurrentXrayIsTemari() => radioButtonXrayFs.Checked && radioButtonXraySrcTemari.Checked;

    private void scattering_OptionChanged(object sender, EventArgs e)
    {
        if (sender is RadioButton { Checked: false }) return; // ラジオの解除側イベントは無視
        UpdateScatteringFactors();
    }

    private void scattering_LinePositionChanged()
    {
        var lines = graphControlScatteringFactor.VerticalLines;
        if (lines.Length > 0) scatCursorS = lines[0].X;
        UpdateScatteringTable(scatCursorS); // 各元素の f(s) を MiniTable へ読み出し
    }

    /// <summary>ビーム種 (X線 / 電子線) に応じて散乱因子の曲線と表を更新する。</summary>
    private void UpdateScatteringFactors()
    {
        if (!IsHandleCreated || Crystal == null) return;
        if (tabControl.SelectedTab != tabPageScatteringFactors) return; // 260606Cl 追加: 非表示タブは計算しない (Attenuation/Fluorescence と同様。タブ切替時に SelectedIndexChanged で更新)

        var src = waveLengthControl.WaveSource;

        // モード切替ラジオ (flowLayoutPanel) をビームで表示/非表示
        flowLayoutPanelModel_Xray.Visible = src == WaveSource.Xray;
        flowLayoutPanelModel_Electron.Visible = src == WaveSource.Electron;
        //260818Cl 追加: X線 f(s) の出典ラジオ (Waasmaier-Kirfel / Temari)。F(q)+S(q) は xraylib 固有なので出典軸を無効化する
        flowLayoutPanelSource_Xray.Visible = src == WaveSource.Xray;
        flowLayoutPanelSource_Xray.Enabled = src == WaveSource.Xray && radioButtonXrayFs.Checked;
        //260819Cl labelTemariNotice を廃止 (作者判断)。対応範囲は Temari ラジオのツールチップが述べており、
        //  近い将来 Temari がイオンにも対応する予定なので、「中性原子のみ」を恒久的な GUI 要素にしない。

        //260607Cl 線種別 MiniTable は選択中の線種だけ Visible (他は非表示)
        miniTableScatteringFactorsXray.Visible = src == WaveSource.Xray;
        miniTableScatteringFactorsElectron.Visible = src == WaveSource.Electron;
        miniTableScatteringFactorsNeutron.Visible = src == WaveSource.Neutron;

        bool electron = src == WaveSource.Electron;
        bool neutron = src == WaveSource.Neutron;

        //260607Cl 中性子: 散乱長は s 非依存 → 曲線は描かず「no s dependence」メッセージ。表は b/σ を出す。
        if (neutron)
        {
            scatXrayDisp = [];
            scatFactors = [];
            DrawNeutronScatteringInfo();
            UpdateNeutronScatteringTable();
            return;
        }

        scatElements = BuildScatElements(electron);//260607Cl 中性子経路では未使用なので早期 return の後で構築
        bool fqsq = !electron && radioButtonXrayFqSq.Checked;

        //260606Cl f'/f''((Z,energy)依存・s 非依存)を1回だけ事前計算しキャッシュ。UpdateScatteringTable はこれを使い、カーソルドラッグ毎の native 呼びを回避する。
        scatXrayDisp = electron
            ? []
            : [.. scatElements.Select(el => (Xraylib.Fprime(el.Z, waveLengthControl.Energy), Xraylib.Fdoubleprime(el.Z, waveLengthControl.Energy)))];

        //260818Cl 追加: 因子デリゲートを元素ごとに 1 回だけ解決する (未対応は null のまま = 曲線を描かず表は空欄)
        var model = electron ? CurrentElectronModel() : default;
        bool xrayTemari = !electron && CurrentXrayIsTemari();
        scatFactors = [.. scatElements.Select(el => GetFactor(el.Z, el.Sub, electron, model, xrayTemari))];

        //260606Cl 縦線(カーソル)を AddProfiles より前に設定し、AddProfiles 内部の Draw() で曲線・縦線・交点マーカーを一括描画する(旧: AddProfiles 後に縦線設定→明示 Draw() で二重描画していた)。
        graphControlScatteringFactor.VerticalLines = [new PointD(scatCursorS, double.NaN)];
        DrawScatteringCurves(electron, fqsq);

        UpdateScatteringTable(scatCursorS);
    }

    /// <summary>構成元素を (Z, sub) で重複排除して取り出す。</summary>
    private ScatElement[] BuildScatElements(bool electron)
    {
        var list = new List<ScatElement>();
        var seen = new HashSet<(int z, int sub)>();
        int ci = 0;
        foreach (var a in Crystal.Atoms)
        {
            int z = a.AtomicNumber;
            int sub = electron ? a.SubNumberElectron : a.SubNumberXray;
            if (z <= 0 || !seen.Add((z, sub))) continue;
            var name = string.IsNullOrEmpty(a.ElementName) ? AtomStatic.AtomicName(z) : a.ElementName;
            //list.Add(new ScatElement(name, z, sub, a.Dsf?.Biso ?? 0, scatPalette[ci++ % scatPalette.Length])); // 261105Cl 変更前
            // 261105Cl 変更: 異方性の原子は等価な等方 B (Hamilton) を使う。Biso は Iso の値なので、異方性だけ入力した原子では 0 だった
            list.Add(new ScatElement(name, z, sub, a.Dsf?.BisoEffective ?? 0, scatPalette[ci++ % scatPalette.Length]));
        }
        return [.. list];
    }

    /// <summary>各元素の f(s) / fₑ(s) 曲線を graphControl に描く。</summary>
    private void DrawScatteringCurves(bool electron, bool fqsq)
    {
        if (fqsq) // 260606Cl: X線 F(q)+S(q) モード (xraylib) は専用描画へ
        {
            DrawFqSqCurves();
            return;
        }

        //260608Cl どのモードでもタイトルを表示する (旧: GraphTitle="" で空欄だった)。元素ゼロ時もモード名は出す。
        graphControlScatteringFactor.GraphTitle = R(electron ? "Graph.Title.ScatteringFactorElectron" : "Graph.Title.ScatteringFactorXray");

        if (scatElements.Length == 0)
        {
            graphControlScatteringFactor.ClearProfile();
            return;
        }

        //260818Cl 変更: model/xrayTemari の解決と GetFactor 呼びは UpdateScatteringFactors へ移した (scatFactors)
        double sMax = electron ? scatSMaxElectron : scatSMaxXray;//260611Cl 追加: 線種別の X 軸上限
        int nPt = (int)(sMax * scatPointsPerAng);//260611Cl 追加
        var profiles = new List<Profile>(scatElements.Length);
        for (int ei = 0; ei < scatElements.Length; ei++)
        {
            var el = scatElements[ei];
            var factor = ei < scatFactors.Length ? scatFactors[ei] : null;
            if (factor == null) continue;
            var pts = new List<PointD>(nPt + 1);
            for (int i = 0; i <= nPt; i++)
            {
                //double sAng = scatSMaxAng * i / scatPoints;          // s = sinθ/λ [Å⁻¹] //260611Cl 旧
                double sAng = sMax * i / nPt;                        // s = sinθ/λ [Å⁻¹]
                double s2 = sAng * sAng * 100.0;                     // [nm⁻²] (1 Å⁻¹ = 10 nm⁻¹)
                //double y = factor(s2) * (electron ? 1.0 : 10.0);     // X線は電子単位へ ×10、電子は nm そのまま //260818Cl 旧
                double y = factor(s2);                               //260818Cl 変更: GetFactor が表示単位 (X線 electrons / 電子 nm) で返すようになった
                if (checkBoxDebyeWaller.Checked) y *= Math.Exp(-el.Biso * s2); // Debye-Waller exp(-B·s²)
                if (double.IsNaN(y)) continue;                       //260818Cl 追加: 値を持たない点は打たない (Temari の定義域外に限らず、どのモデルが NaN を返しても同じ)
                pts.Add(new PointD(sAng, y));
            }
            //profiles.Add(new Profile(pts) { Color = el.Color });//260611Cl 旧: text なし
            profiles.Add(new Profile(pts) { Color = el.Color, text = el.Name });//260611Cl 変更: 凡例ラベル用に元素名を設定
        }

        //260608Cl GraphTitle はメソッド先頭でモード別に設定済 (旧: ここで "" にしていた)
        //260607Cl AxisLabel=軸上の完全表示(単位込), Label=量名, Unit=単位(先頭スペース込)に分離
        //260607Ch resx 化 (旧: 軸/単位文字列をコード内リテラルで設定)
        graphControlScatteringFactor.AxisLabelX = R("Graph.Axis.S.AngstromInv");
        graphControlScatteringFactor.LabelX = R("Graph.Label.S");
        graphControlScatteringFactor.UnitX = R("Graph.Unit.AngstromInv");
        graphControlScatteringFactor.AxisLabelY = R(electron ? "Graph.Axis.ElectronFeNm" : "Graph.Axis.XrayFElectrons");
        graphControlScatteringFactor.LabelY = R(electron ? "Graph.Label.Fe" : "Graph.Label.F");
        graphControlScatteringFactor.UnitY = R(electron ? "Graph.Unit.Nm" : "Graph.Unit.Electrons");
        if (profiles.Count > 0)
            //graphControlScatteringFactor.AddProfiles([.. profiles], showLegend: true);//260611Cl 旧: X軸全範囲表示
            graphControlScatteringFactor.AddProfiles([.. profiles], new RectangleD(0, double.NaN, sMax / 2, double.NaN), showLegend: true, minimalX: 0, maximalX: sMax);//260611Cl 変更: X軸の上下限を 0〜sMax (X線4/電子2 Å⁻¹) に固定し、初期表示はその半分 (0-2/0-1)
        else
            graphControlScatteringFactor.ClearProfile();
    }

    /// <summary>X線 F(q)+S(q) モードの曲線を描く (xraylib)。260606Cl 追加。
    /// F(q)=Rayleigh コヒーレント形状因子 (太線, q→0 で Z→高 q で下降)、S(q)=Compton 非弾性散乱関数 (淡色, 0→Z で上昇)。
    /// 横軸 q=sinθ/λ [Å⁻¹] は f(s) と同一量。Debye-Waller は弾性 F(q) のみに掛ける。</summary>
    private void DrawFqSqCurves()
    {
        if (!Xraylib.Enabled)
        {
            graphControlScatteringFactor.ClearProfile();
            graphControlScatteringFactor.GraphTitle = R("Graph.Title.FqSqXraylibUnavailable");//260607Ch resx 化
            return;
        }

        const double sMax = scatSMaxXray;//260611Cl 追加: F(q)+S(q) は X線専用
        const int nPt = (int)(sMax * scatPointsPerAng);//260611Cl 追加
        var profiles = new List<Profile>(scatElements.Length * 2);
        foreach (var el in scatElements)
        {
            var fPts = new List<PointD>(nPt + 1);
            var sPts = new List<PointD>(nPt + 1);
            for (int i = 0; i <= nPt; i++)
            {
                //double q = scatSMaxAng * i / scatPoints; // q = sinθ/λ [Å⁻¹] (xraylib の q と同一) //260611Cl 旧
                double q = sMax * i / nPt; // q = sinθ/λ [Å⁻¹] (xraylib の q と同一)
                double f = Xraylib.FormFactorRayl(el.Z, q);
                double s = Xraylib.IncoherentSF(el.Z, q);
                if (checkBoxDebyeWaller.Checked && !double.IsNaN(f))
                    f *= Math.Exp(-el.Biso * q * q * 100.0); // Debye-Waller (弾性のみ。s²[nm⁻²]=q²·100)
                if (!double.IsNaN(f)) fPts.Add(new PointD(q, f));
                if (!double.IsNaN(s)) sPts.Add(new PointD(q, s));
            }
            if (fPts.Count > 0) profiles.Add(new Profile(fPts) { Color = el.Color, LineWidth = 1.6f, text = el.Name + " F(q)" });
            // 260717Cl: 呼び出し 1 箇所の Pale をインライン化 (白へ 50% ブレンドして S(q) を F(q) と同系の淡色に)
            var pale = Color.FromArgb((el.Color.R + 255) / 2, (el.Color.G + 255) / 2, (el.Color.B + 255) / 2);
            if (sPts.Count > 0) profiles.Add(new Profile(sPts) { Color = pale, LineWidth = 1f, text = el.Name + " S(q)" });
        }

        graphControlScatteringFactor.GraphTitle = R("Graph.Title.FqSq");//260607Ch resx 化
        graphControlScatteringFactor.AxisLabelX = R("Graph.Axis.S.AngstromInv");//260607Ch AxisLabel/Label/Unit 分離値を resx 化
        graphControlScatteringFactor.LabelX = R("Graph.Label.S");
        graphControlScatteringFactor.UnitX = R("Graph.Unit.AngstromInv");
        graphControlScatteringFactor.AxisLabelY = R("Graph.Axis.FqSqElectrons");
        graphControlScatteringFactor.LabelY = R("Graph.Label.FqSq");
        graphControlScatteringFactor.UnitY = R("Graph.Unit.Electrons");
        if (profiles.Count > 0)
            //graphControlScatteringFactor.AddProfiles([.. profiles], showLegend: true);//260611Cl 旧: X軸全範囲表示
            graphControlScatteringFactor.AddProfiles([.. profiles], new RectangleD(0, double.NaN, sMax / 2, double.NaN), showLegend: true, minimalX: 0, maximalX: sMax);//260611Cl 変更: f(s) と同じく X軸 0〜4 Å⁻¹・初期表示 0-2
        else
            graphControlScatteringFactor.ClearProfile();
    }

    //// <summary>色を白へ 50% ブレンドして淡くする (S(q) を F(q) と同系色で区別するため)。260606Cl 追加。</summary>
    //private static Color Pale(Color c) => Color.FromArgb((c.R + 255) / 2, (c.G + 255) / 2, (c.B + 255) / 2); // 260717Cl: 呼び出し 1 箇所のみのためインライン化

    /// <summary>カーソル位置 s での各元素 f(s) を線種別 MiniTable に書き出す (X線→Xray表 / 電子→Electron表)。260607Cl</summary>
    private void UpdateScatteringTable(double sAng)
    {
        var src = waveLengthControl.WaveSource;
        if (src != WaveSource.Xray && src != WaveSource.Electron) return;//260607Cl 中性子は UpdateNeutronScatteringTable が担当
        bool electron = src == WaveSource.Electron;
        var model = electron ? CurrentElectronModel() : default;//260818Cl 表示名にのみ使う (因子は scatFactors で事前解決済み)
        var modelName = model == ElectronModel.EightGaussian ? "8-Gauss" : model.ToString();
        //260819Cl 追加: X線 f(s) の出典名。⚠ ラジオのラベル (resx) と同じ綴りにする — 表と GUI で別の呼び方をしない
        var xraySourceName = electron ? null : CurrentXrayIsTemari() ? radioButtonXraySrcTemari.Text : radioButtonXraySrcWK.Text;
        double s2 = sAng * sAng * 100.0;

        var rows = new List<object[]>(scatElements.Length);
        for (int i = 0; i < scatElements.Length; i++)
        {
            var el = scatElements[i];
            var factor = i < scatFactors.Length ? scatFactors[i] : null;//260818Cl 変更: ドラッグ毎の再構築をやめ事前解決を引く
            double f = double.NaN;// 未対応 (Temari のイオン・Z=87-98 など) は NaN のまま → セルは空欄
            if (factor != null)
            {
                //f = factor(s2) * (electron ? 1.0 : 10.0);//260818Cl 旧
                f = factor(s2);                            //260818Cl 変更: GetFactor が表示単位で返す
                if (checkBoxDebyeWaller.Checked) f *= Math.Exp(-el.Biso * s2);
            }
            object fCell = double.IsNaN(f) ? null : f;
            if (electron)
                rows.Add([el.Name, el.Z, fCell, modelName]);
            else
            {
                // f′ = Fi、慣用 f″ = −Fii (Xraylib 内で符号反転済)。利用不可は NaN → 空欄。260606Cl
                //260606Cl s 非依存の f'/f'' は UpdateScatteringFactors が事前計算した scatXrayDisp を参照(ドラッグ毎の native 呼びを回避)。
                var (fp, fpp) = i < scatXrayDisp.Length ? scatXrayDisp[i] : (double.NaN, double.NaN);
                //260819Cl 出典列を追加 (電子線表の model 列と対称)。⚠ F(q)+S(q) モードでも f(s) 列は Waasmaier-Kirfel の値なので、
                //  そこでも出典は WK と出るのが正しい (CurrentXrayIsTemari が f(s) モードを条件に含んでいる)。
                rows.Add([el.Name, el.Z, fCell, double.IsNaN(fp) ? null : fp, double.IsNaN(fpp) ? null : fpp, xraySourceName]);
            }
        }
        (electron ? miniTableScatteringFactorsElectron : miniTableScatteringFactorsXray).SetRows(rows);
    }

    /// <summary>中性子: 元素別の散乱長 b と断面積 (s 非依存) を MiniTable に書き出す。260607Cl 追加。</summary>
    private void UpdateNeutronScatteringTable()
    {
        //260607Cl Z 重複排除は Attenuation 中性子表と同じ AggregateElements() を共用 (旧: 独自 HashSet ループ)
        miniTableScatteringFactorsNeutron.SetRows(AggregateElements().OrderBy(x => x.z).Select(x =>
        {
            double b = NeutronB(x.z), sc = AtomStatic.NeutronCoherentCrossSection(x.z), si = AtomStatic.NeutronIncoherentCrossSection(x.z);
            return new object[] { AtomStatic.AtomicName(x.z),
                double.IsNaN(b) ? null : (object)b,
                double.IsNaN(sc) ? null : (object)sc,
                double.IsNaN(si) ? null : (object)si };
        }).ToList());
    }

    /// <summary>中性子: 散乱長は s/角度/エネルギーに依存しないため曲線は描かずメッセージのみ。260607Cl 追加。</summary>
    private void DrawNeutronScatteringInfo()
    {
        graphControlScatteringFactor.ClearProfile();
        graphControlScatteringFactor.GraphTitle = R("Graph.Title.NeutronScatteringNoGraph");//260607Ch resx 化
        graphControlScatteringFactor.AxisLabelX = graphControlScatteringFactor.AxisLabelY = "";//グラフ無し状態は軸ラベル/単位を空に
        graphControlScatteringFactor.LabelX = graphControlScatteringFactor.LabelY = "";
        graphControlScatteringFactor.UnitX = graphControlScatteringFactor.UnitY = "";
        graphControlScatteringFactor.VerticalLines = [];
    }

    /// <summary>hkl を簡潔表記する (負指数はオーバーライン)。260607Cl 追加。</summary>
    private static string HklLabel(int h, int k, int l)
    {
        static string D(int v) => v < 0 ? (-v).ToString() + "̅" : v.ToString();//負はオーバーライン(U+0305)
        return D(h) + D(k) + D(l);
    }

    /// <summary>原子散乱因子 Factor(s²[nm⁻²]) を返す (なければ null)。ES 型名に依存しないよう var で受ける。
    /// <para>260818Cl 変更: 戻り値を<b>表示単位</b>に統一した (X線 = electrons、電子線 = nm)。旧実装は ES の内部規約
    /// (electrons × 0.1) をそのまま返し、呼び出し側 2 箇所が ×10 して戻していた。Temari は electrons を直接返すので、
    /// 同じ関数の中に 2 つの単位規約が同居することになり事故の元だった。→ ×10 はこの関数の WK 分岐 1 箇所だけに閉じ込める。</para>
    /// <para>⚠ Temari は<b>中性原子 Z=1-86 のみ</b>。イオン (Valence≠0) と未収録 Z では null を返す。中性値で代用したり
    /// Peng 型の Mott-Bethe 単極子を足したりしてはいけない (Temari が「イオンは導出できない」と明記している)。</para></summary>
    //private static Func<double, double> GetFactor(int z, int sub, bool electron, ElectronModel model)//260818Cl 旧シグネチャ
    private static Func<double, double> GetFactor(int z, int sub, bool electron, ElectronModel model, bool xrayTemari = false)
    {
        try
        {
            if (!electron)
            {
                // 261230Cl 変更前
                //var a = AtomStatic.XrayScatteringWK;
                //if (z >= a.Length || a[z] == null || sub >= a[z].Length || a[z][sub] == null) return null;
                if (AtomStatic.XrayScatteringWK.ElementAtOrDefault(z)?.ElementAtOrDefault(sub) is not { } wk) return null; // 261230Cl 変更
                //260818Cl 追加: X線 f(s) の出典が Temari のとき。f_x は electrons なので換算不要
                if (xrayTemari)
                    //return a[z][sub].Valence != 0 ? null : TemariFactorOrNull(z, electron: false); // 261230Cl 変更前
                    return wk.Valence != 0 ? null : TemariFactorOrNull(z, electron: false); // 261230Cl 変更
                //return z < a.Length && a[z] != null && sub < a[z].Length ? a[z][sub]?.Factor : null;//260818Cl 旧: ES 規約 (electrons×0.1) のまま返していた
                //var wk = a[z][sub]; // 261230Cl 変更前
                return s2 => wk.Factor(s2) * 10.0;// ES は electrons×0.1 を返すのでここで electrons へ戻す
            }
            switch (model)
            {
                case ElectronModel.Temari:
                    //260818Cl 追加: Temari の f_e は [Å] かつ γ 非含有 (Peng と同じ規約) → nm へ ×0.1 するだけ。γ はここで掛けない
                    //  ⚠ 表に無い (z, sub) は「中性と見なす」のではなく **未対応として null** にする (fail-closed)。
                    //     イオンへ中性値を出すのが最も避けたい誤りで、X 線側 (上の Valence 判定) も同じ向きに倒してある。
                    // 261230Cl 変更前
                    //var pTem = AtomStatic.ElectronScatteringPeng;
                    //if (z >= pTem.Length || pTem[z] == null || sub >= pTem[z].Length || pTem[z][sub] == null) return null;
                    //return pTem[z][sub].Valence != 0 ? null : TemariFactorOrNull(z, electron: true);
                    return AtomStatic.ElectronScatteringPeng.ElementAtOrDefault(z)?.ElementAtOrDefault(sub) is { Valence: 0 } ? TemariFactorOrNull(z, electron: true) : null; // 261230Cl 変更
                case ElectronModel.Kirkland:
                case ElectronModel.EightGaussian: // 261105Cl 追加 (監査 J12): イオンの判定を Kirkland と共有するため case を並べた
                    // 261105Cl 追加 (監査 J12): Kirkland・8-Gauss は中性原子の表しかない。以前はイオンにも中性原子の値をそのまま出していた (注記なし)。
                    //  イオン (Peng の表で Valence≠0) は Temari と同じく空欄 (null = 曲線なし・表は空欄) にする。
                    //  sub (電子線の副番号) が 0 なら中性。0 でないのに Peng の表に無い組は、Temari と同じく未対応として空欄 (fail-closed)
                    // 261230Cl 変更前
                    //var pIon = AtomStatic.ElectronScatteringPeng; // 261105Cl
                    //if (sub != 0 && (z >= pIon.Length || pIon[z] == null || sub >= pIon[z].Length || pIon[z][sub] == null || pIon[z][sub].Valence != 0)) return null; // 261105Cl
                    if (sub != 0 && AtomStatic.ElectronScatteringPeng.ElementAtOrDefault(z)?.ElementAtOrDefault(sub) is not { Valence: 0 }) return null; // 261230Cl 変更
                    if (model == ElectronModel.Kirkland) // 261105Cl
                    {
                        var k = AtomStatic.ElectronScatteringKirkland;//260606Cl 綴り修正 Kirkrand→Kirkland
                        return z < k.Length ? k[z]?.Factor : null;
                    }
                    //case ElectronModel.EightGaussian: // 261105Cl 上へ移動
                    var g = AtomStatic.ElectronScatteringEightGaussian;
                    return z < g.Length ? g[z]?.Factor : null;
                default:
                    //260613Cl Phase1 honest 化: 電子線 Peng のイオン (Valence≠0) は Mott-Bethe 単極子 (AtomStatic.MottBetheMonopoleCoefficient·ΔZ/s² [nm]) を弾性因子に加算して表示する。
                    //  これは「割当イオンの参照物理曲線」で、動力学計算の ElasticIonModel トグルや単位胞電荷中性には依存しない (BetheMethod.getU は別途トグル/Σq でゲートする)。
                    //  s2==0 (g=0) はラムダ側の s2>0 ガードで単極子を評価しない (発散回避)。8-Gauss/Kirkland/X線/中性子には加算しない (Peng イオンパラメータ化に固有の項のため)。詳細: .project-guidance/ReciPro/ReciPro_イオン電子散乱因子.md
                    // 261230Cl 変更前
                    //var p = AtomStatic.ElectronScatteringPeng;
                    //if (z >= p.Length || p[z] == null || sub >= p[z].Length || p[z][sub] == null) return null;
                    //var esPeng = p[z][sub];
                    if (AtomStatic.ElectronScatteringPeng.ElementAtOrDefault(z)?.ElementAtOrDefault(sub) is not { } esPeng) return null; // 261230Cl 変更
                    int valence = esPeng.Valence;//正味電荷 ΔZ (符号付き; "Si4+"→+4, "O2-"→−2)
                    //return z < p.Length && p[z] != null && sub < p[z].Length ? p[z][sub]?.Factor : null;//260613Cl 旧: 有限部分のみ
                    return valence == 0 ? esPeng.Factor : (s2 => esPeng.Factor(s2) + (s2 > 0 ? AtomStatic.MottBetheMonopoleCoefficient * valence / s2 : 0));
            }
        }
        catch { return null; }
    }

    /// <summary>Temari の f_x [electrons] / f_e [nm] を s²[nm⁻²] 引数のラムダで返す (未収録 Z なら null)。260818Cl 追加。
    /// <para>s[Å⁻¹] = √(s²[nm⁻²]) × 0.1。定義域 (0 ≤ s ≤ 6 Å⁻¹) の外は<b>例外にせず NaN</b> を返す —
    /// API 側 (AtomStatic) は契約どおり外挿もクランプもせず例外を投げるが、GUI はそれで落ちてはいけないので
    /// ここで受けて空欄にする。現在の描画範囲は X線 4 / 電子 2 Å⁻¹ なので通常は起きない。</para>
    /// <para>⚠ 判定を <c>s > sMax</c> でなく <c>!(s &lt;= sMax)</c> と書いてあるのは意図的。
    /// s が NaN のとき前者は false になり <c>Fx/Fe</c> の Guard が<b>例外を投げてしまう</b> —
    /// しかもこの例外は GetFactor の try/catch (ラムダ<b>生成</b>のみを包む) の外、描画ループの中で起きる。</para></summary>
    private static Func<double, double> TemariFactorOrNull(int z, bool electron)
    {
        var t = AtomStatic.TemariScattering(z);// Z = 87-98 は未収録 → null
        if (t == null) return null;
        //260818Cl electron 分岐はラムダの外で 1 回だけ解決する (旧: 2 本のラムダが sqrt とドメイン判定を重複して持っていた)
        Func<double, double> f = electron ? s => t.Fe(s) * 0.1 : t.Fx;// [Å] → [nm] / [electrons] のまま
        return s2 => { double s = Math.Sqrt(s2) * 0.1; return !(s <= AtomStatic.TemariSMaxAngstromInv) ? double.NaN : f(s); };
    }

    #endregion

    #region Attenuations & Transport タブ (X線減衰・屈折率 / 電子輸送 / 中性子断面積) 260606Cl 追加
    // GUI コントロールは Designer.cs 定義。線種(ビーム)別に列ヘッダが異なる元素別表は miniTableAttenEdges/Electron/Neutron を
    // FlowLayoutPanel(flowLayoutPanel9)に置き Visible で切替 (ヘッダをデザイナ固定列にして resx 翻訳可能にするため)。 (261230Cl 訂正)
    // スカラ表(Quantity/Value)はヘッダ非表示 + コード SetColumns。

    //private const double ClassicalElectronRadiusCm = 2.8179403262e-13; // r_e [cm] // 270102Cl 変更前 (XrayAttenuation へ)
    private MonteCarlo attenMc;                       // 電子輸送用 (物性タプルでキャッシュ)
    //旧: private (double z, double a, double rho, double nv)? attenMcKey; // 260921Cl 手前
    private (double z, double a, double rho, double nv, double jEv)? attenMcKey;//260606Cl nv もキャッシュキーに含める //260921Cl J を追加

    /// <summary>構成元素を (Z, 単位胞内原子数合計) で集約 (Multiplicity×Occ)。260606Cl 追加。
    /// 260612Cl サイト多重度を乗算 (旧: Occ のみ集計→多重度が元素間で異なる結晶で組成が歪み、GeO2 の透過率が GeO 相当になるバグ)。</summary>
    private (int z, double occ)[] AggregateElements() => XrayAttenuation.Elements(Crystal); // 270102Cl 変更: 核へ移した。下は変更前
    /*{
        var d = new Dictionary<int, double>();
        foreach (var a in Crystal.Atoms)
        {
            int z = a.AtomicNumber;
            if (z < 1 || z > 99) continue;
            //d[z] = d.TryGetValue(z, out var v) ? v + a.Occ : a.Occ;
            //d[z] = d.TryGetValue(z, out var v) ? v + a.Multiplicity * a.Occ : a.Multiplicity * a.Occ;//260612Cl Crystal.GetFormulaAndDensity と同じ重み // 261230Cl 変更前
            d[z] = d.GetValueOrDefault(z) + a.Multiplicity * a.Occ;//260612Cl Crystal.GetFormulaAndDensity と同じ重み // 261230Cl 変更
        }
        return d.Select(kv => (kv.Key, kv.Value)).ToArray();
    }*/

    /// <summary>値+単位を整形 (NaN/Inf は "N/A")。260606Cl 追加。</summary>
    private static string Q(double v, string unit, string fmt = "g4")
        //=> double.IsNaN(v) || double.IsInfinity(v) ? "N/A" : $"{v.ToString(fmt)} {unit}".TrimEnd(); // 261230Cl 変更前
        => double.IsFinite(v) ? $"{v.ToString(fmt)} {unit}".TrimEnd() : "N/A"; // 261230Cl 変更

    /// <summary>長さ [cm] を桁に応じ自動スケールして整形。260606Cl 追加。</summary>
    private static string QLen(double cm)
    // 261230Cl 変更前
    //{
    //    if (double.IsNaN(cm) || double.IsInfinity(cm)) return "N/A";
    //    double a = Math.Abs(cm);
    //    if (a < 1e-4) return $"{cm * 1e7:g4} nm";
    //    if (a < 1e-1) return $"{cm * 1e4:g4} µm";
    //    if (a < 1e2) return $"{cm * 1e1:g4} mm";
    //    return $"{cm * 1e-2:g4} m";
    //}
        => !double.IsFinite(cm) ? "N/A" : Math.Abs(cm) switch // 261230Cl 変更
        {
            < 1e-4 => $"{cm * 1e7:g4} nm",
            < 1e-1 => $"{cm * 1e4:g4} µm",
            < 1e2 => $"{cm * 1e1:g4} mm",
            _ => $"{cm * 1e-2:g4} m",
        };

    /// <summary>デザイナ定義列の表示属性 (整列/書式/AutoSize/非ソート) をコードで設定 (ヘッダ文字は resx)。260606Cl 追加。</summary>
    private static void ConfigCol(DataGridViewColumn c, DataGridViewContentAlignment align, string fmt = null, bool fill = false)
    {
        c.DefaultCellStyle.Alignment = align;
        if (fmt != null) c.DefaultCellStyle.Format = fmt;
        c.AutoSizeMode = fill ? DataGridViewAutoSizeColumnMode.Fill : DataGridViewAutoSizeColumnMode.AllCells;
        c.SortMode = DataGridViewColumnSortMode.NotSortable;
    }

    /// <summary>Attenuation タブの列設定など (Load から。イベントは Designer で登録)。260606Cl 追加。(261230Cl 訂正)</summary>
    private void InitializeAttenuationTab()
    {
        //260607Cl numericBoxAttenThickness.ValueChanged / tabControl.SelectedIndexChanged / 係数ラジオ CheckedChanged はデザイナ登録へ移動
        if (!radioButtonAttenMassMu.Checked && !radioButtonAttenLinMu.Checked && !radioButtonAttenTrans.Checked) radioButtonAttenMassMu.Checked = true;

        // 260608Ch 固定 tooltip は Designer の resources.GetString(...) と FormBeamInteraction*.resx に集約。

        // スカラ表: ヘッダ非表示 (Quantity/Value は自明) + コード列 + 縦スクロール許可
        foreach (var t in new[] { miniTableAttenScalars, miniTableFluorScalars })
        {
            t.ColumnHeadersVisible = false;
            t.AllowVerticalScroll = true;
            t.SetColumns(new MiniTable.Col("Quantity", Fill: true), new MiniTable.Col("Value", DataGridViewContentAlignment.MiddleRight));
        }

        // デザイナ定義列の整列/書式 (ヘッダ翻訳は resx)
        var R = DataGridViewContentAlignment.MiddleRight;
        var C = DataGridViewContentAlignment.MiddleCenter;
        ConfigCol(colEdgeElem, default, fill: true); ConfigCol(colEdgeZ, R, "0"); ConfigCol(colEdgeEdge, C); ConfigCol(colEdgeKeV, R, "g4"); ConfigCol(colEdgeJump, R, "g3");
        ConfigCol(colElecElem, default, fill: true); ConfigCol(colElecZ, R, "0"); ConfigCol(colElecAt, R, "g3"); ConfigCol(colElecA, R, "g4");
        // 260608Ch colElecA.ToolTipText は resx の colElecA.ToolTipText に集約。
        ConfigCol(colNeutElem, default, fill: true); ConfigCol(colNeutBcoh, R, "g4"); ConfigCol(colNeutScoh, R, "g4"); ConfigCol(colNeutAt, R, "g3");

        // 260606Cl 行数の多い元素別表 (元素数×行。Edges は最大 2×元素数) は縦スクロール許可 → 多元素結晶でもクリップしない
        foreach (var t in new[] { miniTableAttenEdges, miniTableAttenElectron, miniTableAttenNeutron })
            t.AllowVerticalScroll = true;
    }

    /// <summary>ビーム種に応じて Attenuation タブを更新する。260606Cl 追加。</summary>
    private void UpdateAttenuation()
    {
        if (!IsHandleCreated || !Visible || Crystal == null || graphControlAtten == null) return;
        if (tabControl.SelectedTab != tabPageAttenuations) return; // 非表示タブは計算しない

        var src = waveLengthControl.WaveSource;
        miniTableAttenEdges.Visible = src == WaveSource.Xray;
        miniTableAttenElectron.Visible = src == WaveSource.Electron;
        miniTableAttenNeutron.Visible = src == WaveSource.Neutron;
        flowLayoutPanelAttenCoeff.Visible = src == WaveSource.Xray;//260607Cl 係数モードラジオは X線時のみ
        flowLayoutPanelElecQuantity.Visible = src == WaveSource.Electron;//260607Cl 電子量セレクタ(ラジオ群)は電子時のみ

        var els = AggregateElements();
        double totalOcc = els.Sum(x => x.occ);
        // if (els.Length == 0 || totalOcc <= 0 || !(Crystal.Density > 0)) // 退化入力ガード // 270102Cl 変更前
        if (els.Length == 0 || totalOcc <= 0 || !(Crystal.Density > 0) || !double.IsFinite(Crystal.Density)) // 270102Cl 変更: 格子の長さが 0 の結晶では密度が無限大になる
        {
            graphControlAtten.VerticalLines = [];
            graphControlAtten.ClearProfile();
            miniTableAttenScalars.ClearRows(); miniTableAttenEdges.ClearRows(); miniTableAttenElectron.ClearRows(); miniTableAttenNeutron.ClearRows();
            return;
        }

        switch (src)
        {
            case WaveSource.Xray: UpdateAttenuationXray(els); break;
            case WaveSource.Electron: UpdateAttenuationElectron(els, totalOcc); break;
            case WaveSource.Neutron: UpdateAttenuationNeutron(els, totalOcc); break;
            default:
                graphControlAtten.VerticalLines = [];
                graphControlAtten.ClearProfile();
                miniTableAttenScalars.ClearRows();
                break;
        }
    }

    // ---- X線: 質量減衰 + 屈折率 + 吸収端 ----
    private void UpdateAttenuationXray((int z, double occ)[] els)
    {
        double e = waveLengthControl.Energy;          // 光子エネルギー [keV]
        double totalMass = els.Sum(x => x.occ * AtomStatic.AtomicWeight(x.z));
        bool xrl = Xraylib.Enabled;
        // 270102Cl 変更: 計算は核の XrayAttenuation へ移した (マクロの Crystal.GetXrayAttenuation と共通)。下は変更前
        //double rho = Crystal.Density;                  // [g/cm³]
        //double lambdaCm = waveLengthControl.WaveLength * 1e-7; // nm → cm

        //double muRhoTot = 0, muEnRho = 0;
        //foreach (var (z, occ) in els)
        //{
        //    double w = occ * AtomStatic.AtomicWeight(z) / totalMass;
        //    if (xrl) { muRhoTot += w * Xraylib.MassAttenuationTotal(z, e); muEnRho += w * Xraylib.MassEnergyAbsorption(z, e); }
        //    else muRhoTot += w * AtomStatic.MassAbsorption(e, z); // 光電のみ (fallback)
        //}
        //double muLin = muRhoTot * rho;                 // [1/cm]
        //double tCm = numericBoxAttenThickness.Value * 1e-4;   // µm → cm

        //// 屈折率 δ, β, θc, SLD。f'/f'' は xraylib 必須・一部 NaN なら吸収側不明 → N/A。
        //bool dispNa = !xrl;
        //double sumReal = 0, sumImag = 0;
        //foreach (var (z, occ) in els)
        //{
        //    double n = rho * UniversalConstants.A * occ / totalMass; // atoms/cm³
        //    double fp = xrl ? Xraylib.Fprime(z, e) : 0, fpp = xrl ? Xraylib.Fdoubleprime(z, e) : 0;
        //    if (xrl && (double.IsNaN(fp) || double.IsNaN(fpp))) dispNa = true;
        //    sumReal += n * (z + (double.IsNaN(fp) ? 0 : fp));
        //    sumImag += n * (double.IsNaN(fpp) ? 0 : fpp);
        //}
        //double pref = ClassicalElectronRadiusCm * lambdaCm * lambdaCm / (2 * Math.PI);
        //double delta = pref * sumReal, beta = pref * sumImag;
        //double thetaC = delta > 0 ? Math.Sqrt(2 * delta) : double.NaN; // [rad]
        //double sldReal = ClassicalElectronRadiusCm * sumReal * 1e-16;  // cm⁻² → Å⁻²
        var x = new XrayAttenuation(Crystal, e);
        double tCm = numericBoxAttenThickness.Value * 1e-4;   // µm → cm

        miniTableAttenScalars.SetRows(  //260608Cl スカラ行ラベルを Loc() 化 (記号・固有名・確立略語 SLD/HVL は据置)
        [
            [Loc("µ/ρ (total)", "µ/ρ (全)"), Q(x.MassAttenuation, "cm²/g")],
            [Loc("µ (linear)", "µ (線)"), Q(x.LinearAttenuation, "cm⁻¹")],
            [Loc("Attenuation length", "減衰長"), QLen(x.AttenuationLengthInUM * 1e-4)],
            ["HVL", QLen(Math.Log(2) / x.LinearAttenuation)],
            [Loc("Transmission", "透過率") + $" (t={numericBoxAttenThickness.Value:g4} µm)", Q(Math.Exp(-x.LinearAttenuation * tCm) * 100, "%", "g4")],
            ["µ_en/ρ", Q(x.MassEnergyAbsorption, "cm²/g")],
            ["δ (1−n)", Q(x.Delta, "", "g4")],
            ["β", Q(x.Beta, "", "g4")],
            [Loc("θc (critical)", "θc (臨界角)"), Q(x.CriticalAngleInDeg * Math.PI / 180 * 1e3, "mrad")],
            [Loc("X-ray SLD (Re)", "X線 SLD (実部)"), Q(x.ScatteringLengthDensity, "10⁻⁶Å⁻²", "g4")],
            [Loc("source", "出典"), xrl ? "xraylib" : "internal (photo)"],
        ]);

        // 吸収端 (K/L3): xrl 有効時はエネルギーも xraylib から (ジャンプ比と整合)
        var edges = new[] { (Xraylib.XrlShell.K, XrayLineEdge.K, "K"), (Xraylib.XrlShell.L3, XrayLineEdge.L3, "L3") };
        var rows = new List<object[]>();
        foreach (var (z, _) in els.OrderBy(x => x.z))
            foreach (var (shell, edge, name) in edges)
            {
                double ee = xrl ? Xraylib.EdgeEnergyKeV(z, shell) : AtomStatic.CharacteristicXrayEnergy(z, edge);
                if (double.IsNaN(ee) || ee <= 0) continue;
                double jf = xrl ? Xraylib.EdgeJumpFactor(z, shell) : AtomStatic.AbsorptionJumpRatio(z, edge);//260606Cl xraylib 無効時は内蔵 FFAST テーブルからジャンプ比をフォールバック(未収載は NaN→空欄)
                rows.Add([AtomStatic.AtomicName(z), z, name, ee, double.IsNaN(jf) ? (object)null : jf]);
            }
        miniTableAttenEdges.SetRows(rows);

        DrawXrayAttenuationGraph(els, totalMass, e);
    }

    /// <summary>260717Cl 追加 (/simplify): 反射表の再構築前に bindingSource を解除して表をクリアする共通足場
    /// (SetSortedPlanes / numericBoxH_min_ValueChanged で 5 行が重複していた)。返り値は復元用の旧 DataMember。</summary>
    private string DetachScatteringGrid()
    {
        var dataMember = bindingSourceScatteringFactor.DataMember;
        dataGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        dataGridView.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        bindingSourceScatteringFactor.DataMember = "";
        dataSet.DataTableScatteringFactor.Clear();
        return dataMember;
    }

    //// <summary>X線係数モードラジオの状態 (0:µ/ρ質量 1:µ線 2:透過率)。260607Cl 追加。</summary>
    //private int AttenCoeffMode() => radioButtonAttenLinMu.Checked ? 1 : radioButtonAttenTrans.Checked ? 2 : 0; // 260717Cl: 呼び出し 1 箇所のみのためインライン化

    /// <summary>X線係数モード / 電子物性量ラジオ共通の変更ハンドラ (解除側は無視)。260607Cl 追加。
    /// 260717Cl 統合 (旧: attenCoeff_OptionChanged / elecQuantity_OptionChanged): バイト同一の 2 ハンドラを 1 本化し、
    /// Designer 側 9 箇所の配線を本ハンドラへ付け替え。</summary>
    private void attenuationOption_CheckedChanged(object sender, EventArgs e)
    {
        if (sender is RadioButton { Checked: false }) return;
        UpdateAttenuation();
    }

    //260607Cl ラムダをデザイナ登録可能な名前付きハンドラへ (Form 全体でイベントはデザイナ登録に統一)
    private void numericBoxAttenThickness_ValueChanged(object sender, EventArgs e) => UpdateAttenuation();
    private void tabControl_SelectedIndexChanged(object sender, EventArgs e) => UpdateAllTabs(); // 散乱タブも含めタブ切替で更新 (各 Update は非選択タブを自己 return)

    private void DrawXrayAttenuationGraph((int z, double occ)[] els, double totalMass, double currentE)
    {
        const double eMin = 1, eMax = 60;
        const int n = 300;
        bool xrl = Xraylib.Enabled;
        int mode = radioButtonAttenLinMu.Checked ? 1 : radioButtonAttenTrans.Checked ? 2 : 0; //260607Cl 0:µ/ρ 1:µ 2:透過率 (260717Cl: 呼び出し 1 箇所の AttenCoeffMode をインライン化)
        double rho = Crystal.Density;                // [g/cm³]
        double tCm = numericBoxAttenThickness.Value * 1e-4; // µm → cm (透過率用)
        double scale = mode == 1 ? rho : 1.0;        // 線吸収係数 µ = (µ/ρ)·ρ
        var pTot = new List<PointD>(n + 1);
        var pPho = new List<PointD>(n + 1);
        var pRay = new List<PointD>(n + 1);
        var pCom = new List<PointD>(n + 1);
        var pTrans = new List<PointD>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            double e = eMin * Math.Pow(eMax / eMin, (double)i / n); // log 等間隔
            double t = 0, p = 0, r = 0, c = 0;
            foreach (var (z, occ) in els)
            {
                double w = occ * AtomStatic.AtomicWeight(z) / totalMass;
                if (xrl)
                {
                    t += w * Xraylib.MassAttenuationTotal(z, e);
                    p += w * Xraylib.MassAttenuationPhoto(z, e);
                    r += w * Xraylib.MassAttenuationRayleigh(z, e);
                    c += w * Xraylib.MassAttenuationCompton(z, e);
                }
                else
                    t += w * AtomStatic.MassAbsorption(e, z);
            }
            if (mode == 2)//260607Cl 透過率 T = exp(−µt)·100 (total のみ)
            {
                if (t > 0) pTrans.Add(new PointD(e, Math.Exp(-t * rho * tCm) * 100));
            }
            else
            {
                if (t > 0) pTot.Add(new PointD(e, t * scale));
                if (xrl)
                {
                    if (p > 0) pPho.Add(new PointD(e, p * scale));
                    if (r > 0) pRay.Add(new PointD(e, r * scale));
                    if (c > 0) pCom.Add(new PointD(e, c * scale));
                }
            }
        }
        //260607Ch resx 化 (旧: graphControlAtten.AxisLabelX = "E (keV)"; graphControlAtten.LabelX = "E:"; graphControlAtten.UnitX = " keV")
        graphControlAtten.AxisLabelX = R("Graph.Axis.EKeV"); graphControlAtten.LabelX = R("Graph.Label.E"); graphControlAtten.UnitX = R("Graph.Unit.KeV");

        List<Profile> profiles;
        if (mode == 2)//透過率モード
        {
            graphControlAtten.YLog = false;
            graphControlAtten.AxisLabelY = R("Graph.Axis.TransmissionPercent"); graphControlAtten.LabelY = R("Graph.Label.Transmission"); graphControlAtten.UnitY = R("Graph.Unit.Percent");//260607Ch resx 化
            graphControlAtten.GraphTitle = string.Format(System.Globalization.CultureInfo.CurrentCulture, R("Graph.Title.TransmissionThroughThickness"), numericBoxAttenThickness.Value);//260607Ch resx 書式文字列化
            profiles = [new Profile(pTrans) { Color = Color.Black, LineWidth = 1.8f, text = "transmission" }];
        }
        else//260608Cl µ(mode1) と µ/ρ(mode0,既定) は Y軸ラベル・タイトルのみ異なりプロファイル構成は同一 → 1分岐に統合 (旧: mode==1/else で同じ4プロファイルを二重定義)
        {
            bool lin = mode == 1;// 線吸収係数 µ か 質量吸収係数 µ/ρ か
            graphControlAtten.YLog = true;
            graphControlAtten.AxisLabelY = R(lin ? "Graph.Axis.MuCmInv" : "Graph.Axis.MuRhoCm2G");
            graphControlAtten.LabelY = R(lin ? "Graph.Label.Mu" : "Graph.Label.MuRho");
            graphControlAtten.UnitY = R(lin ? "Graph.Unit.CmInv" : "Graph.Unit.Cm2G");
            graphControlAtten.GraphTitle = R(lin ? (xrl ? "Graph.Title.MuTotal" : "Graph.Title.MuPhotoInternal")
                                          : (xrl ? "Graph.Title.MuRhoTotal" : "Graph.Title.MuRhoPhotoInternal"));
            profiles = [new(pTot) { Color = Color.Black, LineWidth = 1.8f, text = "total" }];
            if (pPho.Count > 0) profiles.Add(new Profile(pPho) { Color = Color.FromArgb(0xd6, 0x27, 0x28), text = "photo" });
            if (pRay.Count > 0) profiles.Add(new Profile(pRay) { Color = Color.FromArgb(0x2c, 0xa0, 0x2c), text = "Rayleigh" });
            if (pCom.Count > 0) profiles.Add(new Profile(pCom) { Color = Color.FromArgb(0x1f, 0x77, 0xb4), text = "Compton" });
        }
        // 261105Cl 追加 (監査 J5): 横軸は 1〜60 keV の固定で、範囲の外のエネルギーでは縦線の印が曲線と交わらない。範囲の外ならグラフの題に書く
        if (currentE < eMin || currentE > eMax) // 261105Cl
            graphControlAtten.GraphTitle += string.Format(System.Globalization.CultureInfo.CurrentCulture, Loc(" (current {0} keV is out of range)", " (現在の {0} keV は範囲外)"), currentE.ToString("g4", System.Globalization.CultureInfo.CurrentCulture)); // 261105Cl

        //260608Cl 縦線は現在エネルギーの1本のみ表示 (交点マーカー値の読取りを1本に集約)。AddProfiles より前に設定し内部 Draw() で一括描画。
        //          旧: 現在エネルギーに加えて各元素の吸収端(K/L3)も縦線で描いていた → 1本に変更
        //var vlines = new List<PointD> { new(currentE, double.NaN) };
        //foreach (var (z, _) in els)
        //    foreach (var edge in new[] { XrayLineEdge.K, XrayLineEdge.L3 })
        //    {
        //        double ee = AtomStatic.CharacteristicXrayEnergy(z, edge);
        //        if (!double.IsNaN(ee) && ee > eMin && ee < eMax) vlines.Add(new PointD(ee, double.NaN));
        //    }
        //graphControlAtten.VerticalLines = [.. vlines];
        graphControlAtten.VerticalLines = [new PointD(currentE, double.NaN)];
        //graphControlAtten.AddProfiles([.. profiles], showLegend: mode != 2);//260611Cl 旧: 上限がデータ最大+1% (60.59) だった
        graphControlAtten.AddProfiles([.. profiles], showLegend: mode != 2, maximalX: eMax);//260611Cl 変更: µ/µρ モードは total/photo/Rayleigh/Compton の凡例を曲線色で表示 (透過率は1本で自明なので非表示)。X軸上限はきっちり 60 keV (下限 0 は FixLowerXToZero)
    }

    // ---- 電子: 弾性断面積 / MFP / dE·ds / IMFP / 飛程 ----
    private void UpdateAttenuationElectron((int z, double occ)[] els, double totalOcc)
    {
        double kev = waveLengthControl.Energy;
        //260921Cl 変更: Z/A/Nv/J を MonteCarlo.GetMeanAtomicParameters の 1 箇所から取る。
        //  旧は avgZ/avgA が原子数平均なのに Nv だけ質量重みで、TPP-2M の U = Nv·ρ/A が化合物で狂っていた
        //  (Cu₂(OH)₃Cl で 1.63 倍、Mg(OH)₂ で 1.30 倍。単体元素では一致するので露見しなかった)。
        //  ⚠ avgZ / avgA の値は変わらない (els は Multiplicity×Occ 重み = GetMeanAtomicParameters と同じ規約)。
        //double avgZ = els.Sum(x => x.occ * x.z) / totalOcc;
        //double avgA = els.Sum(x => x.occ * AtomStatic.AtomicWeight(x.z)) / totalOcc;
        //double nv = MonteCarlo.EstimateAverageValenceElectronCount(els.Select(x => (x.z, x.occ * AtomStatic.AtomicWeight(x.z))));//260606Cl 質量重み平均価電子数 Nv(plasma E/IMFP の TPP-2M 精度向上。旧: avgZ 単一推定)
        var (avgZ, avgA, nv, meanJEv) = MonteCarlo.GetMeanAtomicParameters(Crystal.Atoms);//260921Cl
        double rho = Crystal.Density;

        var mc = GetAttenMonteCarlo(avgZ, avgA, rho, nv, meanJEv);
        var (_, sigma, mfp, dEds) = mc.GetParameters(kev);
        double imfpA = mc.GetInelasticMeanFreePathAngstrom(kev * 1000); // keV → eV
        double lambdaNm = UniversalConstants.Convert.EnergyToElectronWaveLength(kev);
        double rangeKO = 0.0276 * avgA * Math.Pow(kev, 1.67) / (Math.Pow(avgZ, 0.89) * rho); // Kanaya-Okayama [µm]

        miniTableAttenScalars.SetRows(  //260608Cl ラベルを Loc() 化 (ラジオ訳 弾性MFP/非弾性MFP/飛程CSDA と整合)
        [
            [Loc("λ (electron)", "λ (電子)"), Q(lambdaNm * 1000, "pm")],
            [Loc("σ elastic", "弾性散乱断面積 σ"), Q(sigma, "nm²")],
            [Loc("Elastic MFP", "弾性MFP"), Q(mfp, "nm")],
            [Loc("|dE/ds| (loss)", "|dE/ds| (損失)"), Q(Math.Abs(dEds), "keV/nm")], // (260611Ch)
            [Loc("IMFP", "非弾性MFP"), Q(imfpA / 10, "nm")],
            [Loc("Plasma E", "プラズマ E"), mc.PlasmaEnergyEv > 0 ? Q(mc.PlasmaEnergyEv, "eV") : "N/A"],
            [Loc("J (mean exc.)", "J (平均励起)"), mc.J > 0 ? Q(mc.J, "eV") : "N/A"],
            [Loc("Range (Kanaya-Okayama)", "飛程 (Kanaya-Okayama)"), Q(rangeKO, "µm")],
            [Loc("Range (CSDA path)", "飛程 (CSDA経路)"), Q(mc.GetCsdaRangeMicron(kev), "µm")],//260606Cl 追加: 阻止能を ∫dE/|dE/ds| 積分した経路長。KO(後方散乱込みの侵入深さ近似)とは別物
            [Loc("mean Z, A", "平均 Z, A"), $"{avgZ:g4}, {avgA:g4}"],
        ]);

        //260606Cl 4列目を A(原子量)→ 元素別弾性断面積 σ_el[nm²] に変更 (§6.5)。NaN は null=空欄 (§11)。NIST範囲外(>36keV)は MonteCarlo 側で Rutherford 近似
        miniTableAttenElectron.SetRows(els.OrderBy(x => x.z)
            .Select(x =>
            {
                double sigma = MonteCarlo.ElasticCrossSectionNm2(x.z, kev);
                return new object[] { AtomStatic.AtomicName(x.z), x.z, x.occ / totalOcc * 100, double.IsNaN(sigma) ? null : (object)sigma };
            }).ToList());

        DrawElectronTransportGraph(mc, kev);
    }

    /// <summary>物性タプル (avgZ,avgA,ρ,Nv,J) でキャッシュした MonteCarlo (固定 30keV 構築・混合系 atoms 渡し)。260606Cl 追加。(261230Cl 訂正)</summary>
    //旧: private MonteCarlo GetAttenMonteCarlo(double avgZ, double avgA, double rho, double valenceElectronCount) // 260921Cl 手前
    private MonteCarlo GetAttenMonteCarlo(double avgZ, double avgA, double rho, double valenceElectronCount, double meanIonizationPotentialEv)//260606Cl valenceElectronCount 追加 //260921Cl J を追加 (化合物では Bragg 則)
    {
        var key = (avgZ, avgA, rho, valenceElectronCount, meanIonizationPotentialEv);//260921Cl J もキーに入れる
        if (attenMc == null || attenMcKey != key)
        {
            attenMc = new MonteCarlo(avgZ, avgA, rho, 30, 0, valenceElectronCount: valenceElectronCount, atoms: Crystal.Atoms, meanIonizationPotentialEv: meanIonizationPotentialEv);//260606Cl 旧: valenceElectronCount 未指定(=avgZ 単一推定) //260921Cl J を明示
            attenMcKey = key;
        }
        return attenMc;
    }

    private void DrawElectronTransportGraph(MonteCarlo mc, double currentKev)
    {
        //const double kMin = 1, kMax = 30;//260611Cl 旧: 上限 30→50 keV へ拡大 (X軸下限は 0、初期表示は 0-20)
        //const int n = 200;//260611Cl 旧: 範囲拡大に合わせ点密度をほぼ維持
        const double kMin = 1, kMax = 50;
        const int n = 250;
        // 261105Cl 追加 (監査 J5): 横軸は 1〜50 keV の固定 (TEM の 100〜300 kV は外)。範囲の外のエネルギーでは縦線の印が曲線と交わらないので、題に書く (下の 2 か所の GraphTitle に足す)
        var outOfRange = currentKev < kMin || currentKev > kMax // 261105Cl
            ? string.Format(System.Globalization.CultureInfo.CurrentCulture, Loc(" (current {0} keV is out of range)", " (現在の {0} keV は範囲外)"), currentKev.ToString("g4", System.Globalization.CultureInfo.CurrentCulture))
            : "";
        //260607Cl 0:全正規化 1:σ 2:MFP 3:dE/ds 4:IMFP 5:Range (combo→ラジオ群に変更。既定は radioButtonElecAll=0)
        int q = radioButtonElecSigma.Checked ? 1 : radioButtonElecEMFP.Checked ? 2 : radioButtonElecDeds.Checked ? 3 : radioButtonElecIMFP.Checked ? 4 : radioButtonElecRange.Checked ? 5 : 0;
        var raw = new (double k, double s, double m, double d, double imfp, double range)[n + 1];
        for (int i = 0; i <= n; i++)
        {
            double k = kMin + (kMax - kMin) * i / n;
            var (_, s, m, d) = mc.GetParameters(k);
            //260608Cl IMFP/Range は該当量を選択中のときだけ計算 (q==4/5 以外では未使用。全点での native 呼びを省く。旧: 常に両方を収集)
            double imfp = q == 4 ? mc.GetInelasticMeanFreePathAngstrom(k * 1000) / 10 : double.NaN;//IMFP[nm]
            double range = q == 5 ? mc.GetCsdaRangeMicron(k) : double.NaN;//Range[µm]
            raw[i] = (k, s, m, d, imfp, range);
        }

        //260607Ch resx 化 (旧: graphControlAtten.AxisLabelX = "E (keV)"; graphControlAtten.LabelX = "E:"; graphControlAtten.UnitX = " keV")
        graphControlAtten.AxisLabelX = R("Graph.Axis.EKeV"); graphControlAtten.LabelX = R("Graph.Label.E"); graphControlAtten.UnitX = R("Graph.Unit.KeV");
        graphControlAtten.VerticalLines = [new PointD(currentKev, double.NaN)];//260606Cl 縦線を AddProfiles より前に設定し内部 Draw() で一括描画

        if (q == 0)//全正規化重ね描き (従来の既定)
        {
            //260608Cl 堅牢化: 低エネルギー端 (k≈1keV) で GetParameters が NaN/Inf/負値 (dE/ds は損失で符号負) を返すと、
            //          旧 Math.Max(.., NaN) が max を NaN 汚染 → `>0` ガードで全曲線が空 → 軸レンジが NaN ("NaNE-2147483648") 化していた。
            //          NaN/Inf を除外し、dE/ds は絶対値 (損失の大きさ) で正規化する。
            //static bool Ok(double v) => !double.IsNaN(v) && !double.IsInfinity(v); // 261230Cl 変更前
            static bool Ok(double v) => double.IsFinite(v); // 261230Cl 変更
            double sMax = 0, mMax = 0, dMax = 0;
            foreach (var r in raw)
            {
                if (Ok(r.s)) sMax = Math.Max(sMax, Math.Abs(r.s));
                if (Ok(r.m)) mMax = Math.Max(mMax, Math.Abs(r.m));
                if (Ok(r.d)) dMax = Math.Max(dMax, Math.Abs(r.d));
            }
            var sig = new List<PointD>(n + 1); var mfp = new List<PointD>(n + 1); var des = new List<PointD>(n + 1);
            foreach (var r in raw) // 3 量はスケール差大 → 各最大で正規化して重ね描き (絶対値は表)
            {
                if (sMax > 0 && Ok(r.s)) sig.Add(new PointD(r.k, Math.Abs(r.s) / sMax));
                if (mMax > 0 && Ok(r.m)) mfp.Add(new PointD(r.k, Math.Abs(r.m) / mMax));
                if (dMax > 0 && Ok(r.d)) des.Add(new PointD(r.k, Math.Abs(r.d) / dMax));
            }
            graphControlAtten.YLog = false;
            graphControlAtten.AxisLabelY = R("Graph.Axis.Normalized"); graphControlAtten.LabelY = R("Graph.Label.Normalized"); graphControlAtten.UnitY = "";//260607Ch resx 化
            //graphControlAtten.GraphTitle = R("Graph.Title.ElectronTransportNormalized"); // 261105Cl 変更前
            graphControlAtten.GraphTitle = R("Graph.Title.ElectronTransportNormalized") + outOfRange; // 261105Cl 変更 (監査 J5)
            graphControlAtten.AddProfiles(
            [
                new Profile(sig) { Color = Color.FromArgb(0xd6, 0x27, 0x28), text = "σ elastic" },
                new Profile(mfp) { Color = Color.FromArgb(0x1f, 0x77, 0xb4), text = "elastic MFP" },
                new Profile(des) { Color = Color.FromArgb(0x2c, 0xa0, 0x2c), text = "|dE/ds|" }, // (260611Ch)
            ], new RectangleD(0, double.NaN, 20, double.NaN), showLegend: true, minimalX: 0, maximalX: kMax);//260611Cl 追加: 曲線名を曲線色の凡例ラベルとしてタイトル行に表示。X軸 0〜50 keV・初期表示 0-20
        }
        else//単一量を絶対値で表示
        {
            // 選択量ごとに 値セレクタ / 軸ラベル(EN,JA) / 単位 / ラベル / 色 を決める  260607Cl
            Func<int, double> sel; string axisKey, unitKey, labelKey; Color color;//260607Ch axisEn/axisJa を resx キーへ変更
            switch (q)
            {
                case 1: sel = i => raw[i].s; axisKey = "Graph.Axis.SigmaElasticNm2"; unitKey = "Graph.Unit.Nm2"; labelKey = "Graph.Label.Sigma"; color = Color.FromArgb(0xd6, 0x27, 0x28); break;
                case 2: sel = i => raw[i].m; axisKey = "Graph.Axis.ElasticMfpNm"; unitKey = "Graph.Unit.Nm"; labelKey = "Graph.Label.Mfp"; color = Color.FromArgb(0x1f, 0x77, 0xb4); break;
                case 3: sel = i => Math.Abs(raw[i].d); axisKey = "Graph.Axis.DedsKevNm"; unitKey = "Graph.Unit.KeVPerNm"; labelKey = "Graph.Label.Deds"; color = Color.FromArgb(0x2c, 0xa0, 0x2c); break; // (260611Ch)
                case 4: sel = i => raw[i].imfp; axisKey = "Graph.Axis.ImfpNm"; unitKey = "Graph.Unit.Nm"; labelKey = "Graph.Label.Imfp"; color = Color.FromArgb(0x94, 0x67, 0xbd); break;
                default: sel = i => raw[i].range; axisKey = "Graph.Axis.RangeCsdaMicron"; unitKey = "Graph.Unit.Micron"; labelKey = "Graph.Label.Range"; color = Color.FromArgb(0x8c, 0x56, 0x4b); break;
            }
            var pts = new List<PointD>(n + 1);
            //for (int i = 0; i <= n; i++) { double v = sel(i); if (!double.IsNaN(v) && !double.IsInfinity(v)) pts.Add(new PointD(raw[i].k, v)); } // 261230Cl 変更前
            for (int i = 0; i <= n; i++) { double v = sel(i); if (double.IsFinite(v)) pts.Add(new PointD(raw[i].k, v)); } // 261230Cl 変更
            graphControlAtten.YLog = false;
            graphControlAtten.AxisLabelY = R(axisKey); graphControlAtten.LabelY = R(labelKey); graphControlAtten.UnitY = R(unitKey);//260607Ch resx 化
            //graphControlAtten.GraphTitle = string.Format(System.Globalization.CultureInfo.CurrentCulture, R("Graph.Title.QuantityVsE"), graphControlAtten.AxisLabelY); // 261105Cl 変更前
            graphControlAtten.GraphTitle = string.Format(System.Globalization.CultureInfo.CurrentCulture, R("Graph.Title.QuantityVsE"), graphControlAtten.AxisLabelY) + outOfRange; // 261105Cl 変更 (監査 J5)
            //graphControlAtten.AddProfiles([new Profile(pts) { Color = color, LineWidth = 1.6f, text = graphControlAtten.LabelY.TrimEnd(':') }]);//260611Cl 旧: X軸全範囲表示
            graphControlAtten.AddProfiles([new Profile(pts) { Color = color, LineWidth = 1.6f, text = graphControlAtten.LabelY.TrimEnd(':') }],
                new RectangleD(0, double.NaN, 20, double.NaN), minimalX: 0, maximalX: kMax);//260611Cl 変更: 全正規化モードと同じく X軸 0〜50 keV・初期表示 0-20
        }
    }

    // ---- 中性子: 散乱長 / 断面積 (グラフ無) ----
    private void UpdateAttenuationNeutron((int z, double occ)[] els, double totalOcc)
    {
        double totalMass = els.Sum(x => x.occ * AtomStatic.AtomicWeight(x.z));
        double rho = Crystal.Density;

        double lambdaAng = waveLengthControl.WaveLength * 10.0; // nm → Å (σ_abs の 1/v 評価用)。260606Cl 追加

        double bMean = 0, sld = 0;
        double sCoh = 0, sInc = 0, sAbs = 0; // 260606Cl 原子分率加重の平均断面積 [barn/atom] (Σ x_i σ_i)
        bool anyResonant = false;            // 260606Cl 1/v 破れの共鳴吸収核(Cd/Sm/Eu/Gd)を含むか
        foreach (var (z, occ) in els)
        {
            double x = occ / totalOcc;
            double bRe = NeutronB(z);
            //if (!double.IsNaN(bRe)) // 270102Cl 変更前: 値の無い元素を 0 として平均していた
            bMean += x * bRe; // 270102Cl 変更: 断面積と同じく、値の無い元素を含めば NaN
            double nA = rho * UniversalConstants.A * occ / totalMass * 1e-24; // atoms/Å³
            sld += nA * bRe * 1e-5; // b[fm]→Å ; SLD[Å⁻²]
            sCoh += x * AtomStatic.NeutronCoherentCrossSection(z);          // 260606Cl
            sInc += x * AtomStatic.NeutronIncoherentCrossSection(z);        // 260606Cl
            sAbs += x * AtomStatic.NeutronAbsorptionCrossSection(z, lambdaAng); // 260606Cl
            if (AtomStatic.NeutronIsResonantAbsorber(z)) anyResonant = true;
        }
        double sTot = sCoh + sInc + sAbs; // σ_tot/atom [barn] (欠落元素を含むと NaN 伝播=§11)。260606Cl
        // 260606Cl マクロ断面積 Σ [cm⁻¹] = N_atoms·σ̄·1e-24, N_atoms[atoms/cm³] = ρ·N_A/Ā (Ā=平均原子量 g/mol)。透過の removal 近似 (Bragg/前方/小角/多重散乱は無視)。
        double aBar = totalMass / totalOcc;
        double nAtomsCm3 = rho > 0 ? rho * UniversalConstants.A / aBar : double.NaN;
        double sigmaTotMacro = nAtomsCm3 * sTot * 1e-24; // cm⁻¹
        double attenLenCm = sigmaTotMacro > 0 ? 1.0 / sigmaTotMacro : double.NaN;

        miniTableAttenScalars.SetRows(
        [
            [Loc("b̄ (coherent)", "b̄ (コヒーレント)"), Q(bMean, "fm")],  //260608Cl ラベルを Loc() 化 (σ̄/Σ 等の記号は据置)
            [Loc("Coherent SLD", "コヒーレント SLD"), Q(sld * 1e6, "10⁻⁶Å⁻²", "g4")],
            ["σ̄_coh", Q(sCoh, "barn")],                                   // 260606Cl 4π|b|² (複素対応)
            ["σ̄_incoh", Q(sInc, "barn")],                                 // 260606Cl periodictable nsf
            [$"σ̄_abs (1/v, {lambdaAng:g3}Å)" + (anyResonant ? " *" : ""), Q(sAbs, "barn")], // 260606Cl 虚部から導出
            ["σ̄_total", Q(sTot, "barn")],                                 // 260606Cl
            [Loc("Σ_total (macro)", "Σ_total (マクロ)"), Q(sigmaTotMacro, "cm⁻¹")],                 // 260606Cl
            [Loc("Atten. length (1/Σ)", "減衰長 (1/Σ)"), QLen(attenLenCm)],                     // 260606Cl
            [Loc("source", "出典"), anyResonant ? "periodictable nsf (* 1/v invalid: Cd/Sm/Eu/Gd)" : "periodictable nsf (Sears 1992)"],
        ]);

        miniTableAttenNeutron.SetRows(els.OrderBy(x => x.z).Select(x =>
        {
            double b = NeutronB(x.z);
            object bCell = double.IsNaN(b) ? null : b;
            double sc = AtomStatic.NeutronCoherentCrossSection(x.z); // 260606Cl tabulated σ_coh (旧 4π·b.Real²/100 は共鳴核 Gd/Eu で誤り)
            object sCell = double.IsNaN(sc) ? null : sc;
            return new object[] { AtomStatic.AtomicName(x.z), bCell, sCell, x.occ / totalOcc * 100 };
        }).ToList());

        graphControlAtten.VerticalLines = [];
        graphControlAtten.GraphTitle = R("Graph.Title.NeutronNoEnergyGraph");//260607Ch resx 化
        graphControlAtten.AxisLabelX = graphControlAtten.AxisLabelY = "";//260607Cl グラフ無し状態は軸ラベル/単位を空に (前線種の残留を防ぐ)
        graphControlAtten.LabelX = graphControlAtten.LabelY = graphControlAtten.UnitX = graphControlAtten.UnitY = "";
        graphControlAtten.ClearProfile();
    }

    /// <summary>元素 z の束縛コヒーレント散乱長 b の実部 [fm] (自然存在比, [z][0])。無ければ NaN。260606Cl 追加。</summary>
    private static double NeutronB(int z)
    // 261230Cl 変更前
    //{
    //    var t = AtomStatic.NeutronCoherentScattering;
    //    if (z < 1 || z >= t.Length || t[z] == null || t[z].Length == 0) return double.NaN;
    //    return t[z][0].Real;
    //}
        => z >= 1 && AtomStatic.NeutronCoherentScattering.ElementAtOrDefault(z) is [var b, ..] && b != 0 ? b.Real : double.NaN; // 261230Cl 変更 / 270102Cl 変更: 表の (0, 0) は未収録
    #endregion

    #region Fluorescence タブ (特性X線・蛍光収率・EDX スティック, X線専用) 260606Cl 追加
    // 表示する特性線: (内蔵エネルギー用 XrayLine, xraylib 線マクロ, その線が空孔を作る殻, 表示名)。codex: Kα/Kβ→K, Lα→L3, Lβ1→L2。
    private static readonly (XrayLine eng, Xraylib.XrlLine xrl, Xraylib.XrlShell shell, string name)[] FluorLines =
    [
        (XrayLine.Ka1, Xraylib.XrlLine.Ka1, Xraylib.XrlShell.K, "Kα1"),
        (XrayLine.Ka2, Xraylib.XrlLine.Ka2, Xraylib.XrlShell.K, "Kα2"),
        (XrayLine.Kb1, Xraylib.XrlLine.Kb1, Xraylib.XrlShell.K, "Kβ1"),
        (XrayLine.La1, Xraylib.XrlLine.La1, Xraylib.XrlShell.L3, "Lα1"),
        (XrayLine.La2, Xraylib.XrlLine.La2, Xraylib.XrlShell.L3, "Lα2"),
        (XrayLine.Lb1, Xraylib.XrlLine.Lb1, Xraylib.XrlShell.L2, "Lβ1"),
    ];

    /// <summary>Fluorescence タブ初期化 (Load から)。特性線の表の列はここで、スカラ表の列は InitializeAttenuationTab で設定する。260606Cl 追加。(261230Cl 訂正)</summary>
    private void InitializeFluorescenceTab()
    {
        var R = DataGridViewContentAlignment.MiddleRight;
        ConfigCol(colFlElem, default, fill: true);
        ConfigCol(colFlLine, DataGridViewContentAlignment.MiddleCenter);
        ConfigCol(colFlE, R, "g4"); ConfigCol(colFlRelI, R, "g3"); ConfigCol(colFlOmega, R, "g3");
        miniTableFluorLines.AllowVerticalScroll = true; // 260606Cl 特性線表 (発光線×元素数=行数多) は縦スクロール許可
    }

    /// <summary>Fluorescence タブ更新。X線時のみ内容を出し、電子/中性子では何もしない (タブを外してある)。260606Cl 追加。(261230Cl 訂正)</summary>
    private void UpdateFluorescence()
    {
        if (!IsHandleCreated || !Visible || Crystal == null || graphControlFluor == null) return;
        if (tabControl.SelectedTab != tabPageFluorescence) return;

        if (waveLengthControl.WaveSource != WaveSource.Xray) return;//260607Ch タブ自体は ApplyBeamDependentVisibility で TabControl から外す

        bool xrl = Xraylib.Enabled;
        var els = AggregateElements();
        double totalOcc = els.Sum(x => x.occ);
        if (els.Length == 0 || totalOcc <= 0)
        {
            graphControlFluor.VerticalLines = [];
            graphControlFluor.ClearProfile();
            miniTableFluorScalars.ClearRows(); miniTableFluorLines.ClearRows();
            return;
        }

        // 特性線テーブル + EDX スティック (強度 ∝ 原子分率 x · RadRate · ω。励起断面積/検出効率は無視: 定性表示)
        var lineRows = new List<object[]>();
        var sticks = new List<(double e, double h, int z)>();
        double hMax = 0;
        string strongest = "—";
        double strongestI = 0;
        var colorOf = new Dictionary<int, Color>();
        int ci = 0;
        foreach (var (z, occ) in els.OrderBy(x => x.z))
        {
            colorOf[z] = scatPalette[ci++ % scatPalette.Length];
            double x = occ / totalOcc;
            foreach (var (eng, xline, shell, name) in FluorLines)
            {
                double ekeV = xrl ? Xraylib.LineEnergyKeV(z, xline) : AtomStatic.CharacteristicXrayEnergy(z, eng);//260606Cl xrl 有効時は線エネルギーも xraylib(RadRate/端と出所統一)
                if (double.IsNaN(ekeV) || ekeV <= 0) continue;
                double rate = xrl ? Xraylib.LineRadRate(z, xline) : double.NaN;
                double yield = xrl ? Xraylib.FluorescenceYield(z, shell) : double.NaN;
                lineRows.Add([AtomStatic.AtomicName(z), name, ekeV,
                    double.IsNaN(rate) ? (object)null : rate * 100,
                    double.IsNaN(yield) ? (object)null : yield]);
                if (!double.IsNaN(rate) && !double.IsNaN(yield))
                {
                    double inten = x * rate * yield;
                    sticks.Add((ekeV, inten, z));
                    hMax = Math.Max(hMax, inten);
                    if (inten > strongestI) { strongestI = inten; strongest = $"{AtomStatic.AtomicName(z)} {name} ({ekeV:g4} keV)"; }
                }
            }
        }
        miniTableFluorLines.SetRows(lineRows);

        var scalarRows = new List<object[]>();
        foreach (var (z, _) in els.OrderBy(x => x.z))
        {
            double wk = xrl ? Xraylib.FluorescenceYield(z, Xraylib.XrlShell.K) : double.NaN;
            scalarRows.Add([$"ω_K ({AtomStatic.AtomicName(z)})", double.IsNaN(wk) ? "N/A" : wk.ToString("g3")]);
        }
        //scalarRows.Add([Loc("strongest line", "最強線"), strongest]);  //260608Cl ラベルを Loc() 化 (ω_K は記号で据置) // 261105Cl 変更前
        // 261105Cl 変更 (監査 J6): 入射エネルギーを見ず、励起できない線も含めた全部の線から選んでいるので、そう明記する (グラフの題にも書いた)
        // scalarRows.Add([Loc("strongest line (excitation ignored)", "最強線 (励起は考えない)"), strongest]); // 261105Cl // 261118Cl 変更前
        // 261118Cl 変更: en の見出しが表の列 (幅 310 の表の左列) に収まらず「strongest line (excitation ig...」と切れていた。
        //   励起を見ないことはグラフの題 (excitation not considered) にも書いてあるので、en だけ「全部の線から」に縮める (ja は収まる)
        scalarRows.Add([Loc("strongest line (all lines)", "最強線 (励起は考えない)"), strongest]); // 261118Cl
        //scalarRows.Add([Loc("source", "出典"), xrl ? "internal (E) / xraylib (I, ω)" : "internal (E only)"]); // 261105Cl 変更前
        // 261105Cl 変更 (監査 J13): xraylib が有効なときは線のエネルギーも xraylib から取っている (上のループの LineEnergyKeV)。以前の表示は「E は内蔵」だった
        scalarRows.Add([Loc("source", "出典"), xrl ? "xraylib (E, I, ω)" : "internal (E only)"]); // 261105Cl
        miniTableFluorScalars.SetRows(scalarRows);

        // EDX スティック: 各線を (E,0)-(E,h) の 2 点プロファイルで描く (高さは最大で正規化)
        graphControlFluor.YLog = false;
        //260607Ch resx 化 (旧: E (keV), Relative intensity, EDX タイトルをコード内リテラル/Loc で設定)
        graphControlFluor.AxisLabelX = R("Graph.Axis.EKeV"); graphControlFluor.LabelX = R("Graph.Label.E"); graphControlFluor.UnitX = R("Graph.Unit.KeV");
        graphControlFluor.AxisLabelY = R("Graph.Axis.RelativeIntensity"); graphControlFluor.LabelY = R("Graph.Label.Intensity"); graphControlFluor.UnitY = "";
        graphControlFluor.GraphTitle = R(xrl ? "Graph.Title.EdxSticks" : "Graph.Title.EdxRequiresXraylib");
        //260608Cl 蛍光タブは縦線不要 (旧: 現在エネルギーの縦線を表示 graphControlFluor.VerticalLines = [new PointD(waveLengthControl.Energy, double.NaN)];)
        graphControlFluor.VerticalLines = [];
        if (sticks.Count > 0 && hMax > 0)
        {
            var profiles = sticks.Select(s => new Profile(new List<PointD> { new(s.e, 0), new(s.e, s.h / hMax) })
            { Color = colorOf[s.z], LineWidth = 1.4f }).ToArray();
            //260611Cl 追加: X軸を 0〜(最大特性線エネルギーに応じたキリの良い上限) に固定し、初期表示も同じ全範囲にする。
            //             上限 = 最大線が 10 keV 以下なら次の 1 の倍数、40 keV 以下なら次の 5 の倍数、それ以上は次の 10 の倍数。
            double eMax = sticks.Max(s => s.e);
            //double axisMax = eMax <= 1 ? 1 : eMax <= 5 ? 5 : Math.Floor(eMax / 10) * 10 + 10;//260611Cl 旧ルール (≤1→1, ≤5→5, 他は次の10の倍数)
            double axisMax = eMax <= 10 ? Math.Floor(eMax) + 1 : eMax <= 40 ? Math.Floor(eMax / 5) * 5 + 5 : Math.Floor(eMax / 10) * 10 + 10;
            //graphControlFluor.AddProfiles(profiles);//260611Cl 旧: データ範囲 (最小線−1%〜最大線+1%) のまま
            graphControlFluor.AddProfiles(profiles, minimalX: 0, maximalX: axisMax);
            //260611Cl 追加: 元素ごとの色対応凡例。スティックは元素あたり複数本 (Kα1/Kα2/...) あるため
            //              AddProfiles の showLegend (Profile 単位) ではなく元素単位で明示設定する (AddProfiles 内の凡例消去後に呼ぶ)。
            graphControlFluor.SetLegend([.. els.OrderBy(x => x.z).Select(x => (AtomStatic.AtomicName(x.z), colorOf[x.z]))]);
        }
        else
            graphControlFluor.ClearProfile();
    }

    #endregion
}
