using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Crystallography.Controls;

// 261231Cl 追加 (作者の決定): キー操作の共通の仕組み。
//   共有側に置くのは、定義の型 (ShortcutCommand)・配送・衝突の検査だけ。どのキーで何をするかは、アプリが一覧を作って ShortcutRouter.Commands に入れる
//   (共有の部品に既定のキーを書くと、姉妹アプリに意図しないキーが増える)。一覧が空なら何もしない。
//   配送の入口は FormBase.ProcessCmdKey。フォーカスのある部品が先に受け、受けなかったキーだけがここへ来る。

/// <summary>キーに割り当てた操作 1 つ</summary>
public sealed class ShortcutCommand
{
    /// <summary>対象を入れた名前 (例 "crystal.rotate")</summary>
    public required string Id { get; init; }

    /// <summary>修飾キーも含めたキー。どれか 1 つと完全に一致したときに働く</summary>
    public required Keys[] Keys { get; init; }

    /// <summary>働くウィンドウの型。null ならすべてのウィンドウ (Except を除く)</summary>
    public Type[] Forms { get; init; }

    /// <summary>働かないウィンドウの型</summary>
    public Type[] Except { get; init; } = [];

    /// <summary>キーを押し続けたときに繰り返すか</summary>
    public bool Repeat { get; init; }

    /// <summary>実行する操作。いまは使えないときに false を返すと、キーは元の部品へ渡る。
    /// null は、メニューの ShortcutKeys など、ほかの仕組みが受けるキー (一覧と衝突の検査のために並べる)</summary>
    public Func<FormBase, Keys, bool> Execute { get; init; }

    public bool AppliesTo(Type form) => (Forms == null || Forms.Any(t => t.IsAssignableFrom(form))) && !Except.Any(t => t.IsAssignableFrom(form));
}

/// <summary>キーから操作への配送</summary>
public static class ShortcutRouter
{
    /// <summary>キーに割り当てた操作の一覧。アプリが起動時に 1 回入れる</summary>
    public static IReadOnlyList<ShortcutCommand> Commands { get; set; } = [];

    /// <summary>そのウィンドウでそのキーが受け持つ操作 (無ければ null)</summary>
    public static ShortcutCommand Find(Type form, Keys keyData) => Commands.FirstOrDefault(c => c.Keys.Contains(keyData) && c.AppliesTo(form));

    /// <summary>FormBase.ProcessCmdKey から呼ぶ。キーを使ったら true。モーダルのダイアログ (後ろのウィンドウを動かさないため) と、表のセルの編集中 (表が先にキーを使うため) は働かない</summary>
    internal static bool Process(FormBase form, in Message msg, Keys keyData)
    {
        if (Commands.Count == 0 || form.Modal || Control.FromChildHandle(msg.HWnd) is IDataGridViewEditingControl
            || Find(form.GetType(), keyData) is not { Execute: not null } command) return false;
        // lParam の bit 30 = 押し続けによる繰り返し
        return !command.Repeat && ((long)msg.LParam & 1 << 30) != 0 || command.Execute(form, keyData);
    }

    /// <summary>同じウィンドウで同じキーを取り合う組。一覧は、これが空になるように作る (優先順位では解決しない)</summary>
    public static IEnumerable<string> FindConflicts(IReadOnlyList<ShortcutCommand> commands)
    {
        for (int i = 0; i < commands.Count; i++)
            for (int j = 0; j < i; j++)
            {
                var (a, b) = (commands[i], commands[j]);
                bool overlap = (a.Forms, b.Forms) switch
                {
                    (null, null) => true,
                    (null, _) => b.Forms.Any(a.AppliesTo),
                    _ => a.Forms.Any(b.AppliesTo),
                };
                if (overlap)
                    foreach (var key in a.Keys.Intersect(b.Keys))
                        yield return $"{b.Id} / {a.Id}: {key}";
            }
    }
}
