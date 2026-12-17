using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Tests;

public sealed class Vec3Tests
{
    [Fact]
    public void MagnitudeAndDistance_AreEuclidean()
    {
        var v = new Vec3(3f, 4f, 0f);

        Assert.Equal(5f, v.Magnitude, 4);
        Assert.Equal(25f, v.SqrMagnitude, 4);
        Assert.Equal(5f, Vec3.Distance(Vec3.Zero, v), 4);
    }

    [Fact]
    public void Normalize_ReturnsUnitOrZero()
    {
        Assert.Equal(1f, new Vec3(0f, 0f, 9f).Normalized.Magnitude, 4);
        Assert.Equal(Vec3.Zero, Vec3.Zero.Normalized);
    }

    [Fact]
    public void Dot_IsZeroForPerpendicularAndOneForParallel()
    {
        Assert.Equal(0f, Vec3.Dot(new Vec3(1f, 0f, 0f), new Vec3(0f, 0f, 1f)), 4);
        Assert.Equal(1f, Vec3.Dot(new Vec3(0f, 0f, 1f), new Vec3(0f, 0f, 1f)), 4);
    }

    [Fact]
    public void FromYawPitch_UsesForwardAsPositiveZ()
    {
        AssertVec(new Vec3(0f, 0f, 1f), Vec3.FromYawPitch(0f, 0f));
        AssertVec(new Vec3(1f, 0f, 0f), Vec3.FromYawPitch(90f, 0f));
        AssertVec(new Vec3(0f, 1f, 0f), Vec3.FromYawPitch(45f, 90f));
    }

    [Fact]
    public void MoveTowards_ClampsToTarget()
    {
        Assert.Equal(new Vec3(1f, 0f, 0f), Vec3.MoveTowards(Vec3.Zero, new Vec3(5f, 0f, 0f), 1f));
        Assert.Equal(new Vec3(0.5f, 0f, 0f), Vec3.MoveTowards(Vec3.Zero, new Vec3(0.5f, 0f, 0f), 10f));
    }

    [Fact]
    public void DivisionByZero_Throws()
    {
        Assert.Throws<DivideByZeroException>(() => new Vec3(1f, 0f, 0f) / 0f);
    }

    [Fact]
    public void EqualityAndHash_AreValueBased()
    {
        var a = new Vec3(1f, 2f, 3f);
        var b = new Vec3(1f, 2f, 3f);

        Assert.True(a == b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.False(a == new Vec3(3f, 2f, 1f));
    }

    private static void AssertVec(Vec3 expected, Vec3 actual)
    {
        Assert.Equal(expected.X, actual.X, 4);
        Assert.Equal(expected.Y, actual.Y, 4);
        Assert.Equal(expected.Z, actual.Z, 4);
    }
}
