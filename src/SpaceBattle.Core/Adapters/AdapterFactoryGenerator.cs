using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Emit;
using SpaceBattle;

namespace SpaceBattle.Core;

public static class AdapterFactoryGenerator
{
    private static readonly ConcurrentDictionary<Type, Type> _factoryTypes = new();
    private static readonly object _buildLock = new();
    private static readonly AssemblyBuilder _assemblyBuilder;
    private static readonly ModuleBuilder _moduleBuilder;

    static AdapterFactoryGenerator()
    {
        var assemblyName = new AssemblyName("SpaceBattle.GeneratedAdapterFactories");
        _assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
        _moduleBuilder = _assemblyBuilder.DefineDynamicModule("AdapterFactoriesModule");
    }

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

            var type = BuildFactoryType(interfaceType);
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

    private static Type BuildFactoryType(Type interfaceType)
    {
        var adapterType = AdapterGenerator.GenerateAdapter(interfaceType);
        var factoryInterface = typeof(IAdapterFactory<>).MakeGenericType(interfaceType);

        var typeName = $"{interfaceType.Name}AdapterFactory";
        var typeBuilder = _moduleBuilder.DefineType(
            typeName,
            TypeAttributes.Public | TypeAttributes.Class,
            typeof(object),
            new[] { factoryInterface });

        var createMethod = factoryInterface.GetMethod("Create")!;
        var methodBuilder = typeBuilder.DefineMethod(
            "Create",
            MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig,
            interfaceType,
            new[] { typeof(IGameItem) });

        var il = methodBuilder.GetILGenerator();
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Newobj, adapterType.GetConstructor(new[] { typeof(IGameItem) })!);
        il.Emit(OpCodes.Ret);

        typeBuilder.DefineMethodOverride(methodBuilder, createMethod);

        return typeBuilder.CreateTypeInfo()!.AsType();
    }
}
