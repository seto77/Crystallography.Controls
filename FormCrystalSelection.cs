using System;
using System.ComponentModel; // 260717Cl 追加: 属性の冗長な完全修飾を除去するため
using System.Collections.Generic;
using System.Drawing;
using System.Linq; // 260717Cl 追加: CheckedCrystalList の Cast 用
using System.Windows.Forms;

namespace Crystallography.Controls;

public partial class FormCrystalSelection : FormBase
{
    public FormCrystalSelection()
    {
        InitializeComponent();
        ShowCrystalInformation = false;
    }

    private bool saveMode = true;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool SaveMode
    {
        set
        {
            saveMode = value; loadMode = !value;
            //buttonLoadOrSave.Text = saveMode ? "Save" : "Load"; // 261105Cl 変更前
            // 261105Cl 変更 (監査 J7): 表示言語の訳にする (訳は LocalizationData の buttonLoadOrSave・buttonSaveBackGround と同じ語)
            buttonLoadOrSave.Text = saveMode
                ? Localization.Loc(en: "Save", ja: "保存", de: "Speichern", fr: "Enregistrer", es: "Guardar", pt: "Salvar", it: "Salva", ru: "Сохранить", zhHans: "保存", zhHant: "儲存", ko: "저장")
                : Localization.Loc(en: "Load", ja: "開く", de: "Laden", fr: "Charger", es: "Cargar", pt: "Carregar", it: "Carica", ru: "Загрузить", zhHans: "载入", zhHant: "載入", ko: "불러오기");
        }
        get => saveMode;
    }

    // 261105Cl 追加 (監査 J7): FormBase.OnLoad の CodeLocalizer が buttonLoadOrSave に表の「Load / 開く」を当てるので、
    //  保存のダイアログでもボタンが「開く」になっていた。表の適用の後で、モードに合う文字に戻す
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        SaveMode = saveMode;
    }

    private bool loadMode = false;

    // (260322Ch) WFO1000 対応: WinForms アナライザが、コントロールの public プロパティにデザイナ直列化の方針 (DesignerSerializationVisibility / Browsable / DefaultValue 等) を明示するよう要求するため。〔260726Cl: 元の日本語が文字化けで失われていたので書き直した〕
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool LoadMode
    {
        set => SaveMode = !value; // 260717Cl: SaveMode setter と鏡像重複していた同期ロジックを委譲へ (結果の状態は同一)
        get => loadMode;
    }

    private bool showCrystalInformation = false;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowCrystalInformation
    {
        set
        {
            showCrystalInformation = value;
            if (showCrystalInformation)
            {
                buttonExpand.Text = "<<<<<<<<<<";
                panel1.Anchor = AnchorStyles.Bottom | AnchorStyles.Top | AnchorStyles.Left;
                crystalControl1.Anchor = AnchorStyles.None;

                crystalControl1.Size = new Size(crystalControl1.Width, this.ClientSize.Height);

                this.ClientSize = new Size(panel1.Width + 4 + crystalControl1.Width, this.ClientSize.Height);
                crystalControl1.Location = new Point(panel1.Width + 2, 0);
                crystalControl1.Visible = true;

                //panel1.Anchor = AnchorStyles.Bottom | AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; // 261221Cl 変更前
                //crystalControl1.Anchor = AnchorStyles.Bottom | AnchorStyles.Top | AnchorStyles.Right; // 261221Cl 変更前
                // 261221Cl 変更 (作者指示): 展開中は、横に広げた幅を右の結晶情報 (原子情報などの表) へ渡す。左の一覧の幅は固定
                panel1.Anchor = AnchorStyles.Bottom | AnchorStyles.Top | AnchorStyles.Left;
                crystalControl1.Anchor = AnchorStyles.Bottom | AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            }
            else
            {
                buttonExpand.Text = ">>>>>>>>>>";
                crystalControl1.Anchor = AnchorStyles.Bottom | AnchorStyles.Top | AnchorStyles.Right; // 261221Cl 追加: 左にも固定したまま幅を縮めると、右欄の幅が 0 になり、次に展開したときに使えない
                panel1.Anchor = AnchorStyles.Bottom | AnchorStyles.Top | AnchorStyles.Left;
                this.ClientSize = new Size(panel1.Width, this.ClientSize.Height);
                crystalControl1.Visible = false;
                panel1.Anchor = AnchorStyles.Bottom | AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            }
        }
        get => showCrystalInformation;
    }

    public Crystal[] CheckedCrystalList
        => [.. checkedListBox1.CheckedItems.Cast<Crystal>()]; // 260717Cl: 手動ループ+二重配列化を collection expression へ (出力同一)

    public void SetCrystalList(List<Crystal> crystals)
    {
        foreach (Crystal c in crystals)
            checkedListBox1.Items.Add(c, true);
    }

    private void buttonCheckAll_Click(object sender, EventArgs e)
    {
        for (int i = 0; i < checkedListBox1.Items.Count; i++)
            checkedListBox1.SetItemChecked(i, true);
    }

    private void buttonUncheckAll_Click(object sender, EventArgs e)
    {
        for (int i = 0; i < checkedListBox1.Items.Count; i++)
            checkedListBox1.SetItemChecked(i, false);
    }

    private void checkedListBox1_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (checkedListBox1.SelectedIndex >= 0)
            crystalControl1.Crystal = (Crystal)checkedListBox1.SelectedItem;
    }

    private void checkedListBox1_ItemCheck(object sender, ItemCheckEventArgs e)
    {
        //var list = CheckedCrystalList; // 260717Cl: 呼ぶたび配列を再構築する getter の二重評価を 1 回に // 261105Cl 変更前
        //if (list.Length > e.Index && list[e.Index].Reserved) // 261105Cl 変更前
        // 261105Cl 変更 (監査 J22): e.Index は全項目の中の番号。以前はチェック済みの項目だけの配列をその番号で引いたので、別の結晶の Reserved を見ていた
        if (e.Index >= 0 && e.Index < checkedListBox1.Items.Count && checkedListBox1.Items[e.Index] is Crystal { Reserved: true }) // 261105Cl
            e.NewValue = CheckState.Checked;
    }

    private void buttonExpand_Click(object sender, EventArgs e) => ShowCrystalInformation = !showCrystalInformation;
}
