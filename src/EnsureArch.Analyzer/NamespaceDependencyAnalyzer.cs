using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace EnsureArch.Analyzer;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class NamespaceDependencyAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        id: "ARCH001",
        title: "Violação de dependência entre namespaces",
        messageFormat: "O namespace '{0}' não pode depender de '{1}' segundo architecture.json",
        category: "Arquitetura",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(AnalyzeCompilation);
    }

    private void AnalyzeCompilation(CompilationStartAnalysisContext context)
    {
        var architecture = LoadArchitecture(context.Options);
        if (architecture == null) return;

        var namespaceToLayer = architecture.Rules
            .ToDictionary(x => $"{architecture.BaseNamespace}.{x.On}", x => x);

        context.RegisterSyntaxNodeAction(ctx =>
        {
            if (ctx.Node is UsingDirectiveSyntax { Name: { } @namespace } usingDirective)
            {
                var sourceNamespace = ctx.Node.SyntaxTree.GetRoot().DescendantNodes()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .FirstOrDefault()?.Name.ToString();

                var targetNamespace = @namespace.ToString();

                DependencyRule? fromLayer = null;

                if (sourceNamespace is null)
                    fromLayer = null;
                else if (namespaceToLayer.ContainsKey(sourceNamespace))
                    fromLayer = namespaceToLayer[sourceNamespace];
                else if (namespaceToLayer.FirstOrDefault(x => x.Key.StartsWith(targetNamespace)) is { } the)
                    fromLayer = the.Value;

                if (fromLayer is null)
                    return;

                var allowed = fromLayer.Allow.Select(x => $"{architecture.BaseNamespace}.{x}") ?? [];

                if (!allowed.Contains(targetNamespace))
                {
                    var diagnostic = Diagnostic.Create(Rule, usingDirective.GetLocation(), sourceNamespace, targetNamespace);
                    ctx.ReportDiagnostic(diagnostic);
                }
            }
        }, SyntaxKind.UsingDirective);
    }

    public static ArchitectureModel? LoadArchitecture(AnalyzerOptions options)
    {
        var file = options.AdditionalFiles.FirstOrDefault(f => f.Path.EndsWith("architecture.json"));
        if (file == null) return null;

        using var fileStream = new FileStream(file.Path, FileMode.Open);

        var deserializer = System.Text.Json.JsonSerializer.Deserialize<ArchitectureModel>(fileStream, System.Text.Json.JsonSerializerOptions.Web);
        return deserializer;
    }
}