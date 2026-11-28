using System.Collections.Concurrent;

namespace SpaceBattle.Core;

public static class AdapterFactoryGenerator
{
    private static readonly ConcurrentDictionary<Type, Type> _factoryTypes = new();
    private static readonly object _buildLock = new();

    public static Type GenerateFactory(Type interfaceType)
    {
        if (!interfaceType.IsInterface)
        {
            throw new ArgumentException($"Type '{interfaceType.Name}' is not an interface", nameof(interfaceType));
        }

        if (_factoryTypes.TryGetValue(interfaceType, out var cachedType))
        {
            return cachedType;
        }

        lock (_buildLock)
        {
            if (_factoryTypes.TryGetValue(interfaceType, out cachedType))
            {
                return cachedType;
            }

            var type = AdapterTemplateCompiler.GetFactoryType(interfaceType);
            _factoryTypes[interfaceType] = type;
            return type;
        }
    }

    public static IAdapterFactory<T> CreateFactory<T>()
    {
        var factoryType = GenerateFactory(typeof(T));
        return (IAdapterFactory<T>)Activator.CreateInstance(factoryType)!;
    }

    public static object CreateFactory(Type interfaceType)
    {
        var factoryType = GenerateFactory(interfaceType);
        return Activator.CreateInstance(factoryType)!;
    }
}
