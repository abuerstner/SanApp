using SanApp.Domain.Permissions;
using SanApp.Domain.Specifications;
using Xunit;

namespace SanApp.Domain.Tests.Specifications;

public sealed class SpecificationTests
{
    [Fact]
    public void Specification_exposes_filter_include_ordering_and_paging()
    {
        var specification = new ActiveItemsSpecification();
        var items = new[]
        {
            new TestItem("Charlie", true),
            new TestItem("Bravo", true),
            new TestItem("Alpha", false),
            new TestItem("Delta", true)
        }.AsQueryable();

        var matchingItems = items.Where(specification.Criteria!).ToArray();
        var orderedItems = specification.OrderBy!(matchingItems.AsQueryable()).ToArray();

        Assert.Equal(new[] { "Bravo", "Charlie", "Delta" }, orderedItems.Select(item => item.Name));
        Assert.Single(specification.Includes);
        Assert.Equal(1, specification.Skip);
        Assert.Equal(2, specification.Take);
    }

    [Fact]
    public void Permission_keys_accept_dotted_ascii_segments_and_reject_invalid_values()
    {
        Assert.True(PermissionKey.TryCreate("Users.Edit", out var permissionKey));
        Assert.Equal("Users.Edit", permissionKey!.Value);
        Assert.False(PermissionKey.TryCreate("Users..Edit", out _));
        Assert.False(PermissionKey.TryCreate("1Users.Edit", out _));
        Assert.False(PermissionKey.TryCreate("Users.Edt_One", out _));
    }

    private sealed class ActiveItemsSpecification : Specification<TestItem>
    {
        public ActiveItemsSpecification()
        {
            ApplyCriteria(item => item.IsActive);
            AddInclude(item => item.Name);
            ApplyOrderBy(items => items.OrderBy(item => item.Name));
            ApplyPaging(1, 2);
        }
    }

    private sealed record TestItem(string Name, bool IsActive);
}
