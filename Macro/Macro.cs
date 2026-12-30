using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;

namespace Crystallography.Controls;

// 260414Cl 全面改修:
//  旧版は [Serializable] + Clipboard.SetDataObject(trigger) で送信していたが、
//  .NET 9 以降 WinForms Clipboard の BinaryFormatter ベース経路が廃止されサイレント
//  失敗していた (csproj の EnableUnsafeBinaryFormatterSerialization は .NET 9 以降 no-op)。
//
//  対策: DataObject を継承し、コンストラクタ内で自身を JSON シリアライズして byte[] を
//  format=typeof(MacroTrigger).FullName で SetData する。これにより呼び出し側
//  (IPAnalyzer など) は従来通り `Clipboard.SetDataObject(new MacroTrigger(...))` だけで
//  済み、IPAnalyzer 本体のコードを 1 行も触らずに済む。
//
//  受信側 (PDIndexer) は GetData(typeof(MacroTrigger)) で byte[] を受け取って
//  MacroTrigger.Deserialize(byte[]) で復元する 
public class MacroTrigger : DataObject
{
    public string Target { get; set; }
    public bool Debug { get; set; }
    public string MacroName { get; set; }
    public object[] Obj { get; set; }

    // 260414Cl JSON デシリアライズ用 parameterless ctor
    public MacroTrigger() { }

    public MacroTrigger(string target, bool debug, object[] obj, string macroName = "")
    {
        Target = target;
        Debug = debug;
        Obj = obj;
        MacroName = macroName;

        // 自身を JSON 化して byte[] として登録。
        // クリップボード経由の cross-process 転送で受信側はこの byte[] を受け取る。
        SetData(typeof(MacroTrigger), Serialize());
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = false };

    /// <summary>JSON シリアライズ。クリップボード SetData の中身として使う。</summary>
    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(this, JsonOpts);

    /// <summary>
    /// JSON byte[] から <see cref="MacroTrigger"/> を復元する。
    /// JSON で復元すると <see cref="Obj"/> 配列要素は <see cref="JsonElement"/> になるため
    /// プリミティブ型へ戻す。
    /// </summary>
    public static MacroTrigger Deserialize(byte[] json)
    {
        var t = JsonSerializer.Deserialize<MacroTrigger>(json, JsonOpts);
        if (t?.Obj != null)
        {
            for (int i = 0; i < t.Obj.Length; i++)
            {
                if (t.Obj[i] is JsonElement e)
                {
                    t.Obj[i] = e.ValueKind switch
                    {
                        //JsonValueKind.Number => e.TryGetInt64(out var l) ? l : e.GetDouble(), // 261231Cl 変更前
                        JsonValueKind.Number => e.TryGetInt64(out var l) ? (object)l : e.GetDouble(), // 261231Cl 変更: 整数は整数のまま (以前は条件式の型が double に決まり、いつも double になっていた)
                        JsonValueKind.String => e.GetString(),
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        JsonValueKind.Null => null,
                        _ => e.ToString()
                    };
                }
            }
        }
        return t;
    }
}

//[Serializable] // 261111Cl 変更前: BinaryFormatter 用の印。.NET 9+ では BinaryFormatter が無く、この型を直列化する経路も無い (マクロの保存は XmlSerializer の List<string>、送信は MacroTrigger の JSON)
public class MacroBase
{
    // mainObject は派生クラス側 (PDIndexer / ReciPro / IPAnalyzer の Macro) から
    // FormMain インスタンスを保持するために使われる。dynamic は scope object 経由で
    // SetMacroToMenu を呼ぶための簡易ディスパッチ用。完全 typed 化はスコープ外。
    public dynamic mainObject;
    public string ScopeName = "";
    public List<string> help = [];
    public string[] Help => [.. help];

    public MacroBase(dynamic _main, string scopeName)
    {
        mainObject = _main;
        ScopeName = scopeName;
    }

    // 260414Cl virtual 化 (旧: 非 virtual)。FormMacro.obj が MacroBase 型に
    // なったあとも、IPAnalyzer 側 Macro が override で固有処理を維持できるように。
    public virtual void SetMacroToMenu(string[] name) => mainObject.SetMacroToMenu(name);

    // 260414Cl 追加 サンプルマクロ。FormMacro の「Show samples」(checkBoxSamples) を入れている間、
    // この一覧を読み取り専用で表示する。各アプリの Macro 派生クラスで override して初心者向けテンプレを
    // 提供できる。既定では空。各要素は (名前, コード本体) の tuple。(261230Cl 訂正)
    public virtual (string name, string body)[] SampleMacros => [];
}

//[Serializable] // 261111Cl 変更前: BinaryFormatter 用の印。.NET 9+ では BinaryFormatter が無く、この型を直列化する経路も無い (マクロの保存は XmlSerializer の List<string>、送信は MacroTrigger の JSON)。MacroSub は Control を持つのでそもそも直列化できない
public class MacroSub(Control _context)
{
    private readonly Control context = _context;

    // 260414Cl 全面整理:
    // 旧: Execute<Type>(Expression<Func<Type>>), Execute(Expression<Action>),
    //     Execute<Type>(Delegate), Execute(Delegate), 静的バリアント, params 付き等
    //     計 8 オーバーロードを定義していたが、実際に呼ばれていたのは Expression 版のみ。
    //     Func<T> / Action 版を併存させると lambda 引数で CS0121 曖昧性エラーになるため、
    //     Expression 版を撤去し以下 2 つに集約する。

    public T Execute<T>(Func<T> func)
        //=> context.InvokeRequired ? (T)context.Invoke(func) : func(); // 261111Cl 変更前
        => context.InvokeRequired ? context.Invoke(func) : func(); // 261111Cl 変更: 型付きの Invoke<T>(Func<T>) (中で同じ Invoke を呼んでキャストする。意味は同じ)

    public void Execute(Action action)
    {
        if (context.InvokeRequired)
            context.Invoke(action);
        else
            action();
    }
}

#region HelpAttribute

[AttributeUsage(AttributeTargets.All)]
public class HelpAttribute(string text, string arg = "") : Attribute
{
    public string Text = text;
    public string Argument = arg;

    public static List<string> GenerateHelpText(Type type, string name)
    {
        var strList = new List<string>();

        // 260414Cl name が null/空 の場合 "PDI..MethodName" のような空セクションが
        // 出ないよう連結を調整。root クラス自身に対しても呼べるようになった。
        // 260717Cl: Replace は不一致時 no-op のため Contains ガードは冗長 (出力不変)。
        var ns = (type.Namespace ?? "").Replace("PDIndexer", "PDI").Replace("IPAnalyzer", "IPA");
        var header = string.IsNullOrEmpty(name) ? ns + "." : ns + "." + name + ".";

        // 260717Cl: GetCustomAttribute の重複呼び出し (プロパティ 2 回・メソッド 3 回) を 1 回に集約 (出力不変)。
        foreach (var (p, attr) in type.GetProperties().Select(e => (e, Attr: e.GetCustomAttribute<HelpAttribute>())).Where(t => t.Attr != null))
            strList.Add(header + p.Name + "#" + attr.Text);
        foreach (var (m, attr) in type.GetMethods().Select(e => (e, Attr: e.GetCustomAttribute<HelpAttribute>())).Where(t => t.Attr != null && !t.e.IsSpecialName))
            strList.Add(header + m.Name + "(" + attr.Argument + ")#" + attr.Text);

        return strList;
    }
}

#endregion
