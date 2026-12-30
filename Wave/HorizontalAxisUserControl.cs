using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace Crystallography.Controls;

[ToolboxItem(true)] // 260605Cl 追加: 基底 UserControlBase の [ToolboxItem(false)] 継承を打ち消しデザイナのツールボックスに表示
public partial class HorizontalAxisUserControl : UserControlBase
{
    public delegate void MyEventHandler();

    public event MyEventHandler AxisPropertyChanged;

    public bool SkipAxisPropertyChangedEvent = false;

    /// <summary>260717Cl 追加 (/simplify): SkipAxisPropertyChangedEvent ガード付きの AxisPropertyChanged 発火
    /// (旧: 同一のガード付き Invoke 1 行が約 19 箇所の setter/handler に反復していた)。</summary>
    private void RaiseAxisPropertyChanged()
    {
        if (!SkipAxisPropertyChangedEvent)
            AxisPropertyChanged?.Invoke();
    }
    #region プロパティ

    // 260426Cl 削除: DesignMode は UserControlBase で同等の実装を提供しているため重複定義を撤去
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

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public HorizontalAxisProperty HorizontalAxisProperty
    {
        get => new(AxisMode, WaveSource, WaveColor, WaveLength, XrayNumber, XrayLine, ElectronAccVol, TakeoffAngle, TofAngle, TofLength,
            TwoThetaUnit, DspacingUnit, WaveNumberUnit, EnergyUnit, TofTimeUnit);

        set
        {
            bool tmp = SkipAxisPropertyChangedEvent;
            SkipAxisPropertyChangedEvent = true;

            WaveSource = value.WaveSource;

            WaveColor = value.WaveColor;

            AxisMode = value.AxisMode;

            ElectronAccVol = value.ElectronAccVolatage;
            TakeoffAngle = value.EnergyTakeoffAngle;
            TofAngle = value.TofAngle;
            TofLength = value.TofLength;

            XrayNumber = value.XrayElementNumber;
            XrayLine = value.XrayLine;

            TwoThetaUnit = value.TwoThetaUnit;
            DspacingUnit = value.DspacingUnit;
            WaveNumberUnit = value.WaveNumberUnit;
            EnergyUnit = value.EnergyUnit;
            TofTimeUnit = value.TofTimeUnit;

            if (WaveColor == WaveColor.Monochrome)
            {
                // 260717Cl: 本体が同一だった先頭 2 分岐を || で統合 (評価順は不変)。
                //if (WaveSource == WaveSource.Electron || WaveSource == WaveSource.Neutron)
                //    WaveLength = value.WaveLength;
                //else if (XrayNumber == 0)
                //    WaveLength = value.WaveLength;
                if (WaveSource is WaveSource.Electron or WaveSource.Neutron || XrayNumber == 0)
                    WaveLength = value.WaveLength;
                else
                    waveLengthControl.SetCharacteristicXray();
            }
            SkipAxisPropertyChangedEvent = tmp;

            RaiseAxisPropertyChanged();
        }
    }

