using System.Collections.Concurrent;

namespace SpaceBattle.Core;

public static class AdapterGenerator
{
    private static readonly ConcurrentDictionary<Type, Type> _adapterTypes = new();
    private static readonly object _buildLock = new();

    public static Type GenerateAdapter(Type interfaceType)
    {
        if (!interfaceType.IsInterface)
        {
            throw new ArgumentException($"Type '{interfaceType.Name}' is not an interface", nameof(interfaceType));
        }

        if (_adapterTypes.TryGetValue(interfaceType, out var cachedType))
        {
            return cachedType;
        }

        lock (_buildLock)
        {
            if (_adapterTypes.TryGetValue(interfaceType, out cachedType))
            {
                return cachedType;
            }

            var type = AdapterTemplateCompiler.GetAdapterType(interfaceType);
            _adapterTypes[interfaceType] = type;
            return type;
        }
    }

    public static T CreateAdapter<T>(IGameItem item)
    {
        var adapterType = GenerateAdapter(typeof(T));
        return (T)Activator.CreateInstance(adapterType, item)!;
    }
}
