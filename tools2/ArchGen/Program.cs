using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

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

        // Собираем исходники из src и (опционально) папки mods
        var sourceRoots = new List<string> { srcDir };
        string modsDir = Path.Combine(repoRoot, "mods");
        if (Directory.Exists(modsDir))
            sourceRoots.Add(modsDir);

        string docsDir = Path.Combine(repoRoot, "docs");
        Directory.CreateDirectory(docsDir);
        string outputPath = Path.Combine(docsDir, "architecture.md");

        var files = sourceRoots
            .SelectMany(root => Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(p => !IsIgnoredPath(root, p)))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var parsedFiles = files.Select(path => ParseFile(repoRoot, path)).ToList();

        // Карта соответствия: имя типа -> имя корневого проекта (Core, Base, Client, или имя мода)
        var typeToProject = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in parsedFiles)
        {
            foreach (var type in file.Types)
            {
                typeToProject.TryAdd(type.Name, file.Project);
            }
        }

        foreach (var file in parsedFiles)
        {
            file.Dependencies = file.ReferencedIdentifiers
                .Where(id => typeToProject.ContainsKey(id) && file.Types.All(t => t.Name != id))
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        string markdown = BuildMarkdown(parsedFiles, typeToProject);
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
        string project = ExtractProjectName(relPath);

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
                Members = [$"values: {string.Join(", ", members)}"]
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
            Project = project,
            LineCount = lineCount,
            EstimatedTokens = (int)Math.Ceiling(code.Length / 3.3),
            Types = typeModels,
            ReferencedIdentifiers = identifiers
        };
    }

    private static string ExtractProjectName(string relPath)
    {
        // Например: "src/Client/Player/ClientPlayerController.cs" -> "Client"
        // Например: "mods/MyMod/SomeClass.cs" -> "MyMod"
        string[] parts = relPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && (parts[0] == "src" || parts[0] == "mods"))
            return parts[1];
        return parts[0];
    }

    private static TypeInfoModel ExtractTypeInfo(TypeDeclarationSyntax typeDecl)
    {
        // Для record struct / record class учитываем оба ключевых слова
        string kind = typeDecl is RecordDeclarationSyntax rec && rec.ClassOrStructKeyword.Text != ""
            ? $"record {rec.ClassOrStructKeyword.Text}"
            : typeDecl.Keyword.Text;

        string rawName = typeDecl.Identifier.Text;
        string fullName = rawName + (typeDecl.TypeParameterList?.ToString() ?? "");

        // Позиционные параметры для record (например: record MovePlayerCommand(WorldEntityPos Pos, float Yaw))
        string primaryParams = typeDecl.ParameterList != null
            ? NormalizeWhitespace(typeDecl.ParameterList.ToString())
            : "";

        string baseTypes = typeDecl.BaseList != null
            ? " : " + string.Join(", ", typeDecl.BaseList.Types.Select(t => t.ToString()))
            : "";

        bool isInterface = typeDecl is InterfaceDeclarationSyntax;
        bool isPartial = typeDecl.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword));
        var members = new List<string>();

        foreach (var member in typeDecl.Members)
        {
            // В интерфейсах все члены по умолчанию публичные без ключевого слова public.
            // В partial-классах показываем также internal методы (но не private), чтобы вторичные файлы не были пустыми.
            if (!isInterface && !IsPublicApi(member))
            {
                if (!isPartial || member is FieldDeclarationSyntax || !IsInternalApi(member))
                    continue;
            }

            switch (member)
            {
                case FieldDeclarationSyntax field:
                    string mods = string.Join(" ", field.Modifiers.Select(m => m.Text));
                    string vars = string.Join(", ", field.Declaration.Variables.Select(FormatVariable));
                    members.Add($"{mods} {field.Declaration.Type} {vars};".Trim());
                    break;

                case EventFieldDeclarationSyntax evField:
                    string evVars = string.Join(", ", evField.Declaration.Variables.Select(v => v.Identifier.Text));
                    members.Add($"event {evField.Declaration.Type} {evVars};");
                    break;

                case PropertyDeclarationSyntax prop:
                    var accessors = prop.AccessorList?.Accessors
                        .Where(a => !a.Modifiers.Any(m => m.IsKind(SyntaxKind.PrivateKeyword)))
                        .Select(a => a.Keyword.Text + ";") ?? Array.Empty<string>();
                    string accStr = prop.ExpressionBody != null ? "{ get; }" : $"{{ {string.Join(" ", accessors)} }}";
                    members.Add($"{prop.Type} {prop.Identifier.Text} {accStr}");
                    break;

                case ConstructorDeclarationSyntax ctor:
                    members.Add($"{ctor.Identifier.Text}{NormalizeWhitespace(ctor.ParameterList.ToString())}");
                    break;

                case MethodDeclarationSyntax method:
                    string accessPrefix = (!isInterface && !IsPublicApi(method))
                        ? string.Join(" ", method.Modifiers.Where(m => m.IsKind(SyntaxKind.InternalKeyword)).Select(m => m.Text)) + " "
                        : "";
                    string staticPrefix = method.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)) ? "static " : "";
                    string typeParams = method.TypeParameterList?.ToString() ?? "";
                    string paramList = NormalizeWhitespace(method.ParameterList.ToString());
                    members.Add($"{accessPrefix}{staticPrefix}{method.ReturnType} {method.Identifier.Text}{typeParams}{paramList}".Trim());
                    break;
            }
        }

        return new TypeInfoModel
        {
            Kind = kind,
            Name = rawName,
            Signature = $"{kind} {fullName}{primaryParams}{baseTypes}",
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

    private static bool IsInternalApi(MemberDeclarationSyntax member)
    {
        return member.Modifiers.Any(m => m.IsKind(SyntaxKind.InternalKeyword));
    }

    private static bool HasPublicOrInternalModifier(SyntaxTokenList modifiers)
    {
        return modifiers.Any(m =>
            m.IsKind(SyntaxKind.PublicKeyword) ||
            m.IsKind(SyntaxKind.InternalKeyword));
    }

    private static string ExtractSummary(SyntaxNode node)
    {
        var triviaList = node.GetFirstToken().LeadingTrivia;

        if (!triviaList.Any(t => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                                 t.IsKind(SyntaxKind.SingleLineCommentTrivia)))
        {
            if (node.Parent is BaseNamespaceDeclarationSyntax ns && ns.Members.FirstOrDefault() == node)
            {
                triviaList = ns.GetFirstToken().LeadingTrivia;
            }
        }

        var docTrivia = triviaList
            .Select(t => t.GetStructure())
            .OfType<DocumentationCommentTriviaSyntax>()
            .FirstOrDefault();

        if (docTrivia != null)
        {
            string raw = docTrivia.ToString();
            var match = Regex.Match(raw, @"<summary>(.*?)</summary>", RegexOptions.Singleline);
            string text = match.Success ? match.Groups[1].Value : raw;
            text = Regex.Replace(text, @"^\s*///\s?", "", RegexOptions.Multiline);
            return NormalizeWhitespace(text);
        }

        // Фоллбэк: обычный комментарий // перед объявлением типа
        var singleComments = triviaList
            .Where(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia))
            .Select(t => t.ToString().TrimStart('/').Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s) && !s.StartsWith("<auto-generated"));

        return NormalizeWhitespace(string.Join(" ", singleComments));
    }

    private static string BuildMarkdown(List<FileInfoModel> files, Dictionary<string, string> typeToProject)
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

        sb.AppendLine("## 2. Dependency Graphs");
        sb.AppendLine();

        // Упорядочиваем проекты: сначала Core, затем остальные по алфавиту
        var projects = files
            .Select(f => f.Project)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p == "Core" ? 0 : 1)
            .ThenBy(p => p, StringComparer.Ordinal)
            .ToList();

        foreach (var project in projects)
        {
            var projectFiles = files.Where(f => f.Project == project).ToList();
            var internalNodes = new SortedSet<string>(StringComparer.Ordinal);
            var coreApiNodes = new SortedSet<string>(StringComparer.Ordinal);
            var otherExternalNodes = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            var edges = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var f in projectFiles)
            {
                var primaryType = f.Types.FirstOrDefault(t => t.Kind is "class" or "interface") ?? f.Types.FirstOrDefault();
                if (primaryType == null || f.Dependencies.Count == 0) continue;

                string fromId = SanitizeId(primaryType.Name);
                internalNodes.Add(fromId);

                foreach (var dep in f.Dependencies)
                {
                    string depId = SanitizeId(dep);
                    string depProject = typeToProject.GetValueOrDefault(dep, "External");

                    if (depProject == project)
                    {
                        internalNodes.Add(depId);
                    }
                    else if (depProject == "Core")
                    {
                        coreApiNodes.Add(depId);
                    }
                    else
                    {
                        if (!otherExternalNodes.TryGetValue(depProject, out var set))
                        {
                            set = new SortedSet<string>(StringComparer.Ordinal);
                            otherExternalNodes[depProject] = set;
                        }
                        set.Add(depId);
                    }

                    edges.Add($"    {fromId} --> {depId}");
                }
            }

            if (edges.Count == 0) continue;

            sb.AppendLine($"### {project}");
            sb.AppendLine();
            sb.AppendLine("```mermaid");
            sb.AppendLine("graph TD");

            if (project == "Core")
            {
                foreach (var edge in edges)
                    sb.AppendLine(edge);
            }
            else
            {
                string safeProjectId = SanitizeId(project);
                sb.AppendLine($"    subgraph {safeProjectId}_Internal [\"{project} (Internal)\"]");
                foreach (var node in internalNodes)
                    sb.AppendLine($"        {node}");
                sb.AppendLine("    end");

                if (coreApiNodes.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("    subgraph Core_API [\"Core (API & Types)\"]");
                    foreach (var node in coreApiNodes)
                        sb.AppendLine($"        {node}");
                    sb.AppendLine("    end");
                }

                foreach (var (extProject, nodes) in otherExternalNodes.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                {
                    string safeExtId = SanitizeId(extProject);
                    sb.AppendLine();
                    sb.AppendLine($"    subgraph {safeExtId}_Ext [\"{extProject} (External)\"]");
                    foreach (var node in nodes)
                        sb.AppendLine($"        {node}");
                    sb.AppendLine("    end");
                }

                sb.AppendLine();
                foreach (var edge in edges)
                    sb.AppendLine(edge);
            }

            sb.AppendLine("```");
            sb.AppendLine();
        }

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
                    // Не пропускаем интерфейсы, пустые record/struct-маркеры и типы с параметрами
                    bool isContractType = t.Kind is "interface" or "struct" || t.Kind.StartsWith("record");
                    if (!isContractType && t.Members.Count == 0 && string.IsNullOrEmpty(t.Summary))
                        continue;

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
        public string Project { get; set; } = "";
        public int LineCount { get; set; }
        public int EstimatedTokens { get; set; }
        public List<TypeInfoModel> Types { get; set; } = [];
        public HashSet<string> ReferencedIdentifiers { get; set; } = [];
        public List<string> Dependencies { get; set; } = [];
    }

    private sealed class TypeInfoModel
    {
        public string Kind { get; set; } = "";
        public string Name { get; set; } = "";
        public string Signature { get; set; } = "";
        public string Summary { get; set; } = "";
        public List<string> Members { get; set; } = [];
    }
}
