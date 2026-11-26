// Formats C# sources and proves that a formatting change touched whitespace only.
//
//   format <files...>      Reformat files in place (one statement per line, 4-space indent).
//   verify <git-ref>       Compare every Assets/**/*.cs with <git-ref>. Fails if any token,
//                          comment or preprocessor directive differs.
//
// Both commands run once per preprocessor symbol set so that #if/#else branches are all covered.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Formatting;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

#pragma warning disable CS0618 // Legacy option keys are the simplest way to configure AdhocWorkspace.

static class Program
{
    static readonly string[][] SymbolSets =
    {
        new[] { "UNITY_EDITOR", "UNITY_6000_6_OR_NEWER" },
        new[] { "UNITY_EDITOR" },
        new string[0],
    };

    // Vendored file installed from outside; keep its original layout.
    static readonly string[] Excluded = { "Assets/Editor/PrefabForge/" };

    static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "format")
        {
            foreach (var file in args.Skip(1))
                FormatFile(file);
            return 0;
        }
        if (args.Length == 2 && args[0] == "verify")
            return Verify(args[1]);
        Console.WriteLine("usage: format <files...> | verify <git-ref>");
        return 2;
    }

    static void FormatFile(string path)
    {
        var bytes = File.ReadAllBytes(path);
        bool bom = bytes.Length > 2 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var text = File.ReadAllText(path);
        foreach (var symbols in SymbolSets.Take(2))
            text = Format(text, symbols);
        File.WriteAllText(path, text, new UTF8Encoding(bom));
    }

    static string Format(string source, string[] symbols)
    {
        var root = CSharpSyntaxTree.ParseText(source, Options(symbols)).GetRoot();
        root = new LineSplitter().Visit(root);
        var workspace = new AdhocWorkspace();
        var options = workspace.Options
            .WithChangedOption(CSharpFormattingOptions.WrappingPreserveSingleLine, false)
            .WithChangedOption(CSharpFormattingOptions.WrappingKeepStatementsOnSingleLine, false)
            .WithChangedOption(FormattingOptions.UseTabs, LanguageNames.CSharp, false)
            .WithChangedOption(FormattingOptions.IndentationSize, LanguageNames.CSharp, 4)
            .WithChangedOption(FormattingOptions.NewLine, LanguageNames.CSharp, "\n");
        return Formatter.Format(root, workspace, options).ToFullString();
    }

    static int Verify(string gitRef)
    {
        var files = Git("ls-files", "Assets/*.cs")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(f => !Excluded.Any(f.StartsWith))
            .ToList();
        int failures = 0;
        foreach (var file in files)
        {
            var before = Git("show", gitRef + ":" + file);
            var after = File.ReadAllText(file);
            foreach (var symbols in SymbolSets)
            {
                var difference = FirstDifference(before, after, symbols);
                if (difference == null)
                    continue;
                failures++;
                Console.WriteLine("FAIL " + file + " [" + string.Join(";", symbols) + "] " + difference);
            }
        }
        Console.WriteLine(failures == 0
            ? "PASS " + files.Count + " files x " + SymbolSets.Length + " symbol sets: tokens, comments and directives unchanged"
            : "FAIL " + failures + " file/symbol combinations differ");
        return failures == 0 ? 0 : 1;
    }

    static string FirstDifference(string before, string after, string[] symbols)
    {
        var errors = CSharpSyntaxTree.ParseText(after, Options(symbols)).GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
            return "parse error: " + errors[0];
        var a = Signature(before, symbols).ToList();
        var b = Signature(after, symbols).ToList();
        for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
        {
            var x = i < a.Count ? a[i] : "<end>";
            var y = i < b.Count ? b[i] : "<end>";
            if (x != y)
                return "token " + i + ": [" + x + "] -> [" + y + "]";
        }
        return null;
    }

    // Every token plus every non-whitespace trivia. Disabled #if text is compared without whitespace.
    static IEnumerable<string> Signature(string source, string[] symbols)
    {
        var root = CSharpSyntaxTree.ParseText(source, Options(symbols)).GetRoot();
        foreach (var token in root.DescendantTokens(_ => true, true))
        {
            foreach (var trivia in token.LeadingTrivia.Concat(token.TrailingTrivia))
            {
                if (trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia))
                    continue;
                if (trivia.HasStructure)
                {
                    foreach (var inner in trivia.GetStructure().DescendantTokens(_ => true, true))
                        yield return "directive " + inner.Kind() + " " + inner.Text;
                }
                else if (trivia.IsKind(SyntaxKind.DisabledTextTrivia))
                    yield return "disabled " + new string(trivia.ToString().Where(c => !char.IsWhiteSpace(c)).ToArray());
                else
                    yield return "trivia " + trivia.Kind() + " " + trivia.ToString().Trim();
            }
            yield return token.Kind() + " " + token.Text;
        }
    }

    static CSharpParseOptions Options(string[] symbols) =>
        new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Parse, SourceCodeKind.Regular, symbols);

    static string Git(params string[] args)
    {
        var info = new ProcessStartInfo("git") { RedirectStandardOutput = true, UseShellExecute = false, StandardOutputEncoding = new UTF8Encoding(false) };
        foreach (var arg in args)
            info.ArgumentList.Add(arg);
        using var process = Process.Start(info);
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("git " + string.Join(" ", args) + " failed");
        return output;
    }

    // Puts each member, statement, switch section and accessor body on its own line,
    // and leaves one blank line before methods, properties and nested types.
    sealed class LineSplitter : CSharpSyntaxRewriter
    {
        public LineSplitter() : base(true) { }

        public override SyntaxNode Visit(SyntaxNode node)
        {
            if (node == null)
                return null;
            bool ownLine = node is MemberDeclarationSyntax
                || (node is StatementSyntax && (node.Parent is BlockSyntax || node.Parent is SwitchSectionSyntax))
                || node is SwitchSectionSyntax
                || (node is AccessorDeclarationSyntax accessor && accessor.Body != null);
            bool needsBreak = ownLine && !StartsLine(node.GetFirstToken());
            bool needsBlank = NeedsBlankLine(node);
            var result = base.Visit(node);
            if (needsBreak)
                result = PrependNewLine(result);
            if (needsBlank)
                result = PrependNewLine(result);
            return result;
        }

        static bool StartsLine(SyntaxToken first)
        {
            var previous = first.GetPreviousToken();
            return previous.RawKind == 0
                || previous.TrailingTrivia.Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia))
                || first.LeadingTrivia.Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
        }

        static bool NeedsBlankLine(SyntaxNode node)
        {
            if (!(node is MemberDeclarationSyntax member) || node is FieldDeclarationSyntax
                || node is EnumMemberDeclarationSyntax || node is BaseNamespaceDeclarationSyntax)
                return false;
            var siblings = node.Parent is TypeDeclarationSyntax type ? type.Members
                : node.Parent is BaseNamespaceDeclarationSyntax ns ? ns.Members
                : default;
            if (siblings.IndexOf(member) <= 0)
                return false;
            var first = node.GetFirstToken();
            int lineBreaks = first.LeadingTrivia
                .TakeWhile(t => t.IsKind(SyntaxKind.EndOfLineTrivia) || t.IsKind(SyntaxKind.WhitespaceTrivia))
                .Count(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
            if (first.GetPreviousToken().TrailingTrivia.Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia)))
                lineBreaks++;
            return lineBreaks < 2;
        }

        static SyntaxNode PrependNewLine(SyntaxNode node)
        {
            var first = node.GetFirstToken();
            return node.ReplaceToken(first, first.WithLeadingTrivia(first.LeadingTrivia.Insert(0, SyntaxFactory.EndOfLine("\n"))));
        }
    }
}
