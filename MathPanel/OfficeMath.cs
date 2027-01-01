using System.Text;
using System.Xml.Linq;

namespace MathPanel;

// Only serialize the structure returned by the Windows recognizer. Skip RTF
// completely when a construct is unsupported, retaining MathML and Unicode.
internal static class OfficeMath
{
    public static string? Rtf(XElement formula)
    {
        try
        {
            string body = Node(formula);
            if (body.Length == 0) return null;
            return @"{\rtf1\ansi\deff0{\fonttbl{\f0 Cambria Math;}}\uc1\f0{\mmath{\*\moMath" + body + "}}}";
        }
        catch (NotSupportedException) { return null; }
    }

    static string Group(string control, string content) => @"{\" + control + " " + content + "}";
    static string Structure(string name, string body, string props = "") =>
        Group(name, Group(name + "Pr", props + @"{\mctrlPr\f0 }") + body);
    static string Node(XElement e)
    {
        string[] a = e.Elements().Select(Node).ToArray();
        return (e.Name.LocalName, a.Length) switch
        {
            ("math" or "mrow" or "mstyle", _) => string.Concat(a),
            ("mspace", _) => Run(" ", false),
            ("mi" or "mn" or "mo" or "mtext", 0) => Run(e.Value, e.Name.LocalName == "mi" && e.Value.Length == 1 && (string?)e.Attribute("mathvariant") != "normal"),
            ("mfrac", 2) when e.Attribute("linethickness") == null => Structure("mf", Group("mnum", a[0]) + Group("mden", a[1])),
            ("msup", 2) => Structure("msSup", Group("me", a[0]) + Group("msup", a[1])),
            ("msub", 2) => Structure("msSub", Group("me", a[0]) + Group("msub", a[1])),
            ("msubsup", 3) => Structure("msSubSup", Group("me", a[0]) + Group("msub", a[1]) + Group("msup", a[2])),
            ("msqrt", _) => Structure("mrad", Group("mdeg", "") + Group("me", string.Concat(a)), @"{\mdegHide1}"),
            ("mroot", 2) => Structure("mrad", Group("mdeg", a[1]) + Group("me", a[0])),
            _ => throw new NotSupportedException()
        };
    }

    static string Run(string value, bool italic)
    {
        var b = new StringBuilder(italic ? @"{\mr\mscr0\msty2 " : @"{\mr\mscr0\msty0 ");
        foreach (char c in value)
        {
            if (c is '\\' or '{' or '}') b.Append('\\').Append(c);
            else if (c is >= ' ' and <= '~') b.Append(c);
            else b.Append(@"\u").Append((short)c).Append('?');
        }
        return b.Append('}').ToString();
    }
}
