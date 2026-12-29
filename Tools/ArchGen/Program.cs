using System.Text;using System.Text.RegularExpressions;using Microsoft.CodeAnalysis;using Microsoft.CodeAnalysis.CSharp;using Microsoft.CodeAnalysis.CSharp.Syntax;
namespace ArchGen;
internal static class Program
{
    private const int RecommendedMaxLines = 300;
    private static readonly string[] IgnoredFolders = ["bin", "obj", ".godot"];

    private static int Main(string[] args)
    {
        string repoRoot = FindRepoRoot(Directory.GetCurrentDirectory());
        string srcDir = Path.Combine(repoRoot, "src");
        if (!Directory.Exists(srcDir))
        {
            Console.Error.WriteLine($"src directory not found at: {srcDir}");
            return 1;
        }

        string docsDir = Path.Combine(repoRoot, "docs");
        Directory.CreateDirectory(docsDir);
        string outputPath = Path.Combine(docsDir, "architecture.md");

        var files = Directory.GetFiles(srcDir, "*.cs", SearchOption.AllDirectories)
            .Where(p => !IsIgnoredPath(srcDir, p))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var parsedFiles = files.Select(path => ParseFile(repoRoot, path)).ToList();
        var allTypeNames = parsedFiles
            .SelectMany(f => f.Types.Select(t => t.Name))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var file in parsedFiles)
        {
            file.Dependencies = file.ReferencedIdentifiers
                .Where(id => allTypeNames.Contains(id) && file.Types.All(t => t.Name != id))
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        string markdown = BuildMarkdown(parsedFiles);
        File.WriteAllText(outputPath, markdown, new UTF8Encoding(false));

        Console.WriteLine($"Generated {outputPath} ({parsedFiles.Count} files, ~{markdown.Length / 3.3:F0} est. tokens).");
        return 0;
    }

    private static bool IsIgnoredPath(string rootDir, string fullPath)
    {
        string rel = Path.GetRelativePath(rootDir, fullPath);
        string[] parts = rel.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Any(part => IgnoredFolders.Contains(part, StringComparer.OrdinalIgnoreCase));
    }

