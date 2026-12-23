using System.Text.RegularExpressions;
using AdrMcp.Interfaces;
using AdrMcp.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AdrMcp.Services;

/// <summary>
/// Resolves a C# <c>code_refs</c> symbol against the declarations parsed from the referenced file
/// (syntax tree only: no MSBuild, no semantic model). A symbol is live when a declared qualified
/// name equals it or ends with it as a dotted suffix. Trade-off: a symbol declared in another file
/// (partial types, inherited or extension members, aliases) cannot be seen, so the ref must point at
/// the declaring file. Non-<c>.cs</c> refs and refs without a symbol go to the fallback provider.
/// </summary>
public sealed partial class RoslynCodeLinkProvider(FileSystemCodeLinkProvider fallback) : ICodeLinkProvider
{
    public string Name => "roslyn";

    public bool Resolves(CodeRef reference, string repoRoot)
    {
        if (string.IsNullOrWhiteSpace(reference.Symbol)
            || !reference.Path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            return fallback.Resolves(reference, repoRoot);

        var full = Path.IsPathRooted(reference.Path) ? reference.Path : Path.Combine(repoRoot, reference.Path);
        string text;
        try
        {
            if (!File.Exists(full))
                return false;
            text = File.ReadAllText(full);
        }
        catch { return false; }

        var symbol = Normalize(reference.Symbol);
        if (symbol.Length == 0)
            return false;
        // ponytail: re-parses the file per CodeRef; cache trees per path if find_stale_adrs gets slow on large corpora
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        return DeclaredNames(root).Any(n => n == symbol || n.EndsWith("." + symbol, StringComparison.Ordinal));
    }

    private static string Normalize(string symbol)
    {
        var s = symbol.Trim();
        if (s.StartsWith("global::", StringComparison.Ordinal))
            s = s["global::".Length..];
        int paren = s.IndexOf('(');
        if (paren >= 0)
            s = s[..paren];
        // peel innermost generic argument lists until none are left (handles nested `Foo<List<int>>`)
        for (string prev = ""; prev != s;)
        { prev = s; s = GenericArgs().Replace(s, ""); }
        return s.Trim();
    }

    private static IEnumerable<string> DeclaredNames(SyntaxNode root)
    {
        foreach (var node in root.DescendantNodes())
        {
            switch (node)
            {
                case BaseTypeDeclarationSyntax t:
                    yield return Qualify(node, t.Identifier.ValueText);
                    break;
                case DelegateDeclarationSyntax d:
                    yield return Qualify(node, d.Identifier.ValueText);
                    break;
                case MethodDeclarationSyntax m:
                    yield return Qualify(node, m.Identifier.ValueText);
                    break;
                case PropertyDeclarationSyntax p:
                    yield return Qualify(node, p.Identifier.ValueText);
                    break;
                case EventDeclarationSyntax e:
                    yield return Qualify(node, e.Identifier.ValueText);
                    break;
                case EnumMemberDeclarationSyntax em:
                    yield return Qualify(node, em.Identifier.ValueText);
                    break;
                case BaseFieldDeclarationSyntax f:
                    foreach (var v in f.Declaration.Variables)
                        yield return Qualify(node, v.Identifier.ValueText);
                    break;
            }
            if (node is RecordDeclarationSyntax { ParameterList: { } pl } rec)
                foreach (var prm in pl.Parameters)
                    yield return Qualify(rec, prm.Identifier.ValueText, includeSelf: true);
        }
    }

    /// <summary>Enclosing namespaces and types (outermost first) plus the name; the node itself counts as enclosing when <paramref name="includeSelf"/>.</summary>
    private static string Qualify(SyntaxNode node, string name, bool includeSelf = false)
    {
        var parts = new List<string>();
        foreach (var a in includeSelf ? node.AncestorsAndSelf() : node.Ancestors())
        {
            if (a is BaseTypeDeclarationSyntax t)
                parts.Add(t.Identifier.ValueText);
            else if (a is BaseNamespaceDeclarationSyntax ns)
                parts.Add(ns.Name.ToString());
        }
        parts.Reverse();
        parts.Add(name);
        return string.Join('.', parts);
    }

    [GeneratedRegex("<[^<>]*>")]
    private static partial Regex GenericArgs();
}
