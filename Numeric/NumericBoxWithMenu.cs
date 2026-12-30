using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Crystallography.Controls
{
    public partial class NumericBoxWithMenu : NumericBox
    {

        // 260426Cl 整理: 内部用フラグなので auto-property → 単純な private フィールドに変更
        //bool skipEvent { get; set; } = false;
        private bool skipEvent = false;

        public event MyEventHandler LimitChanged;
        public NumericBoxWithMenu()
        {
            InitializeComponent();

            textBox.ContextMenuStrip = contextMenuStripBody;
            //numericUpDown.ContextMenuStrip = contextMenuStripUpDown;                                                                                // 260413Cl
            //if (spinButton != null)                                                                                                                   // 260413Cl デザイン時はbaseがspinButtonを生成しないためnullガード
            //    spinButton.ContextMenuStrip = contextMenuStripUpDown;
            spinButton?.ContextMenuStrip = contextMenuStripUpDown; // (261106Ch) デザイン時は未生成なので設定を省略

            textBox.MouseUp += textBox_MouseUp;
            textBox.MouseMove += textBox_MouseMove;
            textBox.MouseDown += textBox_MouseDown;

            toolStripComboBoxMouseDirection.SelectedIndex = 0;

            contextMenuStripUpDown.Opening += (_, _) => smartIncrementToolStripMenuItem.Checked = SmartIncrement; // 261231Cl 追加: チェックを実際の設定に合わせる
        }

        //private void smartIncrementToolStripMenuItem_CheckedChanged(object sender, EventArgs e) // 261231Cl 変更前 (2 行): 親の項目のイベントにつながっていて、呼ばれなかった
        //    => SmartIncrement = smartIncrementToolStripMenuItem.Checked;
        private void smartIncrementToolStripMenuItem_CheckedChanged(object sender, EventArgs e) // 261231Cl 変更: 刻みの欄は、Smart increment を使わないときに選べる
            => toolStripComboBoxIncrement.Enabled = !(SmartIncrement = smartIncrementToolStripMenuItem.Checked);

        private void toolStripComboBoxIncrement_SelectedIndexChanged(object sender, EventArgs e)
        {
            // 260426Cl 修正: 余分なセミコロン (空文; 空ステートメント) を削除
            if (double.TryParse(toolStripComboBoxIncrement.Text, out double inc) && inc > 0) // 260717Cl: 戻り値条件化 (260712Cl の contextMenuStripBody_Closing と同形。失敗時 inc=0 で従来も不成立)
                UpDown_Increment = inc;
        }

        private void toolStripComboBoxDecimalPlaces_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (skipEvent)
                return;

            DecimalPlaces = toolStripComboBoxDecimalPlaces.SelectedIndex - 1;
        }

        private void thousandsSeparatorToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
            => ThousandsSeparator = thousandsSeparatorToolStripMenuItem.Checked; // 260520Cl: typo fix (ThonsandsSeparator → ThousandsSeparator)

        private void toolStripMenuItemRestrictLimit_CheckedChanged(object sender, EventArgs e)
        {
            toolStripMenuItem1.Enabled = toolStripMenuItem2.Enabled = toolStripMenuItemRestrictLimit.Checked;
            RestrictLimitValue = toolStripMenuItemRestrictLimit.Checked;
        }

        private void toolStripTextBoxMaximum_KeyPress(object sender, KeyPressEventArgs e)
        {
            //e.Handled = !((e.KeyChar >= '0' && e.KeyChar <= '9') || e.KeyChar == '.' || e.KeyChar == ',' || e.KeyChar == '\b'); // 261230Cl 変更前
            e.Handled = e.KeyChar is not ((>= '0' and <= '9') or '.' or ',' or '\b'); // 261230Cl 変更
        }

        // 260801Cl 修正: サブメニューの Enabled を切り替えるだけで AllowMouseControl 本体を書き換えていなかったため、
        // このメニューから中ドラッグでの値変更を有効化する手段が存在しなかった (既定 false。デザイナで true にした個体でしか動かない)。
        // 旧: toolStripMenuItem3.Enabled = toolStripMenuItem4.Enabled = allowMouseContlolToolStripMenuItem.Checked; のみ
        private void allowMouseContlolToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        {
            toolStripMenuItem3.Enabled = toolStripMenuItem4.Enabled = allowMouseContlolToolStripMenuItem.Checked;
            AllowMouseControl = allowMouseContlolToolStripMenuItem.Checked; // 260801Cl 追加
        }

        private void contextMenuStripBody_Closing(object sender, ToolStripDropDownClosingEventArgs e)
        {
            // 260712Cl 修正: TryParse の戻り値を無視していたため、空欄/無効テキストで閉じると min/max=0 が採用され Minimum/Maximum が 0 に化けていた。
            // パース成功時のみ適用するよう戻り値を条件に含める。
            // double.TryParse(toolStripTextBoxMimimum.Text, out double min); if (min < Maximum && Minimum != min) // 260712Cl 変更前
            // 261231Cl 追加: 両方を今の最大値より上へ変えるときは、先に最大値を入れる (最小値だけが捨てられていた)
            if (double.TryParse(toolStripTextBoxMaximum.Text, out double newMax) && newMax > Maximum)
            {
                Maximum = newMax;
                LimitChanged?.Invoke(this, e);
            }
            if (double.TryParse(toolStripTextBoxMimimum.Text, out double min) && min < Maximum && Minimum != min)
            {
                Minimum = min;
                LimitChanged?.Invoke(this, e);
            }
            // double.TryParse(toolStripTextBoxMaximum.Text, out double max); if (max > Minimum && Maximum != max) // 260712Cl 変更前
            if (double.TryParse(toolStripTextBoxMaximum.Text, out double max) && max > Minimum && Maximum != max)
            {
                Maximum = max;
                LimitChanged?.Invoke(this, e);
            }

            if (double.TryParse(toolStripTextBoxMouseSpeed.Text, out double speed) && speed > 0) // 260717Cl: 同上
                mouseSpeed = speed;
        }

        #region マウスコントロールモード

        // 260426Cl 修正: 文字化けしていたコメント (旧: WFO1000 関連の壊れたコメント) を整理
        // 260522Cl 追加: Designer カテゴリ/説明 (NumericBox の体裁に合わせて横展開)
        [Category("Mouse control")]
        [Description("中ボタンドラッグで値を増減するマウス操作を有効にするかどうか。")]
        [DefaultValue(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool AllowMouseControl { get; set; } = false;

        [Category("Mouse control")]
        [Description("マウスドラッグで値を増減する方向 (Vertical: 上下, Horizontal: 左右)。")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public VH_DirectionEnum MouseDirection
        {
            get => toolStripComboBoxMouseDirection.SelectedIndex == 0 ? VH_DirectionEnum.Vertical : VH_DirectionEnum.Horizontal;
            set => toolStripComboBoxMouseDirection.SelectedIndex = VH_DirectionEnum.Vertical == value ? 0 : 1;
        }

        private double mouseSpeed = 1;

        [Category("Mouse control")]
        [Description("マウスドラッグ 1px あたりの値の変化量。")]
        [DefaultValue(1.0)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public double MouseSpeed
        {
            set
            {
                if (value > 0)
                {
                    mouseSpeed = value;
                    toolStripTextBoxMouseSpeed.Text = mouseSpeed.ToString();
                }
            }
            get => mouseSpeed;
        }

        // 260426Cl 整理: new Point() → 既定値の構造体に簡略化
        private Point justBeforeMousePosition;
        private bool mouseMoving = false;

        private void textBox_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle && mouseMoving && AllowMouseControl)
            {
                int delta = MouseDirection == VH_DirectionEnum.Vertical ? justBeforeMousePosition.Y - e.Y : e.X - justBeforeMousePosition.X;

                Value += delta * MouseSpeed;

                justBeforeMousePosition = e.Location;
            }
        }

        private void textBox_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle)
            {
                mouseMoving = true;
                justBeforeMousePosition = e.Location;
            }
        }

        private void textBox_MouseUp(object sender, MouseEventArgs e) => mouseMoving = false;


        #endregion マウスコントロールモード

        private void contextMenuStripBody_Opening(object sender, CancelEventArgs e)
        {
            skipEvent = true;
            toolStripComboBoxDecimalPlaces.SelectedIndex = DecimalPlaces >= 0 ? DecimalPlaces + 1 : 0;
            toolStripTextBoxMaximum.Text = Maximum.ToString();
            toolStripTextBoxMimimum.Text = Minimum.ToString();
            // 260801Cl 追加: チェック状態を実際の AllowMouseControl に同期する (デザイナで true にした個体で
            // メニューだけ未チェックに見え、開くたびに実態とズレていた)
            allowMouseContlolToolStripMenuItem.Checked = AllowMouseControl;
            toolStripMenuItem3.Enabled = toolStripMenuItem4.Enabled = AllowMouseControl;
            skipEvent = false;
        }
    }
}
