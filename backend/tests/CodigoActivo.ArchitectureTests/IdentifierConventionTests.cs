using AwesomeAssertions;
using Xunit;

namespace CodigoActivo.ArchitectureTests;

public sealed class IdentifierConventionTests
{
    [Fact]
    public void GuidsAreOnlyCreatedAsVersion7()
    {
        var randomGuid = typeof(Guid).GetMethod(nameof(Guid.NewGuid))!;

        var creators = ProductionAssemblies
            .AllTypes.Where(type =>
                IlReferences
                    .MethodsOf(type)
                    .SelectMany(IlReferences.MembersInBody)
                    .Any(member => randomGuid.HasSameMetadataDefinitionAs(member))
            )
            .Select(IlReferences.OwnerOf)
            .Distinct()
            .ToList();

        creators.Should().BeEmpty();
    }
}
