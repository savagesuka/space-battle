using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Emit;
using SpaceBattle;

namespace SpaceBattle.Core;

public static class AdapterGenerator
{
    private static readonly ConcurrentDictionary<Type, Type> _adapterTypes = new();
    private static readonly object _buildLock = new();
    private static readonly AssemblyBuilder _assemblyBuilder;
    private static readonly ModuleBuilder _moduleBuilder;

    static AdapterGenerator()
    {
        var assemblyName = new AssemblyName("SpaceBattle.GeneratedAdapters");
        _assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
        _moduleBuilder = _assemblyBuilder.DefineDynamicModule("AdaptersModule");
    }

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

            var type = BuildAdapterType(interfaceType);
            _adapterTypes[interfaceType] = type;
            return type;
        }
    }

    public static T CreateAdapter<T>(IGameItem item)
    {
        var adapterType = GenerateAdapter(typeof(T));
        return (T)Activator.CreateInstance(adapterType, item)!;
    }

    private static Type BuildAdapterType(Type interfaceType)
    {
        var typeName = $"{interfaceType.Name}Adapter";
        var typeBuilder = _moduleBuilder.DefineType(
            typeName,
            TypeAttributes.Public | TypeAttributes.Class,
            typeof(object),
            new[] { interfaceType });

        var itemField = typeBuilder.DefineField(
            "_item",
            typeof(IGameItem),
            FieldAttributes.Private | FieldAttributes.InitOnly);

        BuildConstructor(typeBuilder, itemField);

        foreach (var property in interfaceType.GetProperties())
        {
            BuildProperty(typeBuilder, property, itemField);
        }

        return typeBuilder.CreateTypeInfo()!.AsType();
    }

    private static void BuildConstructor(TypeBuilder typeBuilder, FieldBuilder itemField)
    {
        var ctor = typeBuilder.DefineConstructor(
            MethodAttributes.Public,
            CallingConventions.Standard,
            new[] { typeof(IGameItem) });

        var il = ctor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Stfld, itemField);
        il.Emit(OpCodes.Ret);
    }

    private static void BuildProperty(TypeBuilder typeBuilder, PropertyInfo property, FieldBuilder itemField)
    {
        var propertyBuilder = typeBuilder.DefineProperty(
            property.Name,
            property.Attributes,
            property.PropertyType,
            Type.EmptyTypes);

        var dependencyKey = GetDependencyKey(property);

        if (property.CanRead)
        {
            var getter = typeBuilder.DefineMethod(
                $"get_{property.Name}",
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
                property.PropertyType,
                Type.EmptyTypes);

            EmitGetter(getter.GetILGenerator(), property.PropertyType, dependencyKey, itemField);
            propertyBuilder.SetGetMethod(getter);
            typeBuilder.DefineMethodOverride(getter, property.GetMethod!);
        }

        if (property.CanWrite)
        {
            var setter = typeBuilder.DefineMethod(
                $"set_{property.Name}",
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
                null,
                new[] { property.PropertyType });

            EmitSetter(setter.GetILGenerator(), property.PropertyType, dependencyKey, itemField);
            propertyBuilder.SetSetMethod(setter);
            typeBuilder.DefineMethodOverride(setter, property.SetMethod!);
        }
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

    private static void EmitGetter(ILGenerator il, Type propertyType, string dependencyKey, FieldInfo itemField)
    {
        var resolveMethod = typeof(Ioc).GetMethods()
            .First(m => m.Name == "Resolve" && m.IsGenericMethodDefinition)
            .MakeGenericMethod(propertyType);

        il.Emit(OpCodes.Ldstr, dependencyKey);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Newarr, typeof(object));
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, itemField);
        il.Emit(OpCodes.Stelem_Ref);
        il.Emit(OpCodes.Call, resolveMethod);
        il.Emit(OpCodes.Ret);
    }

    private static void EmitSetter(ILGenerator il, Type propertyType, string dependencyKey, FieldInfo itemField)
    {
        var resolveMethod = typeof(Ioc).GetMethods()
            .First(m => m.Name == "Resolve" && m.IsGenericMethodDefinition)
            .MakeGenericMethod(typeof(ICommand));

        il.Emit(OpCodes.Ldstr, $"{dependencyKey}.Set");
        il.Emit(OpCodes.Ldc_I4_2);
        il.Emit(OpCodes.Newarr, typeof(object));

        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, itemField);
        il.Emit(OpCodes.Stelem_Ref);

        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Ldarg_1);
        if (propertyType.IsValueType)
        {
            il.Emit(OpCodes.Box, propertyType);
        }
        il.Emit(OpCodes.Stelem_Ref);

        il.Emit(OpCodes.Call, resolveMethod);
        il.Emit(OpCodes.Callvirt, typeof(ICommand).GetMethod("Execute")!);
        il.Emit(OpCodes.Ret);
    }
}
