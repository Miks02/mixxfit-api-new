using System.Reflection;
using AwesomeAssertions;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Auth;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using MixxFit.Api.Domain.Entities.WeightGoals;

namespace MixxFit.UnitTests.Domain;

/// <summary>Conventions every error catalog (<c>Domain/Entities/&lt;Area&gt;/&lt;Area&gt;Error.cs</c>) must follow.</summary>
public class ErrorCatalogTests
{
    private static readonly Type[] Catalogs = [typeof(AuthError), typeof(UserError), typeof(WeightError), typeof(WeightGoalError)];

    public static TheoryData<Type> CatalogTypes => new(Catalogs);

    private static IEnumerable<(MethodInfo Method, Error Error)> CreateAll(Type catalog)
        => catalog.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.ReturnType == typeof(Error))
            .Select(m => (m, (Error)m.Invoke(null, m.GetParameters().Select(SampleArgument).ToArray())!));

    // Optional parameters keep their default; required ones get a sample value.
    private static object? SampleArgument(ParameterInfo parameter)
        => parameter.HasDefaultValue ? parameter.DefaultValue
            : parameter.ParameterType == typeof(string) ? "sample"
            : throw new NotSupportedException($"No sample value for {parameter.ParameterType} in {parameter.Member.Name}.");

    private static string AreaOf(Type catalog) => catalog.Name[..^"Error".Length];

    [Theory]
    [MemberData(nameof(CatalogTypes))]
    public void Catalog_ShouldBeStaticAndExposeErrors(Type catalog)
    {
        catalog.IsAbstract.Should().BeTrue();
        catalog.IsSealed.Should().BeTrue("a static class is abstract and sealed");
        CreateAll(catalog).Should().NotBeEmpty();
    }

    [Theory]
    [MemberData(nameof(CatalogTypes))]
    public void EveryError_ShouldUseAreaPrefixedCode(Type catalog)
    {
        var prefix = $"{AreaOf(catalog)}.";

        foreach (var (method, error) in CreateAll(catalog))
        {
            error.Code.Should().StartWith(prefix, $"{catalog.Name}.{method.Name} must use the '{prefix}' prefix");
            error.Code.Length.Should().BeGreaterThan(prefix.Length, $"{catalog.Name}.{method.Name} needs a reason after the prefix");
        }
    }

    [Theory]
    [MemberData(nameof(CatalogTypes))]
    public void EveryError_ShouldHaveDefinedTypeAndDescription(Type catalog)
    {
        foreach (var (method, error) in CreateAll(catalog))
        {
            Enum.IsDefined(error.Type).Should().BeTrue($"{catalog.Name}.{method.Name} has an undefined type");
            error.Description.Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void ErrorCodes_ShouldBeUniqueAcrossAllCatalogs()
    {
        var codes = Catalogs.SelectMany(c => CreateAll(c).Select(x => (Owner: $"{c.Name}.{x.Method.Name}", x.Error.Code)));

        codes.GroupBy(x => x.Code)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(x => x.Owner))}")
            .Should().BeEmpty("each code must identify exactly one error");
    }
}