    /// <summary>現在の軸の情報を返すプロパティ</summary>
    // 260426Cl 修正: 文字化けしていたコメント (旧: WFO1000 関連の壊れたコメント) を整理
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(HorizontalAxis.Angle)] // 260607Cl
    public HorizontalAxis AxisMode
    {
        set
        {
            if (value == HorizontalAxis.Angle)
                radioButtonTwoTheta.Checked = true;
            else if (value == HorizontalAxis.d)
                radioButtonDspacing.Checked = true;
            else if (value == HorizontalAxis.EnergyXray)
            {
                radioButtonXray.Checked = true;
                radioButtonEnergy.Checked = true;
            }
            else if (value == HorizontalAxis.EnergyElectron)
            {
                radioButtonElectron.Checked = true;
                radioButtonEnergy.Checked = true;
            }
            else if (value == HorizontalAxis.EnergyNeutron)
            {
                radioButtonNeutron.Checked = true;
                radioButtonEnergy.Checked = true;
            }
            else if (value == HorizontalAxis.NeutronTOF)
                radioButtonTOF.Checked = true;
            else if (value == HorizontalAxis.WaveNumber)
                radioButtonWavenumber.Checked = true;

            RaiseAxisPropertyChanged();
        }
        get
        {
            if (radioButtonTwoTheta.Checked)
                return HorizontalAxis.Angle;
            else if (radioButtonDspacing.Checked)
                return HorizontalAxis.d;
            else if (radioButtonEnergy.Checked)
            {
                if (radioButtonXray.Checked)
                    return HorizontalAxis.EnergyXray;
                else if (radioButtonNeutron.Checked) // 261231Cl 追加 (以前は中性子でも電子として返していた)
                    return HorizontalAxis.EnergyNeutron;
                else
                    return HorizontalAxis.EnergyElectron;
            }
            else if (radioButtonTOF.Checked)
                return HorizontalAxis.NeutronTOF;
            else if (radioButtonWavenumber.Checked)
                return HorizontalAxis.WaveNumber;
            else
                return HorizontalAxis.None;
        }
    }

    /// <summary>波長をÅ単位のテキストで取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public string WaveLengthText
    {
        set
        {
            waveLengthControl.WaveLengthText = value;
            RaiseAxisPropertyChanged();
        }
        get => waveLengthControl.WaveLengthText;
    }

    /// <summary>nm単位の実数で取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(0.154187106667)] // 260607Cl
    public double WaveLength
    {
        set
        {
            waveLengthControl.WaveLength = value;
            RaiseAxisPropertyChanged();
        }
        get => waveLengthControl.WaveLength;
    }

    /// <summary>EDXの取り出し角(テキスト) 度単位で取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public string TakeoffAngleText
    {
        set
        {
            try
            {
                if (numericBoxTwoTheta.Value != Convert.ToDouble(value))
                {
                    numericBoxTwoTheta.Value = Convert.ToDouble(value);
                    RaiseAxisPropertyChanged();
                }
            }
            catch { }
        }
        get => numericBoxTwoTheta.Value.ToString();
    }

    /// <summary>EDXの取り出し角 ラジアン単位で取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(0.0)] // 260607Cl
    public double TakeoffAngle
    {
        set
        {
            if (value > 0 && numericBoxTwoTheta.Value != value / Math.PI * 180.0)
            {
                numericBoxTwoTheta.Value = value / Math.PI * 180.0;
                // 260426Cl 修正: 他の setter と同様に SkipAxisPropertyChangedEvent を尊重するように変更
                //AxisPropertyChanged?.Invoke();
                RaiseAxisPropertyChanged();
            }
        }
        get => numericBoxTwoTheta.Value / 180.0 * Math.PI;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(EnergyUnitEnum.eV)] // 260607Cl
    public EnergyUnitEnum EnergyUnit
    {
        set
        {
            if (value == EnergyUnit) return;
            if (value != EnergyUnitEnum.eV && value != EnergyUnitEnum.KeV && value != EnergyUnitEnum.MeV)
                return;
            radioButtonEnergyUnitEv.Checked = (value == EnergyUnitEnum.eV);
            radioButtonEnergyUnitKev.Checked = (value == EnergyUnitEnum.KeV);
            radioButtonEnergyUnitMev.Checked = (value == EnergyUnitEnum.MeV);
            RaiseAxisPropertyChanged();
        }
        get
        {
            if (radioButtonEnergyUnitEv.Checked)
                return EnergyUnitEnum.eV;
            else if (radioButtonEnergyUnitKev.Checked)
                return EnergyUnitEnum.KeV;
            else
                return EnergyUnitEnum.MeV;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(LengthUnitEnum.Angstrom)] // 260607Cl
    public LengthUnitEnum DspacingUnit
    {
        set
        {
            if (value == DspacingUnit) return;
            if (value != LengthUnitEnum.Angstrom && value != LengthUnitEnum.NanoMeter)
                return;
            radioButtonDspacingUnitAng.Checked = (value == LengthUnitEnum.Angstrom);
            radioButtonDspacingUnitNm.Checked = (value == LengthUnitEnum.NanoMeter);
            RaiseAxisPropertyChanged();
        }
        // 261230Cl 変更前
        //get
        //{
        //    if (radioButtonDspacingUnitAng.Checked)
        //        return LengthUnitEnum.Angstrom;
        //    else
        //        return LengthUnitEnum.NanoMeter;
        //}
        get => radioButtonDspacingUnitAng.Checked ? LengthUnitEnum.Angstrom : LengthUnitEnum.NanoMeter; // 261230Cl 変更
    }

    /// <summary>波数の単位 (1/nmか1/Aかのどちらか)</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(LengthUnitEnum.AngstromInverse)] // 260607Cl
    public LengthUnitEnum WaveNumberUnit
    {
        set
        {
            if (value == WaveNumberUnit) return;
            if (value != LengthUnitEnum.NanoMeterInverse && value != LengthUnitEnum.AngstromInverse)
                return;
            radioButtonWavenumberUnitNmInv.Checked = value == LengthUnitEnum.NanoMeterInverse;
            radioButtonWavenumberAngInv.Checked = value == LengthUnitEnum.AngstromInverse;
            RaiseAxisPropertyChanged();
        }
        // 261230Cl 変更前
        //get
        //{
        //    if (radioButtonWavenumberUnitNmInv.Checked)
        //        return LengthUnitEnum.NanoMeterInverse;
        //    else
        //        return LengthUnitEnum.AngstromInverse;
        //}
        get => radioButtonWavenumberUnitNmInv.Checked ? LengthUnitEnum.NanoMeterInverse : LengthUnitEnum.AngstromInverse; // 261230Cl 変更
    }


    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(AngleUnitEnum.Degree)] // 260607Cl
    public AngleUnitEnum TwoThetaUnit
    {
        set
        {
            //if (value == TwoThetaUnit) return;//同じ値なら何もしない

            radioButtonAngleUnitRadian.Checked = value == AngleUnitEnum.Radian;
            radioButtonAngleUnitDegree.Checked = value == AngleUnitEnum.Degree;
            radioButtonAngleUnitCentiDegree.Checked = value == AngleUnitEnum.CentiDegree;
            radioButtonAngleUnitMilliRadian.Checked = value == AngleUnitEnum.MilliRadian;


            RaiseAxisPropertyChanged();
        }
        get
        {
            // 260426Cl 修正: "else if" の空白に全角スペース (U+3000) が混在していた typo を修正
            if (radioButtonAngleUnitRadian.Checked)
                return AngleUnitEnum.Radian;
            else if (radioButtonAngleUnitDegree.Checked)
                return AngleUnitEnum.Degree;
            else if (radioButtonAngleUnitCentiDegree.Checked)
                return AngleUnitEnum.CentiDegree;
            else
                return AngleUnitEnum.MilliRadian;
        }
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(TimeUnitEnum.MicroSecond)] // 260607Cl
    public TimeUnitEnum TofTimeUnit
    {
        set
        {
            if (value == TofTimeUnit) return;
            if (value != TimeUnitEnum.NanoSecond && value != TimeUnitEnum.MicroSecond) return;

            radioButtonTofUnitNanoSec.Checked = value == TimeUnitEnum.NanoSecond;
            radioButtonTofUnitMicroSec.Checked = value == TimeUnitEnum.MicroSecond;
            if (DesignMode) return;
            // 260426Cl 修正: 購読者が居ないと NullReferenceException になっていたため null 条件演算子に変更
            //if (!SkipAxisPropertyChangedEvent)
            //    AxisPropertyChanged();
            RaiseAxisPropertyChanged();
        }
        // 261230Cl 変更前
        //get
        //{
        //    if (radioButtonTofUnitNanoSec.Checked)
        //        return TimeUnitEnum.NanoSecond;
        //    else
        //        return TimeUnitEnum.MicroSecond;
        //}
        get => radioButtonTofUnitNanoSec.Checked ? TimeUnitEnum.NanoSecond : TimeUnitEnum.MicroSecond; // 261230Cl 変更
    }

    /// <summary>TOFの取り出し角 度単位で取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public string TofAngleText
    {
        set
        {
            try
            {
                numericBoxTofAngle.Value = Convert.ToDouble(value);
                RaiseAxisPropertyChanged();
            }
            catch { }
        }
        get => numericBoxTofAngle.Value.ToString();
    }

    /// <summary>TOFの取り出し角 ラジアン単位で取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(1.5707963267948966)] // 260607Cl
    public double TofAngle
    {
        set
        {
            if (value > 0 && numericBoxTofAngle.Value != value / Math.PI * 180.0)
            {
                numericBoxTofAngle.Value = value / Math.PI * 180.0;
                RaiseAxisPropertyChanged();
            }
        }
        get => numericBoxTofAngle.Value / 180.0 * Math.PI;
    }

    /// <summary>TOFの検出距離 mm単位で取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(42.0)] // 260607Cl
    public double TofLength
    {
        set
        {
            try
            {
                if (numericBoxTofLength.Value != value)
                {
                    numericBoxTofLength.Value = value;
                    RaiseAxisPropertyChanged();
                }
            }
            catch { }
        }
        get => numericBoxTofLength.Value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(WaveSource.Xray)] // 260607Cl
    public WaveSource WaveSource
    {
        set
        {
            if (value == WaveSource)
                return;

            if (value == WaveSource.Xray)
                radioButtonXray.Checked = true;
            else if (value == WaveSource.Electron)
                radioButtonElectron.Checked = true;
            else if (value == WaveSource.Neutron)
                radioButtonNeutron.Checked = true;
            RaiseAxisPropertyChanged();
        }
        get
        {
            if (radioButtonXray.Checked)
                return WaveSource.Xray;
            else if (radioButtonElectron.Checked)
                return WaveSource.Electron;
            else if (radioButtonNeutron.Checked)
                return WaveSource.Neutron;
            else
                return WaveSource.None;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(WaveColor.Monochrome)] // 260607Cl
    public WaveColor WaveColor
    {
        set
        {
            if (WaveColor == value)
                return;

            if (value == WaveColor.Monochrome)
                radioButtonMonochro.Checked = true;
            else if (value == WaveColor.FlatWhite)
                radioButtonFlatWhite.Checked = true;
            else if (value == WaveColor.CustomWhite)
                radioButtonCustomWhite.Checked = true;
            RaiseAxisPropertyChanged();
        }
        get
        {
            if (radioButtonMonochro.Checked)
                return WaveColor.Monochrome;
            else if (radioButtonFlatWhite.Checked)
                return WaveColor.FlatWhite;
            else if (radioButtonCustomWhite.Checked)
                return WaveColor.CustomWhite;
            else
                return WaveColor.None;
        }
    }

    /// <summary>X線の線源を取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(29)] // 260607Cl
    public int XrayNumber
    {
        set
        {
            if (waveLengthControl.XrayWaveSourceElementNumber == value)
                return;
            waveLengthControl.XrayWaveSourceElementNumber = value;
            RaiseAxisPropertyChanged();
        }
        get => waveLengthControl.XrayWaveSourceElementNumber;
    }

    /// <summary>X線の線源を取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(XrayLine.Ka)] // 260607Cl
    public XrayLine XrayLine
    {
        set
        {
            if (waveLengthControl.XrayWaveSourceLine == value)
                return;
            waveLengthControl.XrayWaveSourceLine = value;
            RaiseAxisPropertyChanged();
        }
        get => waveLengthControl.XrayWaveSourceLine;
    }

    /// <summary>電子線加速電圧(kV)を取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(8.04114721)] // 260607Cl
    public double ElectronAccVol
    {
        set
        {
            if (waveLengthControl.Energy == value)
                return;
            waveLengthControl.Energy = value;
            RaiseAxisPropertyChanged();
        }
        get => waveLengthControl.Energy;
    }

    /// <summary>電子線加速電圧(kV)を取得/設定</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public string ElectronAccVoltageText
    {
        set
        {
            if (waveLengthControl.EnergyText == value)
                return;
            waveLengthControl.EnergyText = value;
            RaiseAxisPropertyChanged();
        }
        get => waveLengthControl.EnergyText;
    }

    #endregion プロパティ

    public HorizontalAxisUserControl()
    {
        InitializeComponent();
    }

    private void radioButtonTwoTheta_CheckedChanged(object sender, EventArgs e)
    {
        if (((RadioButton)sender).Checked)
        {
            flowLayoutPanelTwoTheta.Visible = radioButtonTwoTheta.Checked;
            flowLayoutPanelDspacing.Visible = radioButtonDspacing.Checked;
            flowLayoutPanelEnergy.Visible = radioButtonEnergy.Checked;
            flowLayoutPanelNeutronTOF.Visible = radioButtonTOF.Checked;
            flowLayoutPanelWavenumber.Visible = radioButtonWavenumber.Checked;

            AxisPropertyChanged?.Invoke();
        }
    }

    //private void numericBoxWaveLength_ValueChanged(object sender, EventArgs e) => AxisPropertyChanged?.Invoke(); // 261230Cl 変更前: Designer.cs から購読されていない (波長は waveLengthControl_WavelengthChanged)

    private void numericBoxTwoTheta_ValueChanged(object sender, EventArgs e) => AxisPropertyChanged?.Invoke();

    // 261230Cl 変更前: Designer.cs から購読されていない (単位のラジオはどれも radioButtonTwoTheta_CheckedChanged)
    //private void radioButtonDegree_CheckedChanged(object sender, EventArgs e) => AxisPropertyChanged?.Invoke();

    //private void radioButtonEv_CheckedChanged(object sender, EventArgs e) => AxisPropertyChanged?.Invoke();

    //private void radioButtonAngstrom_CheckedChanged(object sender, EventArgs e) => AxisPropertyChanged?.Invoke();

    private void waveLengthControl_WavelengthChanged(object sender, EventArgs e) => AxisPropertyChanged?.Invoke();

    private void radioButtonWaveSource_CheckedChanged(object sender, EventArgs e)
    {
        // 260426Cl 整理: 各分岐で同一の代入をしていたため共通化 (FlatWhite は常に有効)
        if (radioButtonXray.Checked)
            waveLengthControl.WaveSource = WaveSource.Xray;
        else if (radioButtonElectron.Checked)
            waveLengthControl.WaveSource = WaveSource.Electron;
        else
            waveLengthControl.WaveSource = WaveSource.Neutron;
        radioButtonFlatWhite.Enabled = true;
        radioButtonMonochro_CheckedChanged(sender, e);
    }

    private void radioButtonMonochro_CheckedChanged(object sender, EventArgs e)
    {
        if (radioButtonMonochro.Checked)
        {
            if (radioButtonEnergy.Checked)
                radioButtonTwoTheta.Checked = true;
            radioButtonEnergy.Enabled = false;

            if (radioButtonTOF.Checked)
                radioButtonTwoTheta.Checked = true;
            radioButtonTOF.Enabled = false;

            radioButtonTwoTheta.Enabled = true;

            groupBoxTwoTheta.Enabled = true;
        }
        else if (radioButtonFlatWhite.Checked)
        {
            if (radioButtonTwoTheta.Checked)
                radioButtonEnergy.Checked = true;
            radioButtonTwoTheta.Enabled = false;

            radioButtonEnergy.Enabled = true;
            radioButtonTOF.Enabled = radioButtonNeutron.Checked;
            if (radioButtonTOF.Checked && radioButtonTOF.Enabled == false)
                radioButtonEnergy.Checked = true;

            groupBoxTwoTheta.Enabled = false;
        }
    }
}
