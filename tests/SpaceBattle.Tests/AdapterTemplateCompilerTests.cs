using System.Reflection;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using Xunit;

namespace SpaceBattle.Tests;

public class AdapterTemplateCompilerTests
{
    public interface INestedInterface
    {
        int Value { get; set; }
    }

    public AdapterTemplateCompilerTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.AdapterTemplateCompilerTests+INestedInterface.Value",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Value"))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.AdapterTemplateCompilerTests+INestedInterface.Value.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("Value", args[1]);
                return new ActionCommand(() => { });
            })
        ).Execute();
    }

    [Fact]
    public void GeneratedAdapter_NestedInterface_ImplementsInterface()
    {
        var adapterType = AdapterGenerator.GenerateAdapter(typeof(INestedInterface));
        Assert.True(typeof(INestedInterface).IsAssignableFrom(adapterType));

        var item = new GameItem();
        item.SetValue("Value", 99);
        var adapter = (INestedInterface)Activator.CreateInstance(adapterType, item)!;
        Assert.Equal(99, adapter.Value);
    }


    [Fact]
    public void LoadTemplate_Throws_WhenTemplateMissing()
    {
        var rendererType = typeof(AdapterGenerator).Assembly
            .GetType("SpaceBattle.Core.AdapterTemplateRenderer")!;
        var loadMethod = rendererType.GetMethod("LoadTemplate", BindingFlags.NonPublic | BindingFlags.Static)!;

        var ex = Assert.Throws<TargetInvocationException>(() =>
            loadMethod.Invoke(null, ["Missing.txt"]));

        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("Template 'Missing.txt' not found", ex.InnerException!.Message);
    }

    [Fact]
    public void RuntimeCompiler_Throws_WhenSourceIsInvalid()
    {
        var compilerType = typeof(AdapterGenerator).Assembly
            .GetType("SpaceBattle.Core.AdapterTemplateCompiler+RuntimeCompiler")!;
        var compileMethod = compilerType.GetMethod("Compile", BindingFlags.Public | BindingFlags.Static)!;

        var ex = Assert.Throws<TargetInvocationException>(() =>
            compileMethod.Invoke(null, [typeof(INestedInterface), "this is not valid C#"]));

        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("compilation failed", ex.InnerException!.Message, StringComparison.OrdinalIgnoreCase);
    }
}
