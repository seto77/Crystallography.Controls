// 261219Cl 追加 (新規ファイル)
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.Text;
using System.Windows.Forms;
using static Crystallography.Localization;

namespace Crystallography.Controls;

/// <summary>
/// 261219Cl 追加: 表の書き出し。独自の ContextMenuStrip を持たない表の右クリックに「表をコピー」「表を CSV で保存」を出す。
/// <para>CSV は、ほかのソフトで読み直す数値のための形にする: RFC 4180 の引用、数値はカルチャによらず小数点 '.' で丸めない ("R")、
/// 列名は英語 (UI の言語によらない)、先頭に計算の条件を "# " で始まる行で書く、UTF-8 (BOM 付き。Excel で文字化けしない)。
/// 見えている行と列だけを、表示の順で書く。</para>
/// <para>生の値は、画面の表示と同じ数 (表示の桁の範囲で一致) のときだけ使う。CellFormatting で単位を換算して見せている列などで、
/// 画面と食い違う値を書かないため。英語の列名も、実行中に見出しが書き換えられていない (resx のまま) ときだけ使う。</para>
/// <para>クリップボードへのコピーは、画面に見えているとおり (表示の書式・UI の言語) のタブ区切り。</para>
/// </summary>
public partial class DpiAwareDataGridView
{
    private ContextMenuStrip exportMenu;
    private ToolStripMenuItem exportCopyItem, exportSaveCsvItem;

    /// <summary>右クリックで「表をコピー」「表を CSV で保存」を出すか。261219Cl 追加。</summary>
    [DefaultValue(true), Category("Behavior")]
    [Description("右クリックで「表をコピー」「表を CSV で保存」を表示します。ContextMenuStrip を独自に設定した場合は表示されません。")]
    public bool EnableTableExportMenu { get; set; } = true;

    /// <summary>CSV を保存する前に呼ばれる。計算の条件の注記 (Comments) と既定のファイル名 (FileName) を足せる。261219Cl 追加。</summary>
    public event EventHandler<TableCsvExportEventArgs> CsvExporting;