    private static string FindRepoRoot(string startDir)
    {
        var dir = new DirectoryInfo(startDir);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                (File.Exists(Path.Combine(dir.FullName, "ToruVox.sln")) || Directory.Exists(Path.Combine(dir.FullName, "tools"))))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return startDir;
    }

    private static FileInfoModel ParseFile(string repoRoot, string fullPath)
    {
        string code = File.ReadAllText(fullPath);
        int lineCount = code.Split('\n').Length;
        string relPath = Path.GetRelativePath(repoRoot, fullPath).Replace('\\', '/');
        string module = Path.GetDirectoryName(relPath)?.Replace('\\', '/') ?? "src";

        SyntaxTree tree = CSharpSyntaxTree.ParseText(code);
        var root = tree.GetCompilationUnitRoot();

        var typeModels = new List<TypeInfoModel>();
        foreach (var typeDecl in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (typeDecl.Parent is TypeDeclarationSyntax && !HasPublicOrInternalModifier(typeDecl.Modifiers))
                continue;

            typeModels.Add(ExtractTypeInfo(typeDecl));
        }

        foreach (var enumDecl in root.DescendantNodes().OfType<EnumDeclarationSyntax>())
        {
            if (enumDecl.Parent is TypeDeclarationSyntax && !HasPublicOrInternalModifier(enumDecl.Modifiers))
                continue;

            string enumName = enumDecl.Identifier.Text;
            var members = enumDecl.Members.Select(m => m.Identifier.Text).ToList();
            typeModels.Add(new TypeInfoModel
            {
                Kind = "enum",
                Name = enumName,
                Signature = $"enum {enumName}",
                Summary = ExtractSummary(enumDecl),
                Members = new List<string> { $"values: {string.Join(", ", members)}" }
            });
        }

        var identifiers = root.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Select(id => id.Identifier.Text)
            .ToHashSet(StringComparer.Ordinal);

        return new FileInfoModel
        {
            RelativePath = relPath,
            Module = module,
            LineCount = lineCount,
            EstimatedTokens = (int)Math.Ceiling(code.Length / 3.3),
            Types = typeModels,
            ReferencedIdentifiers = identifiers
        };
    }

    private static TypeInfoModel ExtractTypeInfo(TypeDeclarationSyntax typeDecl)
    {
        string kind = typeDecl.Keyword.Text;
        string rawName = typeDecl.Identifier.Text;
        string fullName = rawName + (typeDecl.TypeParameterList?.ToString() ?? "");
        string baseTypes = typeDecl.BaseList != null
            ? " : " + string.Join(", ", typeDecl.BaseList.Types.Select(t => t.ToString()))
            : "";

        var members = new List<string>();

        foreach (var member in typeDecl.Members)
        {
            if (!IsPublicApi(member)) continue;

            switch (member)
            {
                case FieldDeclarationSyntax field:
                    string mods = string.Join(" ", field.Modifiers.Select(m => m.Text));
                    string vars = string.Join(", ", field.Declaration.Variables.Select(FormatVariable));
                    members.Add($"{mods} {field.Declaration.Type} {vars};");
                    break;

                case EventFieldDeclarationSyntax evField:
                    string evVars = string.Join(", ", evField.Declaration.Variables.Select(v => v.Identifier.Text));
                    members.Add($"event {evField.Declaration.Type} {evVars};");
                    break;

                case PropertyDeclarationSyntax prop:
                    var accessors = prop.AccessorList?.Accessors
                        .Where(a => !a.Modifiers.Any(m => m.IsKind(SyntaxKind.PrivateKeyword)))
                        .Select(a => a.Keyword.Text + ";") ?? Array.Empty<string>();
                    string accStr = prop.ExpressionBody != null ? "=> ..." : $"{{ {string.Join(" ", accessors)} }}";
                    members.Add($"{prop.Type} {prop.Identifier.Text} {accStr}");
                    break;

                case ConstructorDeclarationSyntax ctor:
                    members.Add($"{ctor.Identifier.Text}{NormalizeWhitespace(ctor.ParameterList.ToString())}");
                    break;

                case MethodDeclarationSyntax method:
                    string staticPrefix = method.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)) ? "static " : "";
                    string typeParams = method.TypeParameterList?.ToString() ?? "";
                    string paramList = NormalizeWhitespace(method.ParameterList.ToString());
                    members.Add($"{staticPrefix}{method.ReturnType} {method.Identifier.Text}{typeParams}{paramList}");
                    break;
            }
        }

        return new TypeInfoModel
        {
            Kind = kind,
            Name = rawName,
            Signature = $"{kind} {fullName}{baseTypes}",
            Summary = ExtractSummary(typeDecl),
            Members = members
        };
    }

    private static string FormatVariable(VariableDeclaratorSyntax v)
    {
        if (v.Initializer == null) return v.Identifier.Text;
        string initText = v.Initializer.Value.ToString();
        if (initText.Contains('\n') || initText.Length > 60)
            return $"{v.Identifier.Text} = ...";
        return $"{v.Identifier.Text} = {initText}";
    }

    private static string NormalizeWhitespace(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    private static bool IsPublicApi(MemberDeclarationSyntax member)
    {
        return member.Modifiers.Any(m =>
            m.IsKind(SyntaxKind.PublicKeyword) ||
            m.IsKind(SyntaxKind.ProtectedKeyword));
    }

    private static bool HasPublicOrInternalModifier(SyntaxTokenList modifiers)
    {
        return modifiers.Any(m =>
            m.IsKind(SyntaxKind.PublicKeyword) ||
            m.IsKind(SyntaxKind.InternalKeyword));
    }

    private static string ExtractSummary(SyntaxNode node)
    {
        var trivia = node.GetLeadingTrivia()
            .Select(t => t.GetStructure())
            .OfType<DocumentationCommentTriviaSyntax>()
            .FirstOrDefault();

        if (trivia == null) return "";

        string raw = trivia.ToString();
        var match = Regex.Match(raw, @"<summary>(.*?)</summary>", RegexOptions.Singleline);
        string text = match.Success ? match.Groups[1].Value : raw;
        text = Regex.Replace(text, @"^\s*///\s?", "", RegexOptions.Multiline);
        return NormalizeWhitespace(text);
    }

    private static string BuildMarkdown(List<FileInfoModel> files)
    {
        var sb = new StringBuilder();
        int totalLines = files.Sum(f => f.LineCount);
        int totalTokens = files.Sum(f => f.EstimatedTokens);

        sb.AppendLine("# ToruVox — Architecture Overview");
        sb.AppendLine();
        sb.AppendLine($"> Auto-generated by `tools/ArchGen`. Files: **{files.Count}** | Total Lines: **{totalLines}** | Est. Codebase Tokens: **~{totalTokens:N0}**");
        sb.AppendLine();

        sb.AppendLine("## 1. Module & File Map");
        sb.AppendLine();
        sb.AppendLine("| File | Lines | ~Tokens | Primary Types | Purpose |");
        sb.AppendLine("| :--- | :---: | :---: | :--- | :--- |");

        foreach (var f in files)
        {
            string warn = f.LineCount > RecommendedMaxLines ? " ⚠️" : "";
            string typeNames = f.Types.Count > 0 ? string.Join(", ", f.Types.Select(t => $"`{t.Name}`")) : "-";
            string summary = f.Types.Select(t => t.Summary).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
            sb.AppendLine($"| `{f.RelativePath}` | {f.LineCount}{warn} | {f.EstimatedTokens} | {typeNames} | {summary} |");
        }
        sb.AppendLine();

        sb.AppendLine("## 2. Dependency Graph");
        sb.AppendLine();
        sb.AppendLine("```mermaid");
        sb.AppendLine("graph TD");

        var edges = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var f in files)
        {
            var primaryType = f.Types.FirstOrDefault(t => t.Kind == "class") ?? f.Types.FirstOrDefault();
            if (primaryType == null || f.Dependencies.Count == 0) continue;

            string fromId = SanitizeId(primaryType.Name);
            foreach (var dep in f.Dependencies)
            {
                edges.Add($"    {fromId} --> {SanitizeId(dep)}");
            }
        }

        foreach (var edge in edges)
            sb.AppendLine(edge);

        sb.AppendLine("```");
        sb.AppendLine();

        sb.AppendLine("## 3. Public API & Contracts");
        sb.AppendLine();

        foreach (var group in files.GroupBy(f => f.Module))
        {
            sb.AppendLine($"### `{group.Key}`");
            sb.AppendLine();

            foreach (var f in group)
            {
                foreach (var t in f.Types)
                {
                    if (t.Members.Count == 0 && string.IsNullOrEmpty(t.Summary)) continue;

                    sb.AppendLine($"#### `{t.Signature}` (`{f.RelativePath}`)");
                    if (!string.IsNullOrEmpty(t.Summary))
                        sb.AppendLine($"*{t.Summary}*");

                    if (t.Members.Count > 0)
                    {
                        sb.AppendLine("```csharp");
                        foreach (var m in t.Members)
                            sb.AppendLine(m);
                        sb.AppendLine("```");
                    }
                    sb.AppendLine();
                }
            }
        }

        return sb.ToString();
    }

    private static string SanitizeId(string name) => Regex.Replace(name, @"[^a-zA-Z0-9_]", "_");

    private sealed class FileInfoModel
    {
        public string RelativePath { get; set; } = "";
        public string Module { get; set; } = "";
        public int LineCount { get; set; }
        public int EstimatedTokens { get; set; }
        public List<TypeInfoModel> Types { get; set; } = new();
        public HashSet<string> ReferencedIdentifiers { get; set; } = new();
        public List<string> Dependencies { get; set; } = new();
    }

    private sealed class TypeInfoModel
    {
        public string Kind { get; set; } = "";
        public string Name { get; set; } = "";
        public string Signature { get; set; } = "";
        public string Summary { get; set; } = "";
        public List<string> Members { get; set; } = new();
    }
}
