using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SpaceBattle.Core;

internal sealed class CompiledAdapterTypes(Type adapterType, Type factoryType)
{
    public Type AdapterType { get; } = adapterType;
    public Type FactoryType { get; } = factoryType;
}

internal static class AdapterTemplateCompiler
{
    private static readonly ConcurrentDictionary<Type, CompiledAdapterTypes> _compiledTypes = new();

    public static Type GetAdapterType(Type interfaceType)
    {
        return GetCompiledTypes(interfaceType).AdapterType;
    }

    public static Type GetFactoryType(Type interfaceType)
    {
        return GetCompiledTypes(interfaceType).FactoryType;
    }

    private static CompiledAdapterTypes GetCompiledTypes(Type interfaceType)
    {
        return _compiledTypes.GetOrAdd(interfaceType, static type =>
        {
            var source = AdapterTemplateRenderer.Render(type);
            var assembly = RuntimeCompiler.Compile(type, source);

            var adapterType = assembly.GetType($"SpaceBattle.GeneratedAdapters.{type.Name}Adapter")!;
            var factoryType = assembly.GetType($"SpaceBattle.GeneratedAdapters.{type.Name}AdapterFactory")!;

            return new CompiledAdapterTypes(adapterType, factoryType);
        });
    }

    private static class RuntimeCompiler
    {
        public static Assembly Compile(Type interfaceType, string source)
        {
            var syntaxTree = CSharpSyntaxTree.ParseText(source);
            var assemblyName = $"SpaceBattle.GeneratedAdapterFactories.{interfaceType.Name}.{Guid.NewGuid():N}";

            var references = GetMetadataReferences();

            var options = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release,
                nullableContextOptions: NullableContextOptions.Enable);

            var compilation = CSharpCompilation.Create(assemblyName, new[] { syntaxTree }, references, options);

            using var ms = new MemoryStream();
            var result = compilation.Emit(ms);

            if (!result.Success)
            {
                var errors = result.Diagnostics
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
                    .Select(d => d.ToString());
                throw new InvalidOperationException(
                    $"Adapter compilation failed for '{interfaceType.Name}': {string.Join(Environment.NewLine, errors)}");
            }

            ms.Seek(0, SeekOrigin.Begin);
            return Assembly.Load(ms.ToArray());
        }

        private static IEnumerable<MetadataReference> GetMetadataReferences()
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location));

            foreach (var assembly in assemblies)
            {
                yield return MetadataReference.CreateFromFile(assembly.Location);
            }
        }
    }
}

internal static class AdapterTemplateRenderer
{
    private static readonly string _adapterTemplate = LoadTemplate("AdapterAndFactory.txt");
    private static readonly string _propertyTemplate = LoadTemplate("Property.txt");
    private static readonly string _setterTemplate = LoadTemplate("PropertySetter.txt");

    public static string Render(Type interfaceType)
    {
        var properties = new StringBuilder();
        foreach (var property in interfaceType.GetProperties())
        {
            properties.AppendLine(RenderProperty(property));
        }

        return _adapterTemplate
            .Replace("{{ADAPTER_TYPE_NAME}}", $"{interfaceType.Name}Adapter")
            .Replace("{{FACTORY_TYPE_NAME}}", $"{interfaceType.Name}AdapterFactory")
            .Replace("{{INTERFACE_FULL_NAME}}", CSharpTypeName(interfaceType))
            .Replace("{{PROPERTIES}}", properties.ToString().TrimEnd());
    }

    private static string RenderProperty(PropertyInfo property)
    {
        var dependencyKey = GetDependencyKey(property);
        var setter = property.CanWrite
            ? _setterTemplate.Replace("{{DEPENDENCY_KEY}}", dependencyKey)
            : string.Empty;

        return _propertyTemplate
            .Replace("{{PROPERTY_TYPE}}", CSharpTypeName(property.PropertyType))
            .Replace("{{PROPERTY_NAME}}", property.Name)
            .Replace("{{DEPENDENCY_KEY}}", dependencyKey)
            .Replace("{{SETTER}}", setter);
    }

    private static string GetDependencyKey(PropertyInfo property)
    {
        var attr = property.GetCustomAttribute<DependencyAttribute>();
        if (attr != null)
        {
            return attr.DependencyKey;
        }

        return $"{property.DeclaringType!.FullName}.{property.Name}";
    }

    private static string CSharpTypeName(Type type)
    {
        if (type.IsNested)
        {
            return $"{CSharpTypeName(type.DeclaringType!)}.{type.Name}";
        }

        return type.FullName!.Replace('+', '.');
    }

    private static string LoadTemplate(string name)
    {
        var assembly = typeof(AdapterTemplateRenderer).Assembly;
        var resourceName = $"SpaceBattle.Core.Adapters.Templates.{name}";
        var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Template '{name}' not found.");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
