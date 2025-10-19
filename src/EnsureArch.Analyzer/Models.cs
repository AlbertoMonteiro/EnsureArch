namespace EnsureArch.Analyzer;

public record ArchitectureModel(string BaseNamespace, List<DependencyRule> Rules);

public record DependencyRule(string On, List<string> Allow);