    /// <summary>自前の右クリックメニューを持つ派生 (MiniTable) は true にして、ここのメニューを出さない。</summary>
    protected virtual bool HasOwnContextMenu => false;

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Right || !EnableTableExportMenu || HasOwnContextMenu || ContextMenuStrip != null || DesignMode || Columns.Count == 0)
            return;
        if (exportMenu == null)
        {
            exportCopyItem = new ToolStripMenuItem();
            exportCopyItem.Click += (_, _) =>
            {
                var text = ToTabSeparatedText();
                if (text.Length > 0) Clipboard.SetText(text);
            };
            exportSaveCsvItem = new ToolStripMenuItem();
            exportSaveCsvItem.Click += (_, _) => SaveCsvWithDialog();
            exportMenu = new ContextMenuStrip { ShowImageMargin = false, ShowItemToolTips = true };
            exportMenu.Items.AddRange([exportCopyItem, exportSaveCsvItem]);
            Disposed += (_, _) => exportMenu.Dispose(); // デザイナ所有でないので自前で破棄
        }
        // 文言は開くたびに設定し直す (実行時の言語の切り替えに追従)
        exportCopyItem.Text = Loc(en: "Copy table", ja: "表をコピー", de: "Tabelle kopieren", fr: "Copier le tableau", es: "Copiar tabla", pt: "Copiar tabela", it: "Copia tabella", ru: "Копировать таблицу", zhHans: "复制表格", zhHant: "複製表格", ko: "표 복사");
        exportCopyItem.ToolTipText = Loc(
            en: "Copy all rows and the shown columns as tab-separated text, as displayed.\r\nYou can paste it into Excel.",
            ja: "すべての行と表示中の列を、画面の表示どおりのタブ区切りテキストでコピーします。\r\nExcel に貼り付けられます。",
            de: "Alle Zeilen und die angezeigten Spalten wie dargestellt als tabulatorgetrennten Text kopieren.\r\nSie können ihn in Excel einfügen.",
            fr: "Copier toutes les lignes et les colonnes affichées en texte séparé par des tabulations, tel qu'affiché.\r\nVous pouvez le coller dans Excel.",
            es: "Copia todas las filas y las columnas mostradas como texto separado por tabulaciones, tal como se ven.\r\nPuede pegarlo en Excel.",
            pt: "Copia todas as linhas e as colunas exibidas como texto separado por tabulações, como mostrado.\r\nPode colá-lo no Excel.",
            it: "Copia tutte le righe e le colonne visualizzate come testo separato da tabulazioni, così come appaiono.\r\nPuoi incollarlo in Excel.",
            ru: "Копирует все строки и показанные столбцы как текст с разделителями-табуляциями, как на экране.\r\nЕго можно вставить в Excel.",
            zhHans: "将所有行和显示的列按屏幕显示复制为制表符分隔的文本。\r\n可以粘贴到 Excel。",
            zhHant: "將所有列與顯示中的欄依畫面顯示複製為定位字元分隔的文字。\r\n可以貼到 Excel。",
            ko: "모든 행과 표시된 열을 화면에 보이는 대로 탭으로 구분된 텍스트로 복사합니다.\r\nExcel에 붙여 넣을 수 있습니다.");
        exportSaveCsvItem.Text = Loc(en: "Save table as CSV...", ja: "表を CSV で保存...", de: "Tabelle als CSV speichern...", fr: "Enregistrer le tableau en CSV...", es: "Guardar tabla como CSV...", pt: "Salvar tabela como CSV...", it: "Salva tabella come CSV...", ru: "Сохранить таблицу как CSV...", zhHans: "将表格保存为 CSV...", zhHant: "將表格儲存為 CSV...", ko: "표를 CSV로 저장...");
        exportSaveCsvItem.ToolTipText = CsvToolTip;
        exportCopyItem.Enabled = exportSaveCsvItem.Enabled = ExportRows().Any();
        exportMenu.Show(this, e.Location);
    }

    /// <summary>「表を CSV で保存」のツールチップ (MiniTable のメニューでも使う)。</summary>
    protected static string CsvToolTip => Loc(
        en: "Save all rows and the shown columns to a CSV file for other software:\r\nnumbers in full precision with '.' as the decimal point, English column names,\r\nand the conditions in the first lines (starting with #).",
        ja: "すべての行と表示中の列を、ほかのソフトで読む CSV ファイルに保存します:\r\n数値は丸めずに小数点 '.' で、列名は英語で書き、\r\n先頭の # で始まる行に条件を書きます。",
        de: "Alle Zeilen und die angezeigten Spalten für andere Programme als CSV-Datei speichern:\r\nZahlen in voller Genauigkeit mit '.' als Dezimalzeichen, englische Spaltennamen\r\nund die Bedingungen in den ersten Zeilen (beginnend mit #).",
        fr: "Enregistrer toutes les lignes et les colonnes affichées dans un fichier CSV pour d'autres logiciels :\r\nnombres en pleine précision avec '.' comme séparateur décimal, noms de colonnes en anglais\r\net conditions dans les premières lignes (commençant par #).",
        es: "Guarda todas las filas y las columnas mostradas en un archivo CSV para otros programas:\r\nnúmeros con precisión completa y '.' como separador decimal, nombres de columna en inglés\r\ny las condiciones en las primeras líneas (que empiezan por #).",
        pt: "Salva todas as linhas e as colunas exibidas em um arquivo CSV para outros programas:\r\nnúmeros com precisão total e '.' como separador decimal, nomes de colunas em inglês\r\ne as condições nas primeiras linhas (começando com #).",
        it: "Salva tutte le righe e le colonne visualizzate in un file CSV per altri programmi:\r\nnumeri a piena precisione con '.' come separatore decimale, nomi delle colonne in inglese\r\ne le condizioni nelle prime righe (che iniziano con #).",
        ru: "Сохраняет все строки и показанные столбцы в CSV-файл для других программ:\r\nчисла с полной точностью и точкой '.' в качестве десятичного разделителя, имена столбцов на английском\r\nи условия в первых строках (начинаются с #).",
        zhHans: "将所有行和显示的列保存为供其他软件使用的 CSV 文件:\r\n数值不舍入、小数点为 '.'，列名为英文，\r\n开头以 # 起始的行记录条件。",
        zhHant: "將所有列與顯示中的欄儲存為供其他軟體使用的 CSV 檔:\r\n數值不捨入、小數點為 '.'，欄名為英文，\r\n開頭以 # 起始的行記錄條件。",
        ko: "모든 행과 표시된 열을 다른 소프트웨어용 CSV 파일로 저장합니다:\r\n숫자는 반올림하지 않고 소수점 '.'으로, 열 이름은 영어로 쓰고,\r\n# 로 시작하는 첫 줄들에 조건을 기록합니다.");

    /// <summary>見えている行と列を、画面の表示どおりのタブ区切りにする (見出しは UI の言語)。</summary>
    public string ToTabSeparatedText()
    {
        var cols = ExportColumns();
        if (cols.Length == 0) return "";
        var sb = new StringBuilder();
        sb.AppendLine(string.Join("\t", cols.Select(c => Flat(c.HeaderText))));
        foreach (var row in ExportRows())
            sb.AppendLine(string.Join("\t", cols.Select(c => Flat(Convert.ToString(row.Cells[c.Index].FormattedValue)))));
        return sb.ToString();
    }

    /// <summary>見えている行と列を CSV にする。comments は先頭に "# " を付けて 1 行ずつ書く。</summary>
    public string ToCsv(IEnumerable<string> comments = null)
    {
        var cols = ExportColumns();
        var sb = new StringBuilder();
        foreach (var comment in comments ?? [])
            sb.Append("# ").Append(Flat(comment)).Append("\r\n");
        sb.Append(string.Join(",", cols.Select(c => Quote(CsvHeader(c))))).Append("\r\n");
        foreach (var row in ExportRows())
            sb.Append(string.Join(",", cols.Select(c => Quote(CsvCellText(row.Cells[c.Index]))))).Append("\r\n");
        return sb.ToString();
    }

    /// <summary>保存のダイアログを出して CSV を書く。<see cref="CsvExporting"/> で条件の注記と既定のファイル名を集める。</summary>
    public bool SaveCsvWithDialog()
    {
        var args = new TableCsvExportEventArgs();
        args.Comments.Add($"{Application.ProductName} {Application.ProductVersion.Split('+')[0]}, {DateTime.Now:yyyy-MM-dd HH:mm}");
        CsvExporting?.Invoke(this, args);
        var name = string.IsNullOrWhiteSpace(args.FileName) ? FindForm()?.Text : args.FileName;
        if (string.IsNullOrWhiteSpace(name)) name = "table";
        name = string.Concat(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
        using var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? name : name + ".csv" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return false;
        // File.WriteAllText(dlg.FileName, ToCsv(args.Comments), new UTF8Encoding(true));
        // 261220Ch: BOM を保ち、書き込みが完了してから置き換える。
        if (XYFile.SaveReplacing(dlg.FileName, fs =>
        {
            using var writer = new StreamWriter(fs, new UTF8Encoding(true));
            writer.Write(ToCsv(args.Comments));
        })) return true;
        MessageBox.Show(FindForm(), Loc(en: "Could not save the CSV file.", ja: "CSV ファイルを保存できませんでした。", de: "CSV-Datei konnte nicht gespeichert werden.",
            fr: "Impossible d’enregistrer le fichier CSV.", es: "No se pudo guardar el archivo CSV.", pt: "Não foi possível salvar o arquivo CSV.",
            it: "Impossibile salvare il file CSV.", ru: "Не удалось сохранить файл CSV.", zhHans: "无法保存 CSV 文件。", zhHant: "無法儲存 CSV 檔案。", ko: "CSV 파일을 저장할 수 없습니다.")
            + Environment.NewLine + dlg.FileName, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        return false;
    }

    private DataGridViewColumn[] ExportColumns()
        => [.. Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c is not DataGridViewImageColumn and not DataGridViewButtonColumn).OrderBy(c => c.DisplayIndex)];

    private IEnumerable<DataGridViewRow> ExportRows() => Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow && r.Visible);

    /// <summary>CSV のセルの文字列。数の値は、表示と同じ数のときだけ丸めずに書く。派生 (MiniTable の LaTeX のセル) で変えられる。</summary>
    protected virtual string CsvCellText(DataGridViewCell cell)
    {
        var shown = Flat(Convert.ToString(cell.FormattedValue));
        double? raw = cell.Value switch
        {
            double d => d,
            float f => f,
            decimal m => (double)m,
            int or long or short or byte or uint or ulong or ushort or sbyte => Convert.ToDouble(cell.Value, CultureInfo.InvariantCulture),
            _ => null,
        };
        if (raw is not { } v) return cell.Value is string s ? Flat(s) : shown;
        if (!SameNumber(v, shown)) return InvariantNumber(shown); // 表示のときに換算している列など
        return cell.Value switch
        {
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            float f => f.ToString("R", CultureInfo.InvariantCulture),
            _ => Convert.ToString(cell.Value, CultureInfo.InvariantCulture),
        };
    }

    /// <summary>表示の文字列が、生の値と表示の桁の範囲で同じ数か。</summary>
    private static bool SameNumber(double raw, string shown)
    {
        if (!double.TryParse(shown, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var v)) return false;
        //if (double.IsNaN(raw) || double.IsInfinity(raw)) return v.Equals(raw); // 261230Cl 変更前
        if (!double.IsFinite(raw)) return v.Equals(raw); // 261230Cl 変更
        double tolerance;
        if (shown.Contains('e', StringComparison.OrdinalIgnoreCase)) // 指数表記は仮数の桁で
        {
            var mantissa = shown[..shown.IndexOfAny(['e', 'E'])];
            var sep = mantissa.IndexOf(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal);
            int digits = sep < 0 ? 0 : mantissa.Length - sep - 1;
            tolerance = Math.Abs(v) * 0.5 * Math.Pow(10, -digits);
        }
        else
        {
            var sep = shown.IndexOf(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal);
            tolerance = 0.5 * Math.Pow(10, -(sep < 0 ? 0 : shown.Length - sep - 1));
        }
        return Math.Abs(v - raw) <= tolerance * 1.000001 + 1e-12 * Math.Abs(raw);
    }

    /// <summary>表示の文字列が数なら、小数点 '.' の表記に直す (表示のカルチャの小数点が ',' のときのため)。数でなければそのまま。</summary>
    private static string InvariantNumber(string shown)
        => double.TryParse(shown, NumberStyles.Float, CultureInfo.CurrentCulture, out var v) ? v.ToString("R", CultureInfo.InvariantCulture) : shown;

    /// <summary>列名。見出しが resx のまま (実行中に書き換えていない) なら英語 (既定の resx) の見出しを、そうでなければ今の見出しを使う。</summary>
    private string CsvHeader(DataGridViewColumn c)
    {
        var key = c.Name + ".HeaderText";
        for (var p = Parent; p != null; p = p.Parent)
        {
            if (p is not (UserControl or Form)) continue;
            try
            {
                var rm = new ComponentResourceManager(p.GetType());
                var current = rm.GetString(key, CultureInfo.CurrentUICulture);
                if (current == null) continue;
                var english = rm.GetString(key, CultureInfo.InvariantCulture);
                return Flat(current == c.HeaderText && !string.IsNullOrEmpty(english) ? english : c.HeaderText);
            }
            catch (MissingManifestResourceException) { }
        }
        return Flat(c.HeaderText);
    }

    private static string Flat(string s) => (s ?? "").ReplaceLineEndings(" ");

    /// <summary>RFC 4180: カンマ・引用符・改行・前後の空白を含むときだけ引用符で囲み、中の引用符は二重にする。</summary>
    private static string Quote(string s)
        => s.Length > 0 && (s.IndexOfAny([',', '"', '\r', '\n']) >= 0 || char.IsWhiteSpace(s[0]) || char.IsWhiteSpace(s[^1])) ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
}

/// <summary>261219Cl 追加: 表を CSV で保存する前に、条件の注記と既定のファイル名を足すための引数。</summary>
public class TableCsvExportEventArgs : EventArgs
{
    /// <summary>先頭に "# " を付けて 1 行ずつ書く注記 (最初の行はアプリの名前・版・日時)。</summary>
    public List<string> Comments { get; } = [];

    /// <summary>保存のダイアログの既定のファイル名。空ならフォームの題名。</summary>
    public string FileName { get; set; }
}
