namespace Most.IntegrationTests;

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<MostApiFactory>
{
    public const string Name = "Api";
}
