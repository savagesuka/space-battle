using SpaceBattle.Game;
using Xunit;

namespace SpaceBattle.Tests;

public class CommonTypesTests
{
    #region Angle

    [Fact]
    public void Angle_Constructor_WithDenominator_Valid()
    {
        var angle = new Angle(5, 8);
        Assert.Equal(5, angle.Numerator);
    }

    [Fact]
    public void Angle_Constructor_WithDenominator_Invalid()
    {
        Assert.Throws<ArgumentException>(() => new Angle(5, 7));
    }

    [Fact]
    public void Angle_Equality_SameValues()
    {
        var a = new Angle(3);
        var b = new Angle(3);
        Assert.True(a == b);
        Assert.False(a != b);
    }

    [Fact]
    public void Angle_Equality_Null()
    {
        Angle? a = null;
        Angle b = new Angle(3);
#pragma warning disable CS8604
        Assert.False(a == b);
        Assert.True(a != b);
        Assert.False(b == a);
        Assert.True(b != a);
#pragma warning restore CS8604
    }

    [Fact]
    public void Angle_Equals_NullObject_ReturnsFalse()
    {
        var angle = new Angle(3);
        Assert.False(angle.Equals((object?)null));
    }

    [Fact]
    public void Angle_GetHashCode_SameForEqualAngles()
    {
        var a = new Angle(3);
        var b = new Angle(3);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Angle_Mod_WithNegativeValue()
    {
        var angle = new Angle(-1);
        Assert.Equal(7, angle.Numerator);
    }

    [Fact]
    public void Angle_SinCos_AndImplicitOperator()
    {
        var angle = new Angle(0);
        Assert.Equal(0.0, angle.Sin(), 5);
        Assert.Equal(1.0, angle.Cos(), 5);

        double value = angle;
        Assert.Equal(0.0, value, 5);
    }

    #endregion

    #region NVector

    [Fact]
    public void NVector_Add_DifferentDimensions_Throws()
    {
        var a = new NVector(1, 2);
        var b = new NVector(1, 2, 3);
        Assert.Throws<ArgumentException>(() => a + b);
    }

    [Fact]
    public void NVector_Equals_SameReference()
    {
        var a = new NVector(1, 2);
        Assert.True(a.Equals((object)a));
    }

    [Fact]
    public void NVector_Equals_DifferentType()
    {
        var a = new NVector(1, 2);
        Assert.False(a.Equals("not a vector"));
    }

    [Fact]
    public void NVector_GetHashCode_SameForEqualVectors()
    {
        var a = new NVector(1, 2);
        var b = new NVector(1, 2);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void NVector_EqualityOperators()
    {
        var a = new NVector(1, 2);
        var b = new NVector(1, 2);
        var c = new NVector(2, 2);

        Assert.True(a == b);
        Assert.False(a == c);
        Assert.False(a != b);
        Assert.True(a != c);
    }

    #endregion
}
