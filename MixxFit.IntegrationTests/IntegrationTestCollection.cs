namespace MixxFit.IntegrationTests;

/// <summary>
/// All integration tests share one Postgres container and run sequentially, because each test
/// resets the shared database. Mark test classes with <c>[Collection(IntegrationTestCollection.Name)]</c>.
/// </summary>
[CollectionDefinition(Name)]
public class IntegrationTestCollection : ICollectionFixture<IntegrationTestFactory>
{
    public const string Name = "Integration";
}
